using Ch690.Imaging;
using Ch690.Protocol;
using SkiaSharp;

namespace Ch690.Tests;

internal static class TestImages
{
    public static SKSizeI DisplaySize { get; } = new(JpegFrame.Width, JpegFrame.Height);

    public static string ThemesDirectory { get; } = Path.Combine(AppContext.BaseDirectory, "themes");

    public static JpegFrame CreateFrame()
    {
        using var bitmap = new SKBitmap(JpegFrame.Width, JpegFrame.Height);
        using var canvas = new SKCanvas(bitmap);
        using var paint = new SKPaint { Color = SKColors.Teal };
        canvas.Clear(SKColors.Black);
        canvas.DrawCircle(512, 300, 200, paint);
        return new JpegFrameEncoder().Encode(bitmap);
    }
}
