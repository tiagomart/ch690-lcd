using System.IO;
using System.Windows.Media.Imaging;
using Ch690.Imaging;

namespace Ch690.App;

internal static class FrameImage
{
    /// <summary>Exactly what goes to the display, turned back to the reading position.</summary>
    public static BitmapSource Create(ShownFrame frame)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = new MemoryStream(frame.Jpeg.Data.ToArray());
        image.Rotation = (frame.Orientation, frame.IsFlipped) switch
        {
            (LayoutOrientation.Horizontal, false) => Rotation.Rotate0,
            (LayoutOrientation.Horizontal, true) => Rotation.Rotate180,
            (LayoutOrientation.Vertical, false) => Rotation.Rotate270,
            _ => Rotation.Rotate90,
        };
        image.EndInit();
        image.Freeze();
        return image;
    }
}
