using System.IO;
using System.Security.Cryptography;

namespace Ch690.App;

/// <summary>Copies of the files used by layouts, so they do not disappear with the originals.</summary>
public sealed class MediaStore(string directory)
{
    public string Import(string path) =>
        Import(Path.GetFileNameWithoutExtension(path), Path.GetExtension(path), File.ReadAllBytes(path));

    /// <summary>The name includes a hash of the content, so equal files are kept only once.</summary>
    public string Import(string name, string extension, byte[] content)
    {
        string hash = Convert.ToHexStringLower(SHA256.HashData(content))[..8];
        string copy = Path.Combine(directory, $"{name}-{hash}{extension}");
        if (!File.Exists(copy))
        {
            Directory.CreateDirectory(directory);

            // Only complete files get the final name, which is never written again.
            string temporary = copy + ".tmp";
            File.WriteAllBytes(temporary, content);
            File.Move(temporary, copy);
        }

        return copy;
    }
}
