using Ch690.Imaging;
using Ch690.Sensors;
using SkiaSharp;
using Xunit;

namespace Ch690.Tests;

public sealed class MetricElementTests
{
    private static readonly LayoutElement Steps = new()
    {
        Kind = ElementKind.Value,
        Metric = Metric.CpuTemperature,
        Color = "#000000",
        ColorSteps = [new(60, "#646464"), new(80, "#FF0000")],
    };

    [Theory]
    [InlineData(20, "#000000")]
    [InlineData(59.4, "#000000")]
    [InlineData(59.6, "#646464")] // Shown as 60.
    [InlineData(79, "#646464")]
    [InlineData(80, "#FF0000")]
    [InlineData(120, "#FF0000")]
    public void TheColorFollowsTheValueShown(float temperature, string expected) =>
        Assert.Equal(expected, CreateContent(Steps, temperature).Color);

    [Theory]
    [InlineData(-5, "#000000")]
    [InlineData(30, "#323232")]
    [InlineData(60, "#646464")]
    [InlineData(70, "#B23232")]
    [InlineData(95, "#FF0000")]
    public void GradualColorsBlendBetweenTheSteps(float temperature, string expected) =>
        Assert.Equal(expected, CreateContent(Steps with { IsGradual = true }, temperature).Color);

    [Fact]
    public void MissingValuesKeepTheOwnColorAndAreEmpty()
    {
        ElementContent content = ElementContent.Create(Steps with { Kind = ElementKind.Bar }, DateTime.Now, []);
        Assert.Equal(("#000000", 0f), (content.Color, content.Level));
    }

    [Theory]
    [InlineData(20, 80, 50, 0.5)]
    [InlineData(20, 80, 10, 0)]
    [InlineData(20, 80, 90, 1)]
    [InlineData(80, 80, 90, 0)]
    public void TheLevelStaysInsideTheLimits(float minimum, float maximum, float value, float expected) => Assert.Equal(
        expected, new LayoutElement { Kind = ElementKind.Bar, Minimum = minimum, Maximum = maximum }.GetLevel(value));

    [Fact]
    public void BarsRingsAndGraphsFillAsTheyShould()
    {
        LayoutElement bar = new() { Kind = ElementKind.Bar, Width = 200, Size = 40, Color = "#FFFFFF" };
        AssertFilled(bar, full: (50, 20), empty: (150, 20));

        LayoutElement tall = bar with { Width = 40, Size = 200 };
        AssertFilled(tall, full: (20, 150), empty: (20, 50));

        LayoutElement ring = bar with { Kind = ElementKind.Ring, Size = 200, Thickness = 40 };
        AssertFilled(ring, full: (180, 100), empty: (20, 100));

        // Almost full must not look full: at 97% the gap ends right before the top.
        AssertFilled(ring with { Maximum = 50 / 0.97f }, full: (108, 20), empty: (93, 20));

        // Readings all at half height: the line is in the middle, the area is below it and nothing is above.
        LayoutElement graph = bar with { Kind = ElementKind.Graph, Width = 200, Size = 200 };
        AssertFilled(graph, full: (150, 100), empty: (150, 50));
    }

    /// <summary>The shapes are 200 pixels long, so 60 of 100 ends at 120.</summary>
    [Fact]
    public void SixtyOfAHundredFillsSixtyPercent()
    {
        LayoutElement bar = new() { Kind = ElementKind.Bar, Width = 200, Size = 22, Color = "#FFFFFF" };
        AssertFilled(bar, full: (117, 11), empty: (122, 11), temperature: 60);

        // 216 degrees clockwise from the top.
        LayoutElement ring = bar with { Kind = ElementKind.Ring, Size = 200, Thickness = 40 };
        AssertFilled(ring, full: (58, 168), empty: (46, 160), temperature: 60);

        LayoutElement graph = bar with { Kind = ElementKind.Graph, Size = 200 };
        AssertFilled(graph, full: (150, 80), empty: (150, 74), temperature: 60);
    }

    private static void AssertFilled(LayoutElement element, (int X, int Y) full, (int X, int Y) empty, float temperature = 50)
    {
        SensorSnapshot[] history = [.. Enumerable.Repeat(CreateSnapshot(temperature), 60)];
        using var bitmap = new SKBitmap(200, 200);
        using var canvas = new SKCanvas(bitmap);
        using var painter = new ElementPainter();
        canvas.Clear(SKColors.Black);
        painter.Draw(canvas, element, ElementContent.Create(element, DateTime.Now, history));
        Assert.True(bitmap.GetPixel(full.X, full.Y).Red > 240, $"{element.Kind} is not filled");
        Assert.True(bitmap.GetPixel(empty.X, empty.Y).Red < 60, $"{element.Kind} is filled too far");
    }

    private static ElementContent CreateContent(LayoutElement element, float temperature) =>
        ElementContent.Create(element, DateTime.Now, [CreateSnapshot(temperature)]);

    private static SensorSnapshot CreateSnapshot(float temperature) =>
        new(new ProcessorReadings(temperature, null, null, null), ProcessorReadings.Unavailable, HasDriver: true);
}
