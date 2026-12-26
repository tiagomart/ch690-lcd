using System.Runtime.InteropServices;
using Windows.Win32.Media.MediaFoundation;

namespace Ch690.Video;

internal static class MediaAttributes
{
    public delegate void Getter<T>(IMFAttributes attributes, out T value);

    /// <summary>Reads an attribute that not every video has.</summary>
    public static T? TryGet<T>(this IMFAttributes attributes, Getter<T> get)
        where T : struct
    {
        try
        {
            get(attributes, out T value);
            return value;
        }
        catch (COMException)
        {
            return null;
        }
    }
}
