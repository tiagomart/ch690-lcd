using SkiaSharp;

namespace Ch690.Imaging;

public static class PictureScaling
{
    /// <summary>
    /// Down to half the size, a simple reduction does not skip pixels. Beyond that a better one is needed, which is ten
    /// times slower.
    /// </summary>
    private static SKSamplingOptions GetSampling(SKSizeI size, SKRect target) =>
        new(SKFilterMode.Linear, target.Width < size.Width / 2f ? SKMipmapMode.Linear : SKMipmapMode.None);

    public static void Draw(SKCanvas canvas, SKBitmap picture, SKRect target, SKPaint? paint = null)
    {
        using SKPixmap pixels = picture.PeekPixels();
        using SKImage image = SKImage.FromPixels(pixels);
        canvas.DrawImage(image, target, GetSampling(picture.Info.Size, target), paint);
    }

    /// <summary>A copy in another size.</summary>
    public static SKBitmap Reduce(SKBitmap picture, SKSizeI size)
    {
        var reduced = new SKBitmap(size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(reduced);
        canvas.Clear(SKColors.Transparent);
        Draw(canvas, picture, SKRect.Create(size.Width, size.Height));
        return reduced;
    }

    /// <summary>
    /// The size to load a picture in: enough to cover the area it will fill, but never larger than the original.
    /// </summary>
    public static SKSizeI ToCover(double width, double height, SKSizeI area)
    {
        double scale = Math.Min(1, Math.Max(area.Width / width, area.Height / height));
        return new SKSizeI((int)Math.Ceiling(width * scale - 0.01), (int)Math.Ceiling(height * scale - 0.01));
    }
}
