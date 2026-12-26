using Microsoft.Win32;

namespace Ch690.App;

/// <summary>Whether Windows opens the program, already in the tray, when the user signs in.</summary>
/// <param name="keyPath">Below the settings of the user.</param>
public sealed class StartupEntry(string keyPath = @"Software\Microsoft\Windows\CurrentVersion\Run")
{
    public const string TrayArgument = "--bandeja";

    /// <summary>The uninstaller removes the value with this name.</summary>
    private const string ValueName = "CH690 LCD";

    public bool IsEnabled
    {
        get
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(keyPath);
            return key?.GetValue(ValueName) is not null;
        }

        set
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(keyPath);
            if (value)
                key.SetValue(ValueName, $"\"{Environment.ProcessPath}\" {TrayArgument}");
            else
                key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }
}
