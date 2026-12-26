using System.Globalization;
using System.Text;
using SkiaSharp;

namespace Ch690.Imaging;

/// <summary>Measures and draws layout elements. The editor uses the same measures, so selections match the display.</summary>
public sealed class ElementPainter : IDisposable
{
    private readonly Dictionary<(string Font, TextWeight Weight), SKTypeface> _typefaces = [];
    private readonly Dictionary<int, SKTypeface?> _fallbacks = [];
    private readonly SKPaint _paint = new() { IsAntialias = true };

    public static SKColor ParseColor(string color) => SKColor.TryParse(color, out SKColor parsed) ? parsed : SKColors.White;

    public SKRect Measure(LayoutElement element, string text)
    {
        if (element.Kind == ElementKind.Image)
            return Rotate(Align(element, element.Width, element.Size), element.Rotation);
        if (!element.HasText)
            return Align(element, element.HasWidth ? element.Width : element.Size, element.Size);

        using SKFont font = CreateFont(element, text);
        return Align(element, element.HasWidth ? element.Width : font.MeasureText(text), font.Metrics.Descent - font.Metrics.Ascent);
    }

    public void Draw(SKCanvas canvas, LayoutElement element, ElementContent content)
    {
        _paint.Color = ParseColor(content.Color).WithAlpha((byte)Math.Round(element.Opacity * byte.MaxValue));
        SKRect bounds = Measure(element, content.Text);
        switch (element.Kind)
        {
            case ElementKind.Image:
                if (content.Image is { } image)
                    DrawImage(canvas, element, image.Bitmap);
                break;
            case ElementKind.Box:
                canvas.DrawRoundRect(bounds, element.CornerRadius, element.CornerRadius, _paint);
                break;
            case ElementKind.Bar:
                ShapePainter.DrawBar(canvas, bounds, content.Level, _paint);
                break;
            case ElementKind.Ring:
                ShapePainter.DrawRing(canvas, bounds, element.Thickness, content.Level, _paint);
                break;
            case ElementKind.Graph:
                ShapePainter.DrawGraph(canvas, bounds, element, content.History ?? [], _paint);
                break;
            case ElementKind.Sound:
                SoundPainter.Draw(
                    canvas, bounds, element.SoundStyle, content.Sound ?? SoundFrame.Silent, _paint, ParseColor(element.EndColor));
                break;
            case ElementKind.MusicCover:
                if (content.Text.Length > 0)
                    DrawCover(canvas, bounds, element.CornerRadius, content.Image?.Bitmap);
                break;
            default:
                DrawText(canvas, element, content.Text, bounds);
                break;
        }
    }

    public void Dispose()
    {
        foreach (SKTypeface? typeface in _typefaces.Values.Concat(_fallbacks.Values))
            typeface?.Dispose();
        _paint.Dispose();
    }

    /// <summary>The area taken by a rotated rectangle.</summary>
    private static SKRect Rotate(SKRect rect, float degrees) =>
        SKMatrix.CreateRotationDegrees(degrees, rect.MidX, rect.MidY).MapRect(rect);

    private void DrawImage(SKCanvas canvas, LayoutElement element, SKBitmap bitmap)
    {
        SKRect target = Align(element, element.Width, element.Size);
        canvas.Save();
        canvas.RotateDegrees(element.Rotation, target.MidX, target.MidY);
        PictureScaling.Draw(canvas, bitmap, target, _paint);
        canvas.Restore();
    }

    private void DrawText(SKCanvas canvas, LayoutElement element, string text, SKRect bounds)
    {
        using SKFont font = CreateFont(element, text);
        string shown = element.HasWidth ? Shorten(text, font, element.Width) : text;
        float room = bounds.Width - font.MeasureText(shown);
        float left = bounds.Left + element.Alignment switch
        {
            ElementAlignment.Center => room / 2,
            ElementAlignment.Right => room,
            _ => 0,
        };
        canvas.DrawText(shown, left, bounds.Top - font.Metrics.Ascent, SKTextAlign.Left, font, _paint);
    }

    /// <summary>Ends with an ellipsis what does not fit.</summary>
    private static string Shorten(string text, SKFont font, float width)
    {
        const string ellipsis = "…";
        if (font.MeasureText(text) <= width)
            return text;

        int[] starts = StringInfo.ParseCombiningCharacters(text);
        for (int count = starts.Length - 1; count > 0; count--)
        {
            string shortened = text[..starts[count]].TrimEnd() + ellipsis;
            if (font.MeasureText(shortened) <= width)
                return shortened;
        }

        return "";
    }

    /// <summary>Covers that are not square, like the ones of videos, lose their sides.</summary>
    private void DrawCover(SKCanvas canvas, SKRect bounds, float cornerRadius, SKBitmap? cover)
    {
        using var shape = new SKRoundRect(bounds, Math.Min(cornerRadius, bounds.Width / 2));
        if (cover is null)
        {
            DrawMissingCover(canvas, bounds, shape);
            return;
        }

        float scale = Math.Max(bounds.Width / cover.Width, bounds.Height / cover.Height);
        SKSize size = new(cover.Width * scale, cover.Height * scale);
        canvas.Save();
        canvas.ClipRoundRect(shape, antialias: true);
        PictureScaling.Draw(
            canvas, cover, SKRect.Create(bounds.MidX - size.Width / 2, bounds.MidY - size.Height / 2, size.Width, size.Height), _paint);
        canvas.Restore();
    }

    /// <summary>A musical note.</summary>
    private void DrawMissingCover(SKCanvas canvas, SKRect bounds, SKRoundRect shape)
    {
        using SKPaint panel = _paint.Clone();
        panel.Color = _paint.Color.WithAlpha((byte)(_paint.Color.Alpha * 0.15f));
        canvas.DrawRoundRect(shape, panel);

        canvas.Save();
        canvas.Translate(bounds.MidX, bounds.MidY);
        canvas.Scale(bounds.Width / 100);
        canvas.DrawOval(-9, 19, 11, 8, _paint);
        canvas.DrawRect(-3, -26, 5, 45, _paint);
        using var flag = new SKPathBuilder();
        flag.AddPoly([new(-3, -28), new(20, -20), new(20, -8), new(-3, -16)], close: true);
        using SKPath flagPath = flag.Detach();
        canvas.DrawPath(flagPath, _paint);
        canvas.Restore();
    }

    private static SKRect Align(LayoutElement element, float width, float height)
    {
        float left = element.Alignment switch
        {
            ElementAlignment.Center => element.X - width / 2,
            ElementAlignment.Right => element.X - width,
            _ => element.X,
        };
        return SKRect.Create(left, element.Y, width, height);
    }

    /// <summary>Texts the chosen font cannot write, such as Japanese titles, use one of Windows that can.</summary>
    private SKFont CreateFont(LayoutElement element, string text)
    {
        (string, TextWeight) key = (element.Font, element.Weight);
        if (!_typefaces.TryGetValue(key, out SKTypeface? typeface))
        {
            typeface = SKTypeface.FromFamilyName(
                element.Font, (SKFontStyleWeight)element.Weight,
                SKFontStyleWidth.Normal, SKFontStyleSlant.Upright);
            _typefaces.Add(key, typeface);
        }

        var font = new SKFont(typeface, element.Size);
        Rune missing = text.EnumerateRunes().FirstOrDefault(rune => font.GetGlyph(rune.Value) == 0);
        if (missing.Value == 0)
            return font;

        if (!_fallbacks.TryGetValue(missing.Value, out SKTypeface? fallback))
        {
            fallback = SKFontManager.Default.MatchCharacter(missing.Value);
            _fallbacks.Add(missing.Value, fallback);
        }

        font.Typeface = fallback ?? typeface;
        return font;
    }
}
