using System.IO;
using Ch690.Imaging;

namespace Ch690.App;

/// <summary>
/// The ready-made layouts that come with the program: ordinary layout files, listed by file name, next to the pictures
/// and videos they use.
/// </summary>
/// <param name="directory">Where the themes are installed.</param>
/// <param name="media">Keeps the backgrounds in use, so layouts do not depend on the installation.</param>
public sealed class ThemeLibrary(string directory, MediaStore media)
{
    private readonly Lazy<IReadOnlyList<Layout>> _all = new(() =>
        [.. Directory.EnumerateFiles(directory, "*.json").Order(StringComparer.Ordinal).Select(Load)]);

    public IReadOnlyList<Layout> All => _all.Value;

    /// <summary>Makes a theme into a new layout of the user.</summary>
    public Layout Import(Layout theme)
    {
        Layout layout = theme with { Id = Guid.NewGuid() };
        if (theme.Background.Path is not { } source)
            return layout;

        return layout with { Background = theme.Background with { Path = media.Import(source) } };
    }

    private static Layout Load(string path)
    {
        Layout theme = JsonFile.Read<Layout>(path).Sanitize();
        return theme.Background.Path is { } file
            ? theme with { Background = theme.Background with { Path = Path.Combine(Path.GetDirectoryName(path)!, file) } }
            : theme;
    }
}
