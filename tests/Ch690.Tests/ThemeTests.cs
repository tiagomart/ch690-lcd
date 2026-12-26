using Ch690.App;
using Ch690.Imaging;
using Ch690.Protocol;
using Ch690.Sensors;
using SkiaSharp;
using Xunit;

namespace Ch690.Tests;

public sealed class ThemeTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    private readonly ThemeLibrary _themes;

    public ThemeTests() => _themes = new ThemeLibrary(TestImages.ThemesDirectory, new MediaStore(_directory));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public void EveryThemeExistsInBothOrientations()
    {
        Assert.NotEmpty(_themes.All);
        Assert.All(_themes.All.GroupBy(theme => theme.Name), theme => Assert.Equal(2, theme.DistinctBy(t => t.Orientation).Count()));
    }

    /// <summary>With the longest date and the widest values.</summary>
    [Fact]
    public void EverythingFitsTheCanvasAndTheFontsExist()
    {
        var high = new ProcessorReadings(100, 100, 5555, 444);
        SensorSnapshot[] history = [new(high, high, HasDriver: true)];
        using var painter = new ElementPainter();
        foreach (Layout theme in _themes.All)
        {
            SKRect canvas = SKRect.Create(Layout.GetSize(theme.Orientation));
            ElementContent[] contents = ElementContent.Create(theme, new DateTime(2026, 9, 28, 20, 0, 0), history);
            for (int i = 0; i < contents.Length; i++)
            {
                SKRect bounds = painter.Measure(theme.Elements[i], contents[i].Text);
                Assert.True(canvas.Contains(bounds), $"{theme.Name} {theme.Orientation}: {theme.Elements[i].Kind} at {bounds}");
                Assert.Contains(theme.Elements[i].Font, SKFontManager.Default.FontFamilies);
            }
        }
    }

    /// <summary>Otherwise a bar seems to be wrong next to the number of another metric.</summary>
    [Fact]
    public void EveryBarRingAndGraphHasItsNumber()
    {
        foreach (Layout theme in _themes.All)
        {
            IEnumerable<Metric> numbers = theme.Elements.Where(e => e.Kind == ElementKind.Value).Select(e => e.Metric);
            IEnumerable<Metric> shapes = theme.Elements
                .Where(e => e.Kind is ElementKind.Bar or ElementKind.Ring or ElementKind.Graph).Select(e => e.Metric);
            Assert.True(!shapes.Except(numbers).Any(), $"{theme.Name} {theme.Orientation}: {string.Join(", ", shapes.Except(numbers))}");
        }
    }

    [Fact]
    public void EveryBackgroundOpensAndFitsTheFrameLimit()
    {
        foreach (Layout theme in _themes.All.Where(theme => theme.Background.Path is not null))
        {
            using IPicture background = PictureFile.Load(theme.Background.Path!, Layout.GetSize(theme.Orientation));
            using var renderer = new LayoutRenderer();
            JpegFrame frame = renderer.Render(theme, ElementContent.Create(theme, DateTime.Now, []), background.Bitmap, false);
            Assert.InRange(frame.Data.Length, 1, JpegFrame.MaxLength);
        }
    }

    [Fact]
    public void ImportedLayoutsHaveTheirOwnBackgroundAndIdentity()
    {
        Layout theme = _themes.All.First(theme => theme.Background.Path is not null);
        Layout layout = _themes.Import(theme);
        Assert.NotEqual(theme.Id, layout.Id);
        Assert.StartsWith(_directory, layout.Background.Path);
        Assert.True(File.Exists(layout.Background.Path));
        Assert.Equal(layout.Background, _themes.Import(theme).Background);
    }
}
