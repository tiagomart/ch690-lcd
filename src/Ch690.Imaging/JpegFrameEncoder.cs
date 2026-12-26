using Ch690.Protocol;
using SkiaSharp;

namespace Ch690.Imaging;

/// <summary>
/// Compresses rendered images with the best quality that fits in <see cref="JpegFrame.MaxLength"/>. It starts from the
/// quality of the previous image, because consecutive ones are alike and each attempt costs a whole compression.
/// </summary>
public sealed class JpegFrameEncoder
{
    /// <summary>The lowest ones only matter for extremely detailed images.</summary>
    private static readonly int[] Qualities = [90, 85, 80, 75, 70, 65, 60, 55, 50, 40, 30, 20, 10, 5, 1];

    /// <summary>Below this size the next quality is expected to fit as well.</summary>
    private const int RoomToImprove = JpegFrame.MaxLength * 3 / 4;

    private int _level;

    public JpegFrame Encode(SKBitmap bitmap)
    {
        using SKPixmap pixels = bitmap.PeekPixels();
        for (; _level < Qualities.Length; _level++)
        {
            var options = new SKJpegEncoderOptions(
                Qualities[_level], SKJpegEncoderDownsample.Downsample420, SKJpegEncoderAlphaOption.Ignore);
            using SKData jpeg = pixels.Encode(options)
                ?? throw new InvalidOperationException("The image could not be compressed.");
            if (jpeg.Size > JpegFrame.MaxLength)
                continue;

            JpegFrame frame = JpegFrame.Parse(jpeg.AsSpan());
            if (jpeg.Size < RoomToImprove && _level > 0)
                _level--;
            return frame;
        }

        _level = 0;
        throw new InvalidOperationException("The image is too detailed for the display's frame size limit.");
    }
}
