using System.Runtime.InteropServices;
using Ch690.Imaging;
using SkiaSharp;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Direct3D;
using Windows.Win32.Graphics.Direct3D11;
using Windows.Win32.Media.MediaFoundation;
using Windows.Win32.System.Com.StructuredStorage;
using Windows.Win32.System.Variant;

namespace Ch690.Video;

/// <summary>
/// A video in any format Windows can play, without sound. When possible the graphics card decodes and resizes it, so
/// only pictures of the size to be shown reach the processor.
/// </summary>
public sealed unsafe class VideoPicture : IPicture
{
    private const uint VideoStream = unchecked((uint)MF_SOURCE_READER_CONSTANTS.MF_SOURCE_READER_FIRST_VIDEO_STREAM);
    private const uint AllStreams = unchecked((uint)MF_SOURCE_READER_CONSTANTS.MF_SOURCE_READER_ALL_STREAMS);

    /// <summary>After a longer pause, such as the computer sleeping, playback continues instead of catching up.</summary>
    private static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(1);

    private static readonly Lazy<bool> MediaFoundation = new(() =>
    {
        PInvoke.MFStartup(PInvoke.MF_VERSION, 0).ThrowOnFailure();
        return true;
    });

    private readonly IMFSourceReader _reader;
    private TimeSpan _loopStart;
    private IMFSample? _next;
    private TimeSpan _nextTime;

    private VideoPicture(IMFSourceReader reader, SKSizeI size)
    {
        _reader = reader;
        Bitmap = new SKBitmap(size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Opaque);
    }

    public bool IsAnimated => true;

    public SKBitmap Bitmap { get; }

    /// <param name="area">The size the picture has to cover.</param>
    /// <exception cref="InvalidDataException">Windows cannot play this file.</exception>
    public static VideoPicture Load(string path, SKSizeI area)
    {
        _ = MediaFoundation.Value;
        try
        {
            IMFSourceReader reader = CreateReader(path);
            var video = new VideoPicture(reader, SelectOutput(reader, area));
            if (!video.ReadNext())
                throw new InvalidDataException("The video has no pictures.");
            video._loopStart = -video._nextTime; // Some videos do not start at zero.
            video.Update(TimeSpan.Zero);
            return video;
        }
        catch (COMException exception)
        {
            throw new InvalidDataException($"Windows cannot play this video (0x{exception.HResult:X8}).", exception);
        }
    }

    public bool Update(TimeSpan elapsed)
    {
        if (_next is not null && elapsed - _loopStart - _nextTime > MaxDelay)
            _loopStart = elapsed - _nextTime;

        IMFSample? current = null;
        while (_next is not null && _loopStart + _nextTime <= elapsed)
        {
            Release(current);
            current = _next;
            _next = null;
            if (!ReadNext())
                Restart(elapsed);
        }

        if (current is null)
            return false;

        CopyPicture(current);
        Release(current);
        return true;
    }

    public void Dispose()
    {
        Release(_next);
        Marshal.FinalReleaseComObject(_reader);
        Bitmap.Dispose();
    }

    private static IMFSourceReader CreateReader(string path)
    {
        PInvoke.MFCreateAttributes(out IMFAttributes attributes, 3).ThrowOnFailure();
        attributes.SetUINT32(PInvoke.MF_SOURCE_READER_ENABLE_ADVANCED_VIDEO_PROCESSING, 1);
        attributes.SetUINT32(PInvoke.MF_READWRITE_ENABLE_HARDWARE_TRANSFORMS, 1);
        if (TryCreateGraphicsDevice() is { } deviceManager)
            attributes.SetUnknown(PInvoke.MF_SOURCE_READER_D3D_MANAGER, deviceManager);

        PInvoke.MFCreateSourceReaderFromURL(path, attributes, out IMFSourceReader reader).ThrowOnFailure();
        return reader;
    }

    /// <summary>Returns null when there is no suitable graphics driver; the processor then does the work.</summary>
    private static IMFDXGIDeviceManager? TryCreateGraphicsDevice()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(8))
            return null;

        const D3D11_CREATE_DEVICE_FLAG flags =
            D3D11_CREATE_DEVICE_FLAG.D3D11_CREATE_DEVICE_VIDEO_SUPPORT | D3D11_CREATE_DEVICE_FLAG.D3D11_CREATE_DEVICE_BGRA_SUPPORT;
        HRESULT result = PInvoke.D3D11CreateDevice(
            null, D3D_DRIVER_TYPE.D3D_DRIVER_TYPE_HARDWARE, default, flags, null, 0, PInvoke.D3D11_SDK_VERSION,
            out ID3D11Device device, null, out _);
        if (result.Failed)
            return null;

        ((ID3D11Multithread)device).SetMultithreadProtected(true);
        PInvoke.MFCreateDXGIDeviceManager(out uint token, out IMFDXGIDeviceManager manager).ThrowOnFailure();
        manager.ResetDevice(device, token);
        return manager;
    }

    /// <summary>Asks for pictures that just cover the area, in the format the drawing library uses.</summary>
    private static SKSizeI SelectOutput(IMFSourceReader reader, SKSizeI area)
    {
        reader.SetStreamSelection(AllStreams, false);
        reader.SetStreamSelection(VideoStream, true);
        reader.GetNativeMediaType(VideoStream, 0, out IMFMediaType native);

        native.GetUINT64(PInvoke.MF_MT_FRAME_SIZE, out ulong packedSize);
        double width = packedSize >> 32;
        double height = (uint)packedSize;
        if (native.TryGet((IMFAttributes a, out ulong value) => a.GetUINT64(PInvoke.MF_MT_PIXEL_ASPECT_RATIO, out value)) is { } ratio
            && (uint)ratio != 0)
            width *= (double)(ratio >> 32) / (uint)ratio;

        // Windows already turns the pictures of phone videos upright; only the requested size must follow.
        if (native.TryGet((IMFAttributes a, out uint value) => a.GetUINT32(PInvoke.MF_MT_VIDEO_ROTATION, out value)) is 90 or 270)
            (width, height) = (height, width);

        SKSizeI cover = PictureScaling.ToCover(width, height, area);
        var size = new SKSizeI(RoundUpToEven(cover.Width), RoundUpToEven(cover.Height));

        PInvoke.MFCreateMediaType(out IMFMediaType output).ThrowOnFailure();
        output.SetGUID(PInvoke.MF_MT_MAJOR_TYPE, PInvoke.MFMediaType_Video);
        output.SetGUID(PInvoke.MF_MT_SUBTYPE, PInvoke.MFVideoFormat_RGB32);
        output.SetUINT64(PInvoke.MF_MT_FRAME_SIZE, ((ulong)size.Width << 32) | (uint)size.Height);
        reader.SetCurrentMediaType(VideoStream, output);
        return size;
    }

    private static int RoundUpToEven(int value) => (value + 1) / 2 * 2;

    /// <summary>Reads one picture ahead. Returns false at the end of the video.</summary>
    private bool ReadNext()
    {
        while (true)
        {
            _reader.ReadSample(VideoStream, 0, out _, out uint flags, out long timestamp, out IMFSample? sample);
            if ((flags & (uint)MF_SOURCE_READER_FLAG.MF_SOURCE_READERF_ENDOFSTREAM) != 0)
            {
                Release(sample);
                return false;
            }

            if (sample is null)
                continue;

            _next = sample;
            _nextTime = TimeSpan.FromTicks(timestamp);
            return true;
        }
    }

    private void Restart(TimeSpan elapsed)
    {
        var start = new PROPVARIANT();
        start.Anonymous.Anonymous.vt = VARENUM.VT_I8;
        _reader.SetCurrentPosition(Guid.Empty, start);
        if (ReadNext())
            _loopStart = elapsed - _nextTime + TimeSpan.FromMilliseconds(33);
    }

    private void CopyPicture(IMFSample sample)
    {
        sample.ConvertToContiguousBuffer(out IMFMediaBuffer buffer);
        var pixels = (IMF2DBuffer)buffer;
        pixels.Lock2D(out byte* firstRow, out int stride);
        try
        {
            var target = (byte*)Bitmap.GetPixels();
            for (int row = 0; row < Bitmap.Height; row++)
                Buffer.MemoryCopy(firstRow + (long)row * stride, target + (long)row * Bitmap.RowBytes, Bitmap.RowBytes, Bitmap.RowBytes);
        }
        finally
        {
            pixels.Unlock2D();
            Release(buffer);
        }
    }

    /// <summary>Pictures use a small pool of graphics memory, so they cannot wait for the garbage collector.</summary>
    private static void Release(object? comObject)
    {
        if (comObject is not null)
            Marshal.ReleaseComObject(comObject);
    }
}
