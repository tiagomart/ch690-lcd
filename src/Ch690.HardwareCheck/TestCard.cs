using Ch690.Imaging;
using Ch690.Protocol;
using SkiaSharp;

namespace Ch690.HardwareCheck;

/// <summary>A still image that makes wrong colors, orientation or cropping easy to notice.</summary>
internal static class TestCard
{
    private const int Margin = 10;

    public static JpegFrame Create()
    {
        using var bitmap = new SKBitmap(JpegFrame.Width, JpegFrame.Height);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(new SKColor(16, 24, 48));

        using var border = new SKPaint { Color = SKColors.White, Style = SKPaintStyle.Stroke, StrokeWidth = 4 };
        canvas.DrawRect(Margin, Margin, JpegFrame.Width - 2 * Margin, JpegFrame.Height - 2 * Margin, border);

        DrawText(canvas, "TESTE 2", y: 170, size: 110);
        DrawText(canvas, "Imagem criada pelo nosso programa", y: 250, size: 44);
        DrawBars(canvas);
        return new JpegFrameEncoder().Encode(bitmap);
    }

    private static void DrawBars(SKCanvas canvas)
    {
        const int left = 112, top = 320, width = 200, height = 130;
        (string Name, SKColor Color)[] bars =
        [
            ("Vermelho", SKColors.Red), ("Verde", SKColors.Lime), ("Azul", SKColors.Blue), ("Branco", SKColors.White),
        ];

        using var fill = new SKPaint();
        for (int i = 0; i < bars.Length; i++)
        {
            int x = left + i * width;
            fill.Color = bars[i].Color;
            canvas.DrawRect(x, top, width, height, fill);
            DrawText(canvas, bars[i].Name, y: top + height + 50, size: 34, x + width / 2);
        }
    }

    private static void DrawText(SKCanvas canvas, string text, float y, float size, float x = JpegFrame.Width / 2f)
    {
        using SKTypeface typeface = SKTypeface.FromFamilyName("Segoe UI");
        using var font = new SKFont(typeface, size);
        using var paint = new SKPaint { Color = SKColors.White, IsAntialias = true };
        canvas.DrawText(text, x, y, SKTextAlign.Center, font, paint);
    }
}
