using System.Numerics;
using Ch690.Imaging;
using SkiaSharp;

namespace Ch690.App;

/// <summary>A file and the size it is needed in, which decide whether it has to be loaded again.</summary>
public sealed record PictureSource(string Path, SKSizeI Area)
{
    public static PictureSource? ForBackground(Layout layout)
    {
        if (layout.Background.Path is not { } path)
            return null;

        // Whole steps, so moving the zoom does not reload the file all the time.
        int zoom = (int)MathF.Ceiling(layout.Background.Zoom);
        SKSizeI size = Layout.GetSize(layout.Orientation);
        return new PictureSource(path, new SKSizeI(size.Width * zoom, size.Height * zoom));
    }

    public static PictureSource? ForElement(LayoutElement element)
    {
        if (element is not { Kind: ElementKind.Image, Path: { } path })
            return null;

        // Powers of two for the same reason, now for the size.
        return new PictureSource(path, new SKSizeI(RoundUp(element.Width), RoundUp(element.Size)));

        static int RoundUp(float size) => (int)BitOperations.RoundUpToPowerOf2((uint)MathF.Ceiling(size));
    }
}

/// <summary>A picture in use. If it cannot be shown, it is tried again from time to time.</summary>
public sealed class LoadedPicture(PictureSource source, TimeProvider timeProvider) : IDisposable
{
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(10);

    private IPicture? _picture;
    private long _timestamp;
    private int _version;

    public bool IsAnimated => _picture?.IsAnimated == true;

    /// <summary>Null while there is nothing to show.</summary>
    public ImageFrame? Frame => _picture is null ? null : new ImageFrame(_picture.Bitmap, _version);

    public Exception? Error { get; private set; }

    public void Update()
    {
        if (Error is not null && timeProvider.GetElapsedTime(_timestamp) < RetryInterval)
            return;

        try
        {
            if (_picture is null)
            {
                _picture = PictureFile.Load(source.Path, source.Area);
                _timestamp = timeProvider.GetTimestamp();
                Error = null;
            }
            else if (_picture.Update(timeProvider.GetElapsedTime(_timestamp)))
            {
                _version++;
            }
        }
        catch (Exception exception)
        {
            // A missing drive or a restarted graphics driver may come back; the rest of the layout goes on meanwhile.
            Dispose();
            Error = exception;
            _timestamp = timeProvider.GetTimestamp();
        }
    }

    public void Dispose()
    {
        _picture?.Dispose();
        _picture = null;
    }
}
