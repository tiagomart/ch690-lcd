using Ch690.App;
using Ch690.Imaging;
using SkiaSharp;
using Xunit;

namespace Ch690.Tests;

public sealed class StickerTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

    public StickerTests() => Directory.CreateDirectory(_directory);

    private static string[] Stickers => Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "stickers"));

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void ReadyMadeStickersOpenWithTransparentCorners()
    {
        Assert.NotEmpty(Stickers);
        Assert.All(Stickers, path =>
        {
            using IPicture picture = PictureFile.Load(path, new SKSizeI(256, 256));
            Assert.Equal(0, picture.Bitmap.GetPixel(0, 0).Alpha);
            Assert.Equal(Path.GetExtension(path) == ".webp", picture.IsAnimated);
        });
    }

    /// <summary>An image with the left half in red, turned 90 degrees clockwise, has the red half at the top.</summary>
    [Fact]
    public void ImagesAreRotatedAroundTheirCenter()
    {
        LayoutElement element = CreateImage(CreateFile()) with { X = 100, Y = 200, Width = 200, Size = 100, Rotation = 90 };
        using var painter = new ElementPainter();
        SKRect bounds = painter.Measure(element, "");
        Assert.Equal((150f, 150f, 100f, 200f), (MathF.Round(bounds.Left), MathF.Round(bounds.Top), MathF.Round(bounds.Width), MathF.Round(bounds.Height)));

        using IPicture picture = PictureFile.Load(element.Path!, new SKSizeI(200, 100));
        using var bitmap = new SKBitmap(400, 400);
        using var canvas = new SKCanvas(bitmap);
        painter.Draw(canvas, element, new ElementContent("", element.Color, 0, null, new ImageFrame(picture.Bitmap, 0)));
        Assert.Equal(SKColors.Red, bitmap.GetPixel(200, 180));
        Assert.Equal(SKColors.Blue, bitmap.GetPixel(200, 320));
        Assert.Equal(0, bitmap.GetPixel(120, 250).Alpha);
    }

    [Fact]
    public void ScalingKeepsTheProportionsAtTheLimits()
    {
        LayoutElement wide = CreateImage("") with { Width = 400, Size = 100 };
        foreach (float scale in new[] { 0.0001f, 0.5f, 1000 })
        {
            LayoutElement scaled = wide.Scale(scale);
            Assert.Equal(4, scaled.Width / scaled.Size, 0.001f);
            Assert.InRange(scaled.Size, LayoutElement.MinSize, LayoutElement.MaxSize);
            Assert.InRange(scaled.Width, LayoutElement.MinSize, LayoutElement.MaxWidth);
        }
    }

    [Theory]
    [InlineData(6000, 10)]
    [InlineData(10, 6000)]
    public void VeryThinImagesStillFit(float width, float height)
    {
        LayoutElement scaled = (CreateImage("") with { Width = width, Size = height }).Scale(260f / 6000);
        Assert.InRange(scaled.Width, 0, LayoutElement.MaxWidth);
        Assert.InRange(scaled.Size, 0, LayoutElement.MaxSize);
        Assert.Equal(width / height, scaled.Width / scaled.Size, 0.01f);
    }

    [Fact]
    public void AnimationsAnnounceEachNewFrame()
    {
        var time = new ManualTimeProvider();
        string path = Stickers.First(path => Path.GetExtension(path) == ".webp");
        using var picture = new LoadedPicture(new PictureSource(path, new SKSizeI(256, 256)), time);
        picture.Update();
        ImageFrame? first = picture.Frame;
        picture.Update();
        Assert.Equal(first, picture.Frame);
        time.Advance(TimeSpan.FromMilliseconds(200));
        picture.Update();
        Assert.NotEqual(first, picture.Frame);
    }

    /// <summary>The second time around shows the frames that were kept, which must be the same.</summary>
    [Fact]
    public void RepeatedAnimationsShowTheSameFrames()
    {
        string path = Stickers.First(path => Path.GetExtension(path) == ".webp");
        using AnimatedPicture picture = AnimatedPicture.TryLoad(path, new SKSizeI(128, 128))!;
        Assert.Equal(new SKSizeI(128, 128), picture.Bitmap.Info.Size);

        byte[][] first = Play();
        Assert.True(first.Select(Convert.ToHexString).Distinct().Count() > 1);
        Assert.Equal(first, Play());

        byte[][] Play() =>
        [
            .. Enumerable.Range(0, 20).Select(i =>
            {
                picture.Update(TimeSpan.FromMilliseconds(50 * i));
                return picture.Bitmap.Bytes;
            }),
        ];
    }

    [Fact]
    public void AMissingImageComesBackByItself()
    {
        var time = new ManualTimeProvider();
        string path = Path.Combine(_directory, "later.png");
        using var picture = new LoadedPicture(new PictureSource(path, new SKSizeI(256, 256)), time);
        picture.Update();
        Assert.IsType<FileNotFoundException>(picture.Error);
        Assert.Null(picture.Frame);

        File.Move(CreateFile(), path);
        time.Advance(TimeSpan.FromSeconds(11));
        picture.Update();
        Assert.Null(picture.Error);
        Assert.NotNull(picture.Frame);
    }

    [Fact]
    public void EqualFilesAreKeptOnceAndSurviveTheOriginal()
    {
        var media = new MediaStore(Path.Combine(_directory, "media"));
        string original = CreateFile();
        string copy = media.Import(original);
        Assert.Equal(copy, media.Import(original));
        File.Delete(original);
        Assert.True(File.Exists(copy));

        File.WriteAllText(original, "other content");
        Assert.NotEqual(copy, media.Import(original));
    }

    private static LayoutElement CreateImage(string path) => new() { Kind = ElementKind.Image, Path = path };

    private string CreateFile()
    {
        using var bitmap = new SKBitmap(200, 100);
        bitmap.Erase(SKColors.Blue);
        bitmap.Erase(SKColors.Red, new SKRectI(0, 0, 100, 100));
        using SKData png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        string path = Path.Combine(_directory, "image.png");
        File.WriteAllBytes(path, png.ToArray());
        return path;
    }
}
