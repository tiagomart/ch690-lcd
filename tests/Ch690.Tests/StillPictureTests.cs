using Ch690.Imaging;
using Ch690.Protocol;
using SkiaSharp;
using Xunit;

namespace Ch690.Tests;

public sealed class StillPictureTests : IDisposable
{
    private readonly string _path = Path.GetTempFileName();

    public void Dispose() => File.Delete(_path);

    [Theory]
    [InlineData(2048, 600)]
    [InlineData(600, 1024)]
    [InlineData(16, 16)]
    public void AnySizeFillsTheDisplay(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.Red);
        Save(bitmap, SKEncodedImageFormat.Png);

        using SKBitmap shown = LoadShown();
        foreach ((int x, int y) in new[] { (2, 2), (1021, 2), (2, 597), (1021, 597), (512, 300) })
            AssertColor(SKColors.Red, shown.GetPixel(x, y));
    }

    [Fact]
    public void PhonePhotosAreShownUpright()
    {
        // Stored sideways: the left half is blue. Orientation 6 rotates it clockwise, so blue goes to the top.
        using var bitmap = new SKBitmap(1000, 1000);
        bitmap.Erase(SKColors.Red);
        using (var canvas = new SKCanvas(bitmap))
        using (var paint = new SKPaint { Color = SKColors.Blue })
            canvas.DrawRect(0, 0, 500, 1000, paint);
        using SKData jpeg = bitmap.Encode(SKEncodedImageFormat.Jpeg, 95);
        byte[] orientation =
        [
            0xFF, 0xE1, 0x00, 0x22, .. "Exif\0\0"u8, .. "MM"u8, 0x00, 0x2A, 0x00, 0x00, 0x00, 0x08,
            0x00, 0x01, 0x01, 0x12, 0x00, 0x03, 0x00, 0x00, 0x00, 0x01, 0x00, 0x06, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
        ];
        byte[] plain = jpeg.ToArray();
        File.WriteAllBytes(_path, [.. plain[..2], .. orientation, .. plain[2..]]);

        using SKBitmap shown = LoadShown();
        AssertColor(SKColors.Blue, shown.GetPixel(900, 50));
        AssertColor(SKColors.Red, shown.GetPixel(100, 550));
    }

    [Fact]
    public void VeryGrainyPhotosStillFit()
    {
        SaveNoise(random =>
        {
            byte level = (byte)random.Next(96, 160);
            return new SKColor(level, level, level);
        });
        Assert.InRange(LoadFrame().Data.Length, 1, JpegFrame.MaxLength);
    }

    [Fact]
    public void EvenPureColorNoiseFits()
    {
        SaveNoise(random => new SKColor((uint)random.Next() | 0xFF000000));
        Assert.InRange(LoadFrame().Data.Length, 1, JpegFrame.MaxLength);
    }

    private void SaveNoise(Func<Random, SKColor> nextColor)
    {
        var random = new Random(1);
        using var bitmap = new SKBitmap(JpegFrame.Width, JpegFrame.Height);
        for (int y = 0; y < bitmap.Height; y++)
            for (int x = 0; x < bitmap.Width; x++)
                bitmap.SetPixel(x, y, nextColor(random));
        Save(bitmap, SKEncodedImageFormat.Png);
    }

    [Fact]
    public void OtherFilesAreRejected()
    {
        File.WriteAllText(_path, "not an image");
        Assert.Throws<InvalidDataException>(() => StillPicture.Load(_path, TestImages.DisplaySize));
    }

    private void Save(SKBitmap bitmap, SKEncodedImageFormat format)
    {
        using SKData data = bitmap.Encode(format, 100);
        File.WriteAllBytes(_path, data.ToArray());
    }

    private JpegFrame LoadFrame()
    {
        using StillPicture background = StillPicture.Load(_path, TestImages.DisplaySize);
        using var renderer = new LayoutRenderer();
        var layout = new Layout { Name = "", Background = new LayoutBackground { Darkness = 0 } };
        return renderer.Render(layout, [], background.Bitmap, isFlipped: false);
    }

    private SKBitmap LoadShown() => SKBitmap.Decode(LoadFrame().Data.ToArray());

    private static void AssertColor(SKColor expected, SKColor actual)
    {
        Assert.InRange(actual.Red, expected.Red - 12, expected.Red + 12);
        Assert.InRange(actual.Green, expected.Green - 12, expected.Green + 12);
        Assert.InRange(actual.Blue, expected.Blue - 12, expected.Blue + 12);
    }
}
