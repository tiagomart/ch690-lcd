using SkiaSharp;

namespace Ch690.App;

/// <summary>Aligns what is being moved with the canvas and with the other elements when it gets close to them.</summary>
public static class Snapping
{
    public const float Distance = 8;

    /// <param name="Offset">What to add to the position.</param>
    /// <param name="GuideX">Vertical line it was aligned with, if any.</param>
    /// <param name="GuideY">Horizontal line it was aligned with, if any.</param>
    public readonly record struct Result(SKPoint Offset, float? GuideX, float? GuideY);

    public static Result Snap(SKRect moving, SKSizeI canvas, IReadOnlyCollection<SKRect> others)
    {
        (float offsetX, float? guideX) = Snap(
            [moving.Left, moving.MidX, moving.Right],
            [0, canvas.Width / 2f, canvas.Width, .. others.SelectMany(r => new[] { r.Left, r.MidX, r.Right })]);
        (float offsetY, float? guideY) = Snap(
            [moving.Top, moving.MidY, moving.Bottom],
            [0, canvas.Height / 2f, canvas.Height, .. others.SelectMany(r => new[] { r.Top, r.MidY, r.Bottom })]);
        return new Result(new SKPoint(offsetX, offsetY), guideX, guideY);
    }

    private static (float Offset, float? Guide) Snap(ReadOnlySpan<float> edges, ReadOnlySpan<float> lines)
    {
        float best = Distance;
        float? guide = null;
        foreach (float line in lines)
        {
            foreach (float edge in edges)
            {
                if (Math.Abs(line - edge) < Math.Abs(best))
                {
                    best = line - edge;
                    guide = line;
                }
            }
        }

        return guide is null ? (0, null) : (best, guide);
    }
}
