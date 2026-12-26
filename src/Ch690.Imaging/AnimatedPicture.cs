using SkiaSharp;

namespace Ch690.Imaging;

/// <summary>
/// A GIF or an animated WebP. The frames of small animations are kept in the size they are needed, which makes repeating
/// them almost free. The others are decoded one at a time, so they do not fill the memory.
/// </summary>
public sealed class AnimatedPicture : IPicture
{
    /// <summary>Browsers use this for files that ask for no delay or an unrealistically short one.</summary>
    private const int DefaultFrameMilliseconds = 100;
    private const int MinFrameMilliseconds = 20;
    private const long MaxKeptBytes = 16 * 1024 * 1024;

    private readonly SKCodec _codec;
    private readonly SKCodecFrameInfo[] _frames;
    private readonly int[] _frameEnds;
    private readonly SKBitmap _decoded;
    private readonly SKSizeI _keptSize;

    /// <summary>Filled as the frames are shown. Null when the animation is too large for that.</summary>
    private readonly SKBitmap?[]? _kept;
    private int _decodedIndex = -1;
    private int _current = -1;

    private AnimatedPicture(SKCodec codec, SKSizeI area)
    {
        _codec = codec;
        _frames = codec.FrameInfo;
        _frameEnds = new int[_frames.Length];
        int end = 0;
        for (int i = 0; i < _frames.Length; i++)
        {
            int duration = _frames[i].Duration;
            end += duration < MinFrameMilliseconds ? DefaultFrameMilliseconds : duration;
            _frameEnds[i] = end;
        }

        _decoded = new SKBitmap(codec.Info.Width, codec.Info.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        Bitmap = _decoded;
        _keptSize = PictureScaling.ToCover(codec.Info.Width, codec.Info.Height, area);
        if ((long)_keptSize.Width * _keptSize.Height * _decoded.BytesPerPixel * _frames.Length <= MaxKeptBytes)
            _kept = new SKBitmap?[_frames.Length];
        Update(TimeSpan.Zero);
    }

    public bool IsAnimated => true;

    public SKBitmap Bitmap { get; private set; }

    /// <summary>Returns null if the file is not an animated image.</summary>
    /// <param name="area">The size the picture has to cover.</param>
    /// <exception cref="IOException">The file could not be read.</exception>
    public static AnimatedPicture? TryLoad(string path, SKSizeI area)
    {
        using SKData data = SKData.CreateCopy(File.ReadAllBytes(path));
        SKCodec? codec = SKCodec.Create(data);
        if (codec?.FrameCount > 1)
            return new AnimatedPicture(codec, area);

        codec?.Dispose();
        return null;
    }

    public bool Update(TimeSpan elapsed)
    {
        int position = (int)((long)elapsed.TotalMilliseconds % _frameEnds[^1]);
        int index = Array.FindIndex(_frameEnds, end => position < end);
        if (index == _current)
            return false;

        if (_kept is null)
            Decode(index);
        else
            Bitmap = _kept[index] ??= DecodeReduced(index);
        _current = index;
        return true;
    }

    public void Dispose()
    {
        foreach (SKBitmap? frame in _kept ?? [])
            frame?.Dispose();
        _decoded.Dispose();
        _codec.Dispose();
    }

    private SKBitmap DecodeReduced(int index)
    {
        Decode(index);
        return PictureScaling.Reduce(_decoded, _keptSize);
    }

    /// <summary>Most frames only store what changed, so the previous picture is reused whenever it is still valid.</summary>
    private void Decode(int index)
    {
        bool canReuse = _decodedIndex >= 0 && _decodedIndex < index && _decodedIndex >= _frames[index].RequiredFrame
            && _frames[index].RequiredFrame >= 0
            && _frames[_decodedIndex].DisposalMethod != SKCodecAnimationDisposalMethod.RestorePrevious;
        var options = new SKCodecOptions(index, canReuse ? _decodedIndex : -1);
        SKCodecResult result = _codec.GetPixels(_decoded.Info, _decoded.GetPixels(), options);
        if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
            throw new InvalidDataException($"The animation could not be decoded ({result}).");
        _decodedIndex = index;
    }
}
