using System.IO;
using Ch690.Imaging;
using Ch690.Video;
using SkiaSharp;

namespace Ch690.App;

public static class PictureFile
{
    public static IReadOnlySet<string> VideoExtensions { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".m4v", ".mov", ".mkv", ".webm", ".avi", ".wmv",
    };

    public static IReadOnlySet<string> ImageExtensions { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".bmp", ".gif",
    };

    /// <summary>For the filter of a file dialog.</summary>
    public static string GetPattern(IEnumerable<string> extensions) =>
        string.Join(';', extensions.Select(extension => $"*{extension}"));

    /// <param name="path">An image, an animated image or a video.</param>
    /// <param name="area">The size the picture has to cover.</param>
    public static IPicture Load(string path, SKSizeI area)
    {
        if (VideoExtensions.Contains(Path.GetExtension(path)))
            return VideoPicture.Load(path, area);

        return (IPicture?)AnimatedPicture.TryLoad(path, area) ?? StillPicture.Load(path, area);
    }
}
