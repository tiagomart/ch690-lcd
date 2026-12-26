using SkiaSharp;

namespace Ch690.Imaging;

/// <summary>An image, an animated image or a video, used as a background or as an element.</summary>
public interface IPicture : IDisposable
{
    bool IsAnimated { get; }

    /// <summary>What to draw now. It belongs to the picture and changes on <see cref="Update"/>.</summary>
    SKBitmap Bitmap { get; }

    /// <summary>Moves to the frame for the time since the animation started, which repeats forever.</summary>
    /// <returns>Whether the bitmap changed.</returns>
    bool Update(TimeSpan elapsed);
}
