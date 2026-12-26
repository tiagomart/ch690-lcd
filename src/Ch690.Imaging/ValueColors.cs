using SkiaSharp;

namespace Ch690.Imaging;

/// <summary>From this value on, an element has this color.</summary>
public sealed record ColorStep(float From, string Color);

public static class ValueColors
{
    /// <summary>
    /// Below the first step the element keeps its own color. Gradual colors blend from each step to the next, starting
    /// with the element's own color at its minimum.
    /// </summary>
    public static string Get(LayoutElement element, float value)
    {
        IReadOnlyList<ColorStep> steps = element.ColorSteps;
        int next = 0;
        while (next < steps.Count && steps[next].From <= value)
            next++;

        ColorStep current = next == 0 ? new ColorStep(element.Minimum, element.Color) : steps[next - 1];
        if (!element.IsGradual || next == steps.Count || value <= current.From)
            return current.Color;

        float position = (value - current.From) / (steps[next].From - current.From);
        return Blend(ElementPainter.ParseColor(current.Color), ElementPainter.ParseColor(steps[next].Color), position);
    }

    private static string Blend(SKColor from, SKColor to, float position)
    {
        return $"#{Mix(from.Red, to.Red):X2}{Mix(from.Green, to.Green):X2}{Mix(from.Blue, to.Blue):X2}";

        byte Mix(byte start, byte end) => (byte)MathF.Round(start + (end - start) * position);
    }
}
