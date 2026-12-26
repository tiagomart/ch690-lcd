using SkiaSharp;

namespace Ch690.Imaging;

/// <summary>Draws the shapes that show a metric. The empty part has the same color, much more transparent.</summary>
internal static class ShapePainter
{
    private const float EmptyOpacity = 0.2f;
    private const float GraphFillOpacity = 0.25f;
    private const float GraphLineWidth = 4;

    /// <summary>One reading per second makes one minute.</summary>
    private const int GraphReadings = 60;

    /// <summary>Wide bars fill to the right and tall ones fill upwards.</summary>
    public static void DrawBar(SKCanvas canvas, SKRect bounds, float level, SKPaint paint)
    {
        float radius = Math.Min(bounds.Width, bounds.Height) / 2;
        using SKPaint empty = CreateFaded(paint, EmptyOpacity);
        canvas.DrawRoundRect(bounds, radius, radius, empty);
        if (level <= 0)
            return;

        SKRect full = bounds.Width >= bounds.Height
            ? SKRect.Create(bounds.Left, bounds.Top, bounds.Width * level, bounds.Height)
            : SKRect.Create(bounds.Left, bounds.Bottom - bounds.Height * level, bounds.Width, bounds.Height * level);

        // Clipping keeps the round start even when the filled part is shorter than the rounding.
        using var shape = new SKRoundRect(bounds, radius);
        canvas.Save();
        canvas.ClipRoundRect(shape, antialias: true);
        canvas.DrawRoundRect(full, radius, radius, paint);
        canvas.Restore();
    }

    /// <summary>Starts at the top and fills clockwise.</summary>
    public static void DrawRing(SKCanvas canvas, SKRect bounds, float thickness, float level, SKPaint paint)
    {
        float width = Math.Min(thickness, bounds.Width / 2);
        SKRect circle = SKRect.Inflate(bounds, -width / 2, -width / 2);
        using SKPaint empty = CreateFaded(paint, EmptyOpacity);
        using SKPaint full = paint.Clone();
        foreach (SKPaint stroke in new[] { empty, full })
        {
            stroke.Style = SKPaintStyle.Stroke;
            stroke.StrokeWidth = width;
        }

        canvas.DrawOval(circle, empty);
        if (level >= 1)
            canvas.DrawOval(circle, full);
        else if (level > 0)
            canvas.DrawArc(circle, startAngle: -90, sweepAngle: 360 * level, useCenter: false, full);
    }

    /// <summary>The newest reading is at the right. Missing readings leave a gap.</summary>
    public static void DrawGraph(
        SKCanvas canvas, SKRect bounds, LayoutElement element, IReadOnlyList<Sensors.SensorSnapshot> history, SKPaint paint)
    {
        using SKPaint fill = CreateFaded(paint, GraphFillOpacity);
        using SKPaint line = paint.Clone();
        line.Style = SKPaintStyle.Stroke;
        line.StrokeWidth = GraphLineWidth;
        line.StrokeJoin = SKStrokeJoin.Round;

        canvas.Save();
        canvas.ClipRect(bounds);
        float step = bounds.Width / (GraphReadings - 1);
        var points = new List<SKPoint>(history.Count);
        for (int i = 0; i < history.Count; i++)
        {
            if (MetricInfo.Read(element.Metric, history[i]) is { } value)
            {
                // Half a line of margin, so the line is not cut at the limits.
                float height = (bounds.Height - GraphLineWidth) * element.GetLevel(value);
                points.Add(new SKPoint(
                    bounds.Right - (history.Count - 1 - i) * step, bounds.Bottom - GraphLineWidth / 2 - height));
            }
            else
            {
                DrawPart();
            }
        }

        DrawPart();
        canvas.Restore();

        void DrawPart()
        {
            if (points.Count > 1)
            {
                using var top = new SKPathBuilder();
                top.AddPoly([.. points], close: false);
                using SKPath topPath = top.Detach();
                using var area = new SKPathBuilder();
                area.AddPoly(
                    [.. points, new SKPoint(points[^1].X, bounds.Bottom), new SKPoint(points[0].X, bounds.Bottom)], close: true);
                using SKPath areaPath = area.Detach();
                canvas.DrawPath(areaPath, fill);
                canvas.DrawPath(topPath, line);
            }

            points.Clear();
        }
    }

    private static SKPaint CreateFaded(SKPaint paint, float opacity)
    {
        SKPaint faded = paint.Clone();
        faded.Color = paint.Color.WithAlpha((byte)(paint.Color.Alpha * opacity));
        return faded;
    }
}
