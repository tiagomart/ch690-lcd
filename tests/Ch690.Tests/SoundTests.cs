using Ch690.Audio;
using Ch690.Imaging;
using SkiaSharp;
using Xunit;

namespace Ch690.Tests;

public sealed class SoundTests
{
    [Theory]
    [InlineData(60)]
    [InlineData(1000)]
    [InlineData(9000)]
    public void ATonePeaksInItsOwnBand(float frequency)
    {
        IReadOnlyList<float> levels = Listen(new SoundAnalyzer(), CreateTone(frequency, 0.5f)).Levels;
        int expected = (int)(SoundFrame.BandCount * Math.Log(frequency / 40) / Math.Log(14000d / 40));
        Assert.InRange(levels.Index().MaxBy(level => level.Item).Index, expected - 1, expected + 1);
        Assert.All(levels, level => Assert.InRange(level, 0, 1));
    }

    [Fact]
    public void QuietMusicMovesAsMuchAsLoudMusic()
    {
        float loud = Listen(new SoundAnalyzer(), CreateTone(440, 0.9f)).Levels.Max();
        float quiet = Listen(new SoundAnalyzer(), CreateTone(440, 0.02f)).Levels.Max();
        Assert.Equal(loud, quiet, 0.01f);
        Assert.Equal(0, Listen(new SoundAnalyzer(), CreateTone(440, 0.000003f)).Levels.Max());
    }

    /// <summary>Otherwise the same picture would be drawn and compressed all the time.</summary>
    [Fact]
    public void NothingChangesDuringSilence()
    {
        var analyzer = new SoundAnalyzer();
        var silence = new float[SoundAnalyzer.WindowLength];
        Assert.Same(SoundFrame.Silent, analyzer.Analyze(silence));
        Listen(analyzer, CreateTone(440, 0.5f));
        SoundFrame still = Listen(analyzer, silence, times: 60);
        Assert.Equal(0, still.Rows.Max(row => row.Max()));
        Assert.Same(still, analyzer.Analyze(silence));
    }

    [Fact]
    public void EveryStyleStaysInsideItsBoundsAndFollowsTheSound()
    {
        var loudest = new SoundFrame([.. Enumerable.Repeat(Enumerable.Repeat(1f, SoundFrame.BandCount).ToArray(), SoundFrame.RowCount)], 1);
        foreach (SoundStyle style in Enum.GetValues<SoundStyle>())
        {
            var element = new LayoutElement
            {
                Kind = ElementKind.Sound, SoundStyle = style, X = 300, Y = 100, Width = 400, Size = 240, Alignment = ElementAlignment.Center,
            };
            using var painter = new ElementPainter();
            SKRectI bounds = SKRectI.Ceiling(SKRect.Inflate(painter.Measure(element, ""), 2, 2));
            int silentPixels = CountPixels(painter, element, SoundFrame.Silent, bounds);
            Assert.InRange(silentPixels, 1, CountPixels(painter, element, loudest, bounds) - 1);
        }
    }

    private static int CountPixels(ElementPainter painter, LayoutElement element, SoundFrame sound, SKRectI bounds)
    {
        using var bitmap = new SKBitmap(600, 440);
        using (var canvas = new SKCanvas(bitmap))
            painter.Draw(canvas, element, ElementContent.Create(element, DateTime.Now, [], sound: sound));

        int count = 0;
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y).Alpha == 0)
                    continue;
                Assert.True(bounds.Contains(x, y), $"{element.SoundStyle} at {x}, {y}");
                count++;
            }
        }

        return count;
    }

    private static SoundFrame Listen(SoundAnalyzer analyzer, float[] samples, int times = 10)
    {
        SoundFrame frame = SoundFrame.Silent;
        for (int i = 0; i < times; i++)
            frame = analyzer.Analyze(samples);
        return frame;
    }

    private static float[] CreateTone(float frequency, float volume) =>
        [.. Enumerable.Range(0, SoundAnalyzer.WindowLength)
            .Select(i => volume * MathF.Sin(MathF.Tau * frequency * i / SoundAnalyzer.SampleRate))];
}
