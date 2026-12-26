using Ch690.Protocol;
using SkiaSharp;

namespace Ch690.Imaging;

/// <summary>
/// Draws a layout in the position of the display, which always receives the same 1024x600 pictures: vertical and upside
/// down layouts are only drawn turned. The elements are kept in a layer of their own, drawn only when they change, so an
/// animated background does not pay for them on every frame.
/// </summary>
public sealed class LayoutRenderer : IDisposable
{
    private readonly ElementPainter _painter = new();
    private readonly JpegFrameEncoder _encoder = new();
    private readonly SKBitmap _composed = new(JpegFrame.Width, JpegFrame.Height, SKColorType.Bgra8888, SKAlphaType.Opaque);
    private readonly SKBitmap _layer = new(JpegFrame.Width, JpegFrame.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
    private (Layout Layout, ElementContent[] Contents, bool IsFlipped, bool HasPicture)? _layerContent;

    /// <param name="volume">Shown over everything, or null when it did not change recently.</param>
    public JpegFrame Render(
        Layout layout, ElementContent[] contents, SKBitmap? picture, bool isFlipped, VolumeLevel? volume = null)
    {
        SKMatrix transform = GetTransform(layout.Orientation, isFlipped);
        using (var canvas = new SKCanvas(_composed))
        {
            canvas.Clear(ElementPainter.ParseColor(layout.Background.Color));
            if (picture is not null)
                DrawPicture(canvas, layout, picture, transform);

            UpdateLayer(layout, contents, isFlipped, hasPicture: picture is not null, transform);
            using SKPixmap pixels = _layer.PeekPixels();
            using SKImage layer = SKImage.FromPixels(pixels);
            canvas.DrawImage(layer, 0, 0, SKSamplingOptions.Default);
            if (volume is { } level)
            {
                canvas.SetMatrix(transform);
                VolumeOverlay.Draw(canvas, Layout.GetSize(layout.Orientation), level);
            }
        }

        return _encoder.Encode(_composed);
    }

    public void Dispose()
    {
        _painter.Dispose();
        _composed.Dispose();
        _layer.Dispose();
    }

    /// <summary>The top of a vertical layout is at the right of the display, like in the official software.</summary>
    private static SKMatrix GetTransform(LayoutOrientation orientation, bool isFlipped)
    {
        SKMatrix transform = orientation == LayoutOrientation.Horizontal
            ? SKMatrix.Identity
            : new SKMatrix(0, -1, JpegFrame.Width, 1, 0, 0, 0, 0, 1);
        return isFlipped
            ? transform.PostConcat(new SKMatrix(-1, 0, JpegFrame.Width, 0, -1, JpegFrame.Height, 0, 0, 1))
            : transform;
    }

    private static void DrawPicture(SKCanvas canvas, Layout layout, SKBitmap picture, SKMatrix transform)
    {
        SKRect target = layout.Background.Place(picture.Info.Size, Layout.GetSize(layout.Orientation));
        canvas.SetMatrix(transform);
        PictureScaling.Draw(canvas, picture, target);
        canvas.ResetMatrix();
    }

    private void UpdateLayer(Layout layout, ElementContent[] contents, bool isFlipped, bool hasPicture, SKMatrix transform)
    {
        if (_layerContent is { } shown && ReferenceEquals(shown.Layout, layout) && shown.IsFlipped == isFlipped
            && shown.HasPicture == hasPicture && shown.Contents.AsSpan().SequenceEqual(contents))
            return;

        using var canvas = new SKCanvas(_layer);
        float darkness = hasPicture ? layout.Background.Darkness : 0;
        canvas.Clear(SKColors.Black.WithAlpha((byte)Math.Round(darkness * byte.MaxValue)));
        canvas.SetMatrix(transform);
        for (int i = 0; i < contents.Length; i++)
            _painter.Draw(canvas, layout.Elements[i], contents[i]);
        _layerContent = (layout, contents, isFlipped, hasPicture);
    }
}
