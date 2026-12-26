using System.Globalization;
using System.Runtime.CompilerServices;
using Ch690.Imaging;
using Ch690.Protocol;
using SkiaSharp;

namespace Ch690.Simulator.App;

/// <summary>Draws a clock, once per second, to exercise the whole pipeline from rendering to display.</summary>
public sealed class ClockFrameSource : IFrameSource
{
    public string Name => "Relógio (desenhado por nós)";

    public async IAsyncEnumerable<JpegFrame> GetFramesAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        do
        {
            yield return Render(DateTime.Now);
        }
        while (await timer.WaitForNextTickAsync(cancellationToken));
    }

    private static JpegFrame Render(DateTime now)
    {
        const float centerX = JpegFrame.Width / 2f;
        CultureInfo culture = CultureInfo.GetCultureInfo("pt-BR");

        using var bitmap = new SKBitmap(JpegFrame.Width, JpegFrame.Height);
        using var canvas = new SKCanvas(bitmap);
        using var typeface = SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Bold);
        using var timeFont = new SKFont(typeface, 210);
        using var dateFont = new SKFont(typeface, 40);
        using var timePaint = new SKPaint { Color = SKColors.White, IsAntialias = true };
        using var accentPaint = new SKPaint { Color = new SKColor(0x2D, 0xD4, 0xBF), IsAntialias = true };

        canvas.Clear(new SKColor(0x0B, 0x11, 0x1A));
        canvas.DrawText(now.ToString("HH:mm:ss", culture), centerX, 350, SKTextAlign.Center, timeFont, timePaint);
        canvas.DrawText(now.ToString("dddd, d 'de' MMMM", culture), centerX, 440, SKTextAlign.Center, dateFont, accentPaint);
        canvas.DrawRect(0, JpegFrame.Height - 12, JpegFrame.Width * (now.Second + 1) / 60f, 12, accentPaint);
        return new JpegFrameEncoder().Encode(bitmap);
    }
}
