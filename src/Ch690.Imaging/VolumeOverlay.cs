using SkiaSharp;

namespace Ch690.Imaging;

/// <summary>Shown over any layout for a moment when the volume changes.</summary>
internal static class VolumeOverlay
{
    private const float Width = 460;
    private const float Height = 88;
    private const float BottomMargin = 40;
    private const float FontSize = 34;

    public static void Draw(SKCanvas canvas, SKSizeI size, VolumeLevel volume)
    {
        SKRect panel = SKRect.Create((size.Width - Width) / 2, size.Height - BottomMargin - Height, Width, Height);
        using var paint = new SKPaint { IsAntialias = true, Color = new SKColor(0x12, 0x16, 0x20, 0xEB) };
        canvas.DrawRoundRect(panel, Height / 2, Height / 2, paint);

        paint.Color = SKColors.White;
        DrawSpeaker(canvas, new SKPoint(panel.Left + 52, panel.MidY), volume.IsMuted, paint);

        SKRect bar = SKRect.Create(panel.Left + 96, panel.MidY - 7, 256, 14);
        paint.Color = paint.Color.WithAlpha((byte)(volume.IsMuted ? 90 : 255));
        ShapePainter.DrawBar(canvas, bar, volume.Level, paint);

        using SKTypeface typeface = SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Bold);
        using var font = new SKFont(typeface, FontSize);
        float baseline = panel.MidY - (font.Metrics.Ascent + font.Metrics.Descent) / 2;
        canvas.DrawText($"{MathF.Round(volume.Level * 100):0}", panel.Right - 58, baseline, SKTextAlign.Center, font, paint);
    }

    private static void DrawSpeaker(SKCanvas canvas, SKPoint center, bool isMuted, SKPaint paint)
    {
        canvas.Save();
        canvas.Translate(center.X, center.Y);
        using var body = new SKPathBuilder();
        body.AddPoly([new(-20, -7), new(-11, -7), new(1, -18), new(1, 18), new(-11, 7), new(-20, 7)], close: true);
        using SKPath bodyPath = body.Detach();
        canvas.DrawPath(bodyPath, paint);

        using SKPaint line = paint.Clone();
        line.Style = SKPaintStyle.Stroke;
        line.StrokeWidth = 4;
        line.StrokeCap = SKStrokeCap.Round;
        if (isMuted)
        {
            canvas.DrawLine(9, -7, 23, 7, line);
            canvas.DrawLine(9, 7, 23, -7, line);
        }
        else
        {
            canvas.DrawArc(SKRect.Create(-6, -10, 20, 20), -50, 100, useCenter: false, line);
            canvas.DrawArc(SKRect.Create(-12, -18, 36, 36), -50, 100, useCenter: false, line);
        }

        canvas.Restore();
    }
}
