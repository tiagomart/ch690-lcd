using Ch690.Imaging;
using Ch690.Protocol;
using SkiaSharp;
using Xunit;

namespace Ch690.Tests;

public sealed class LayoutTests
{
    /// <summary>A box in the top left corner of the layout shows which way the picture was turned.</summary>
    [Theory]
    [InlineData(LayoutOrientation.Horizontal, false, 20, 20)]
    [InlineData(LayoutOrientation.Horizontal, true, 1004, 580)]
    [InlineData(LayoutOrientation.Vertical, false, 1004, 20)]
    [InlineData(LayoutOrientation.Vertical, true, 20, 580)]
    public void LayoutsAreTurnedToThePositionOfTheDisplay(LayoutOrientation orientation, bool isFlipped, int x, int y)
    {
        var layout = new Layout
        {
            Name = "",
            Orientation = orientation,
            Background = new LayoutBackground { Color = "#0000FF" },
            Elements = [new() { Kind = ElementKind.Box, Width = 60, Size = 60, Color = "#FF0000" }],
        };
        using var renderer = new LayoutRenderer();
        JpegFrame frame = renderer.Render(layout, ElementContent.Create(layout, DateTime.Now, []), picture: null, isFlipped);

        using SKBitmap shown = SKBitmap.Decode(frame.Data.ToArray());
        Assert.Equal((JpegFrame.Width, JpegFrame.Height), (shown.Width, shown.Height));
        foreach ((int cornerX, int cornerY) in new[] { (20, 20), (1004, 20), (20, 580), (1004, 580) })
        {
            SKColor color = shown.GetPixel(cornerX, cornerY);
            Assert.Equal((cornerX, cornerY) == (x, y), color.Red > 200);
            Assert.Equal((cornerX, cornerY) != (x, y), color.Blue > 200);
        }
    }

    /// <summary>A picture of 2000x1000 on a canvas of 1000x1000.</summary>
    [Theory]
    [InlineData(BackgroundFit.Cover, 1, 0, 0, -500, 0, 2000, 1000)]
    [InlineData(BackgroundFit.Cover, 1, -1, 0, 0, 0, 2000, 1000)]
    [InlineData(BackgroundFit.Cover, 1, 1, 0, -1000, 0, 2000, 1000)]
    [InlineData(BackgroundFit.Cover, 2, 0, 1, -1500, -1000, 4000, 2000)]
    [InlineData(BackgroundFit.Contain, 1, 0, 0, 0, 250, 1000, 500)]
    [InlineData(BackgroundFit.Contain, 1, 0, -1, 0, 0, 1000, 500)]
    public void PicturesArePlacedInTheCanvas(
        BackgroundFit fit, float zoom, float offsetX, float offsetY, float left, float top, float width, float height)
    {
        var background = new LayoutBackground { Fit = fit, Zoom = zoom, OffsetX = offsetX, OffsetY = offsetY };
        Assert.Equal(
            SKRect.Create(left, top, width, height), background.Place(new SKSizeI(2000, 1000), new SKSizeI(1000, 1000)));
    }

    [Fact]
    public void ThePlainColorIsNotDarkened()
    {
        var layout = new Layout { Name = "", Background = new LayoutBackground { Color = "#FFFFFF", Darkness = 1 } };
        using var picture = new SKBitmap(1024, 600);
        picture.Erase(SKColors.White);
        using var renderer = new LayoutRenderer();

        Assert.True(GetCenter(null).Red > 240);
        Assert.True(GetCenter(picture).Red < 15);
        Assert.True(GetCenter(null).Red > 240);

        SKColor GetCenter(SKBitmap? shownPicture)
        {
            using SKBitmap shown = SKBitmap.Decode(renderer.Render(layout, [], shownPicture, false).Data.ToArray());
            return shown.GetPixel(512, 300);
        }
    }
}
