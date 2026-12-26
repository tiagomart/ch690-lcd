using SkiaSharp;

namespace Ch690.Imaging;

/// <summary>Draws the sound that is playing, blending the two colors of the element.</summary>
internal static class SoundPainter
{
    /// <summary>The space between bars, compared to the space of each one.</summary>
    private const float Gap = 0.36f;

    /// <param name="paint">Has the color and the opacity of the element.</param>
    /// <param name="end">The color blended with it.</param>
    public static void Draw(SKCanvas canvas, SKRect bounds, SoundStyle style, SoundFrame sound, SKPaint paint, SKColor end)
    {
        using SKPaint brush = paint.Clone();
        end = end.WithAlpha(paint.Color.Alpha);
        switch (style)
        {
            case SoundStyle.Wave:
                DrawWave(canvas, bounds, sound, brush, paint.Color, end);
                break;
            case SoundStyle.Circle:
                DrawCircle(canvas, bounds, sound, brush, paint.Color, end);
                break;
            case SoundStyle.Mountains:
                DrawMountains(canvas, bounds, sound, brush, paint.Color, end);
                break;
            default:
                DrawBars(canvas, bounds, sound, brush, paint.Color, end);
                break;
        }
    }

    /// <summary>With a reflection below, as if they stood on water.</summary>
    private static void DrawBars(SKCanvas canvas, SKRect bounds, SoundFrame sound, SKPaint brush, SKColor start, SKColor end)
    {
        const float reflection = 0.28f;
        const byte reflectionAlpha = 90;
        float slot = bounds.Width / SoundFrame.BandCount;
        float width = slot * (1 - Gap);
        float ground = bounds.Bottom - bounds.Height * reflection;
        float room = ground - bounds.Top;

        using SKShader up = SKShader.CreateLinearGradient(
            new SKPoint(0, ground), new SKPoint(0, bounds.Top), [start, end], SKShaderTileMode.Clamp);
        using SKShader down = SKShader.CreateLinearGradient(
            new SKPoint(0, ground), new SKPoint(0, bounds.Bottom),
            [Fade(start, reflectionAlpha), start.WithAlpha(0)], SKShaderTileMode.Clamp);
        for (int i = 0; i < SoundFrame.BandCount; i++)
        {
            float left = bounds.Left + i * slot + slot * Gap / 2;
            float height = Math.Max(room * sound.Levels[i], Math.Min(width, room));
            brush.Shader = up;
            canvas.DrawRoundRect(left, ground - height, width, height, width / 2, width / 2, brush);
            brush.Shader = down;
            canvas.DrawRoundRect(left, ground + 3, width, height * reflection, width / 2, width / 2, brush);
        }

        brush.Shader = null;
    }

    /// <summary>Three ribbons over each other, one for each part of the sound: low, middle and high.</summary>
    private static void DrawWave(SKCanvas canvas, SKRect bounds, SoundFrame sound, SKPaint brush, SKColor start, SKColor end)
    {
        const int steps = 96;
        const float lineWidth = 3;
        const byte fillAlpha = 80;
        (float Turns, float Speed, float Height)[] ribbons = [(1.5f, 1, 1), (2.5f, -1, 0.72f), (4, 2, 0.5f)];
        const int bandsPerRibbon = SoundFrame.BandCount / 3;
        float half = bounds.Height / 2 - lineWidth;
        for (int ribbon = 0; ribbon < ribbons.Length; ribbon++)
        {
            (float turns, float speed, float height) = ribbons[ribbon];
            float level = sound.Levels.Skip(ribbon * bandsPerRibbon).Take(bandsPerRibbon).Average();
            var top = new SKPoint[steps + 1];
            var bottom = new SKPoint[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float position = (float)i / steps;

                // Narrow at the sides and moved by the sounds of its own part in between.
                float detail = GetLevel(sound.Levels, ribbon * bandsPerRibbon + Mirror(position) * (bandsPerRibbon - 1));
                float amplitude = half * height * MathF.Sin(MathF.PI * position) * MathF.Min(0.8f * level + 0.6f * detail, 1);
                float angle = MathF.Tau * turns * position + speed * sound.Phase;
                float x = bounds.Left + bounds.Width * position;
                top[i] = new SKPoint(x, bounds.MidY + amplitude * MathF.Sin(angle));
                bottom[steps - i] = new SKPoint(x, bounds.MidY + amplitude * MathF.Sin(angle + 2.2f));
            }

            SKColor[] colors = ribbon % 2 == 0 ? [start, end] : [end, start];
            using SKShader lineColors = SKShader.CreateLinearGradient(
                new SKPoint(bounds.Left, 0), new SKPoint(bounds.Right, 0), colors, SKShaderTileMode.Clamp);
            using SKShader fillColors = SKShader.CreateLinearGradient(
                new SKPoint(bounds.Left, 0), new SKPoint(bounds.Right, 0),
                [Fade(colors[0], fillAlpha), Fade(colors[1], fillAlpha)], SKShaderTileMode.Clamp);
            brush.Shader = fillColors;
            brush.Style = SKPaintStyle.Fill;
            DrawLine(canvas, [.. top, .. bottom], close: true, brush);
            brush.Shader = lineColors;
            brush.Style = SKPaintStyle.Stroke;
            brush.StrokeWidth = lineWidth;
            DrawLine(canvas, top, close: false, brush);
        }

        brush.Shader = null;
    }

    /// <summary>The same on both sides, with the lowest sounds at the bottom, around a disc that beats with them.</summary>
    private static void DrawCircle(SKCanvas canvas, SKRect bounds, SoundFrame sound, SKPaint brush, SKColor start, SKColor end)
    {
        const float innerSize = 0.66f;
        const byte beatAlpha = 44;
        float outer = bounds.Width / 2;
        float width = MathF.PI * outer * innerSize / SoundFrame.BandCount * (1 - Gap);
        float inner = outer * innerSize + width;
        float room = outer - inner - width / 2;

        brush.Color = Fade(start, beatAlpha);
        canvas.DrawCircle(bounds.MidX, bounds.MidY, inner + room * sound.Levels.Take(4).Average(), brush);
        brush.Style = SKPaintStyle.Stroke;
        brush.StrokeCap = SKStrokeCap.Round;
        brush.StrokeWidth = width;
        for (int i = 0; i < SoundFrame.BandCount; i++)
        {
            float position = (i + 0.5f) / SoundFrame.BandCount;
            (float sin, float cos) = MathF.SinCos(MathF.PI * position);
            float tip = inner + Math.Max(room * sound.Levels[i], 0.1f);
            brush.Color = Mix(start, end, position);
            foreach (float side in new[] { -sin, sin })
            {
                canvas.DrawLine(
                    bounds.MidX + side * inner, bounds.MidY + cos * inner, bounds.MidX + side * tip, bounds.MidY + cos * tip, brush);
            }
        }
    }

    /// <summary>The newest line is in front, with the lowest sounds in the middle, and hides what is behind it.</summary>
    private static void DrawMountains(SKCanvas canvas, SKRect bounds, SoundFrame sound, SKPaint brush, SKColor start, SKColor end)
    {
        const int steps = 96;
        const float peak = 0.42f;
        const float farWidth = 0.55f;
        float top = bounds.Top + bounds.Height * peak;
        float bottom = bounds.Bottom - 2;
        for (int row = sound.Rows.Count - 1; row >= 0; row--)
        {
            // Lines get closer to each other, narrower and lower in the distance.
            float distance = (float)row / (sound.Rows.Count - 1);
            float nearness = (1 - distance) * (1 - distance);
            float ground = top + (bottom - top) * nearness;
            float width = bounds.Width * (farWidth + (1 - farWidth) * nearness);
            float height = bounds.Height * peak * (0.45f + 0.55f * nearness);
            var line = new SKPoint[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float position = (float)i / steps;
                float slope = MathF.Sin(MathF.PI * position);
                float level = GetSmoothLevel(sound.Rows[row], (1 - Mirror(position)) * (SoundFrame.BandCount - 1));
                line[i] = new SKPoint(bounds.MidX + width * (position - 0.5f), ground - height * level * slope);
            }

            SKColor color = Mix(start, end, distance);
            brush.Style = SKPaintStyle.Fill;
            brush.Color = Mix(SKColors.Black, color, 0.12f).WithAlpha(color.Alpha);
            DrawLine(canvas, line, close: true, brush);
            brush.Style = SKPaintStyle.Stroke;
            brush.StrokeWidth = 1.5f + 1.5f * nearness;
            brush.Color = color;
            DrawLine(canvas, line, close: false, brush);
        }
    }

    private static void DrawLine(SKCanvas canvas, SKPoint[] points, bool close, SKPaint paint)
    {
        using var builder = new SKPathBuilder();
        builder.AddPoly(points, close);
        using SKPath path = builder.Detach();
        canvas.DrawPath(path, paint);
    }

    /// <summary>From 0 at the sides to 1 in the middle.</summary>
    private static float Mirror(float position) => 1 - Math.Abs(2 * position - 1);

    /// <summary>Rounded between two bands, so lines have no corners.</summary>
    private static float GetLevel(IReadOnlyList<float> levels, float band)
    {
        int index = Math.Min((int)band, levels.Count - 2);
        float position = band - index;
        position = position * position * (3 - 2 * position);
        return levels[index] + (levels[index + 1] - levels[index]) * position;
    }

    /// <summary>Also mixes the neighbors, which turns peaks into hills.</summary>
    private static float GetSmoothLevel(IReadOnlyList<float> levels, float band) =>
        (GetLevel(levels, Math.Max(band - 1, 0)) + 2 * GetLevel(levels, band) + GetLevel(levels, Math.Min(band + 1, levels.Count - 1))) / 4;

    private static SKColor Fade(SKColor color, byte alpha) => color.WithAlpha((byte)(color.Alpha * alpha / byte.MaxValue));

    private static SKColor Mix(SKColor from, SKColor to, float position)
    {
        return new SKColor(Blend(from.Red, to.Red), Blend(from.Green, to.Green), Blend(from.Blue, to.Blue), Blend(from.Alpha, to.Alpha));

        byte Blend(byte start, byte end) => (byte)MathF.Round(start + (end - start) * position);
    }
}
