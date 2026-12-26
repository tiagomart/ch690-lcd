using SkiaSharp;

namespace Ch690.Imaging;

public sealed class StillPicture : IPicture
{
    private StillPicture(SKBitmap picture) => Bitmap = picture;

    public bool IsAnimated => false;

    public SKBitmap Bitmap { get; }

    /// <param name="area">The size the picture has to cover.</param>
    /// <exception cref="IOException">The file could not be read.</exception>
    /// <exception cref="InvalidDataException">The file is not a supported image.</exception>
    public static StillPicture Load(string path, SKSizeI area) => Decode(File.ReadAllBytes(path), area);

    /// <param name="encoded">The content of an image file.</param>
    /// <param name="area">The size the picture has to cover.</param>
    /// <exception cref="InvalidDataException">It is not a supported image.</exception>
    public static StillPicture Decode(byte[] encoded, SKSizeI area)
    {
        using SKData data = SKData.CreateCopy(encoded);
        using SKImage image = SKImage.FromEncodedData(data)
            ?? throw new InvalidDataException("The file is not a supported image.");

        SKSizeI size = PictureScaling.ToCover(image.Width, image.Height, area);
        var bitmap = new SKBitmap(size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        canvas.DrawImage(
            image, SKRect.Create(size.Width, size.Height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        return new StillPicture(bitmap);
    }

    public bool Update(TimeSpan elapsed) => false;

    public void Dispose() => Bitmap.Dispose();
}
