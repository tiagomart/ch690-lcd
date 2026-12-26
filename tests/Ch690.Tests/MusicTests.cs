using Ch690.Imaging;
using SkiaSharp;
using Xunit;

namespace Ch690.Tests;

public sealed class MusicTests : IDisposable
{
    private static readonly LayoutElement Title =
        new() { Kind = ElementKind.MusicTitle, Width = 300, Size = 40, Y = 20 };

    private readonly ElementPainter _painter = new();
    private readonly SKBitmap _bitmap = new(600, 200);

    public void Dispose()
    {
        _painter.Dispose();
        _bitmap.Dispose();
    }

    [Fact]
    public void ElementsAreEmptyWithoutMusic()
    {
        foreach (ElementKind kind in new[] { ElementKind.MusicTitle, ElementKind.MusicArtist, ElementKind.MusicCover })
        {
            LayoutElement element = Title with { Kind = kind };
            Assert.Equal("", ElementContent.Create(element, DateTime.Now, []).Text);
            Assert.Equal(SKRect.Empty, Draw(element, null));
        }
    }

    [Theory]
    [InlineData("Curta")]
    [InlineData("Uma música com um nome comprido demais para caber")]
    [InlineData("夜に駆ける 夜に駆ける 夜に駆ける 夜に駆ける")]
    [InlineData("👩‍👩‍👧‍👦👩‍👩‍👧‍👦👩‍👩‍👧‍👦👩‍👩‍👧‍👦👩‍👩‍👧‍👦👩‍👩‍👧‍👦")]
    public void TitlesNeverPassTheirWidth(string title)
    {
        foreach (ElementAlignment alignment in Enum.GetValues<ElementAlignment>())
        {
            LayoutElement element = Title with { X = 300, Alignment = alignment };
            SKRect drawn = Draw(element, new Music(title, "", null));
            Assert.False(drawn.IsEmpty);

            // Letters may lean a little out of their space.
            SKRect bounds = SKRect.Inflate(_painter.Measure(element, title), 3, 0);
            Assert.True(drawn.Left >= bounds.Left && drawn.Right <= bounds.Right, $"{drawn} outside {bounds}");
        }
    }

    [Fact]
    public void WideCoversLoseTheirSides()
    {
        using var cover = new SKBitmap(320, 180);
        cover.Erase(SKColors.Red);
        cover.Erase(SKColors.Lime, new SKRectI(70, 0, 250, 180));
        LayoutElement element = Title with { Kind = ElementKind.MusicCover, X = 100, Y = 0, Size = 200, CornerRadius = 40 };
        Assert.Equal(SKRect.Create(100, 0, 200, 200), Draw(element, new Music("a", "", null), cover));
        Assert.Equal(SKColors.Lime, _bitmap.GetPixel(102, 100));
        Assert.Equal(SKColors.Lime, _bitmap.GetPixel(297, 100));
        Assert.Equal(0, _bitmap.GetPixel(103, 3).Alpha);
    }

    /// <summary>Returns the area with something drawn.</summary>
    private SKRect Draw(LayoutElement element, Music? music, SKBitmap? cover = null)
    {
        using var canvas = new SKCanvas(_bitmap);
        canvas.Clear(SKColors.Transparent);
        ElementContent content = ElementContent.Create(element, DateTime.Now, [], music);
        _painter.Draw(canvas, element, content with { Image = cover is null ? null : new ImageFrame(cover, 0) });

        var area = SKRectI.Empty;
        for (int y = 0; y < _bitmap.Height; y++)
        {
            for (int x = 0; x < _bitmap.Width; x++)
            {
                if (_bitmap.GetPixel(x, y).Alpha == 0)
                    continue;
                area = area.IsEmpty ? SKRectI.Create(x, y, 1, 1) : SKRectI.Union(area, SKRectI.Create(x, y, 1, 1));
            }
        }

        return area;
    }
}
