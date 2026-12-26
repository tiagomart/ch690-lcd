using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Ch690.App;

/// <summary>What can be used from something pasted or dropped.</summary>
internal static class TransferredImages
{
    private const string PngFormat = "PNG";

    public static bool HasAny(IDataObject data) =>
        GetFiles(data).Count > 0 || data.GetDataPresent(PngFormat) || data.GetDataPresent(DataFormats.Bitmap);

    public static IReadOnlyList<string> GetFiles(IDataObject data) =>
        data.GetData(DataFormats.FileDrop) is string[] files
            ? [.. files.Where(file => PictureFile.ImageExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))]
            : [];

    /// <summary>Null when there is no image. Programs that care about transparency offer a PNG besides the usual bitmap.</summary>
    public static byte[]? ReadPng(IDataObject data)
    {
        if (data.GetData(PngFormat) is MemoryStream png)
            return png.ToArray();
        if (data.GetData(DataFormats.Bitmap) is not BitmapSource image)
            return null;

        // The usual bitmap often has a meaningless transparency, which could hide all of it.
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(image, PixelFormats.Bgr24, null, 0)));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }
}
