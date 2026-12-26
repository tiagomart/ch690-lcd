using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Ch690.Programs;

/// <summary>
/// Which programs are open, by the name of their file without extension. It only reads the list Windows keeps: no
/// program is opened, inspected or changed, so games and their protections are not touched.
/// </summary>
/// <param name="Names">Every open program.</param>
/// <param name="Foreground">The one being used, or null when it is not known.</param>
public sealed partial record OpenPrograms(IReadOnlySet<string> Names, string? Foreground)
{
    public static OpenPrograms Read()
    {
        _ = GetWindowThreadProcessId(GetForegroundWindow(), out uint foregroundId);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string? foreground = null;
        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                names.Add(process.ProcessName);
                if (process.Id == foregroundId)
                    foreground = process.ProcessName;
            }
        }

        return new OpenPrograms(names, foreground);
    }

    /// <param name="name">Name of its file, without extension.</param>
    public static bool IsOpen(string name)
    {
        Process[] processes = Process.GetProcessesByName(name);
        foreach (Process process in processes)
            process.Dispose();
        return processes.Length > 0;
    }

    /// <summary>The programs with a window, which are the ones a person recognizes.</summary>
    public static IReadOnlyList<(string Name, string Title)> ReadWindows()
    {
        var windows = new List<(string Name, string Title)>();
        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                if (process.MainWindowTitle is { Length: > 0 } title)
                    windows.Add((process.ProcessName, title));
            }
        }

        return [.. windows.DistinctBy(window => window.Name).OrderBy(window => window.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint window, out uint processId);
}
