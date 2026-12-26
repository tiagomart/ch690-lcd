using Ch690.Imaging;
using Ch690.Video;
using SkiaSharp;
using Xunit;

namespace Ch690.Tests;

/// <summary>The clips show red for one second, then blue for another. The videos have a green top left corner.</summary>
public sealed class AnimatedPictureTests
{
    [Theory]
    [InlineData("clip.gif")]
    [InlineData("clip.mp4")]
    public void PlaysAtTheRightTimeAndRepeats(string file)
    {
        using IPicture clip = Load(file);
        Assert.True(clip.IsAnimated);
        AssertCenter(SKColors.Red, clip);

        Play(clip, from: 0, to: 0.9);
        AssertCenter(SKColors.Red, clip);
        Play(clip, from: 0.9, to: 1.5);
        AssertCenter(SKColors.Blue, clip);
        Play(clip, from: 1.5, to: 2.5);
        AssertCenter(SKColors.Red, clip);
        Play(clip, from: 2.5, to: 3.6);
        AssertCenter(SKColors.Blue, clip);
    }

    [Theory]
    [InlineData("clip.gif")]
    [InlineData("clip.mp4")]
    public void NothingChangesUntilTheNextPicture(string file)
    {
        using IPicture clip = Load(file);
        clip.Update(TimeSpan.FromSeconds(0.51));
        Assert.False(clip.Update(TimeSpan.FromSeconds(0.52)));
    }

    [Theory]
    [InlineData("clip.gif")]
    [InlineData("clip.mp4")]
    public void ALongPauseDoesNotStopTheAnimation(string file)
    {
        using IPicture clip = Load(file);
        Assert.True(clip.Update(TimeSpan.FromHours(8) + TimeSpan.FromSeconds(0.55)));
        Assert.True(clip.Update(TimeSpan.FromHours(8) + TimeSpan.FromSeconds(0.75)));
    }

    [Fact]
    public void VideosKeepTheirOrientation()
    {
        using VideoPicture clip = VideoPicture.Load(Asset("clip.mp4"), TestImages.DisplaySize);
        AssertColor(SKColors.Lime, GetShownPixel(clip, 60, 60));
        AssertColor(SKColors.Red, GetShownPixel(clip, 960, 60));
        AssertColor(SKColors.Red, GetShownPixel(clip, 60, 540));
    }

    [Fact]
    public void PhoneVideosAreShownUpright()
    {
        // Rotated 90° counterclockwise, the green corner goes to the bottom left, where the crop hides all of it.
        using VideoPicture clip = VideoPicture.Load(Asset("clip-rotated.mp4"), TestImages.DisplaySize);
        AssertColor(SKColors.Red, GetShownPixel(clip, 10, 10));
        AssertColor(SKColors.Red, GetShownPixel(clip, 1014, 590));
    }

    [Fact]
    public void OtherFilesAreRejected()
    {
        Assert.Null(AnimatedPicture.TryLoad(Asset("clip.mp4"), TestImages.DisplaySize));
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "not a video");
            Assert.Throws<InvalidDataException>(() => VideoPicture.Load(path, TestImages.DisplaySize));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string Asset(string name) => Path.Combine(AppContext.BaseDirectory, "assets", name);

    private static IPicture Load(string file) =>
        (IPicture?)AnimatedPicture.TryLoad(Asset(file), TestImages.DisplaySize) ?? VideoPicture.Load(Asset(file), TestImages.DisplaySize);

    private static void Play(IPicture clip, double from, double to)
    {
        for (double time = from; time <= to; time += 0.0625)
            clip.Update(TimeSpan.FromSeconds(time));
    }

    private static SKColor GetShownPixel(IPicture clip, int x, int y)
    {
        using var renderer = new LayoutRenderer();
        var layout = new Layout { Name = "", Background = new LayoutBackground { Darkness = 0 } };
        using SKBitmap shown = SKBitmap.Decode(renderer.Render(layout, [], clip.Bitmap, isFlipped: false).Data.ToArray());
        return shown.GetPixel(x, y);
    }

    private static void AssertCenter(SKColor expected, IPicture clip) =>
        AssertColor(expected, GetShownPixel(clip, 700, 400));

    private static void AssertColor(SKColor expected, SKColor actual)
    {
        const int tolerance = 30;
        Assert.True(
            Math.Abs(expected.Red - actual.Red) < tolerance && Math.Abs(expected.Green - actual.Green) < tolerance
            && Math.Abs(expected.Blue - actual.Blue) < tolerance,
            $"Expected {expected}, got {actual}");
    }
}
