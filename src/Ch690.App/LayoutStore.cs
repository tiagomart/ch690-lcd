using System.IO;
using System.Text.Json;
using Ch690.Imaging;

namespace Ch690.App;

/// <summary>Keeps each layout in its own file.</summary>
public sealed class LayoutStore(string directory)
{
    /// <summary>Files that are not valid layouts are ignored and left as they are.</summary>
    public List<Layout> LoadAll()
    {
        var layouts = new List<Layout>();
        if (!Directory.Exists(directory))
            return layouts;

        foreach (string path in Directory.EnumerateFiles(directory, "*.json"))
        {
            try
            {
                layouts.Add(JsonFile.Read<Layout>(path).Sanitize());
            }
            catch (JsonException)
            {
            }
        }

        return [.. layouts.OrderBy(layout => layout.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    public void Save(Layout layout) => JsonFile.Write(GetPath(layout.Id), layout);

    public void Delete(Guid id) => File.Delete(GetPath(id));

    private string GetPath(Guid id) => Path.Combine(directory, $"{id:N}.json");
}
