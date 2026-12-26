using Ch690.App;
using Microsoft.Win32;
using Xunit;

namespace Ch690.Tests;

public sealed class StartupEntryTests : IDisposable
{
    private readonly string _keyPath = $@"Software\Ch690LcdTests\{Guid.NewGuid():N}";

    public void Dispose() => Registry.CurrentUser.DeleteSubKeyTree(_keyPath, throwOnMissingSubKey: false);

    [Fact]
    public void CanBeTurnedOnAndOff()
    {
        var entry = new StartupEntry(_keyPath);
        Assert.False(entry.IsEnabled);
        entry.IsEnabled = true;
        Assert.True(entry.IsEnabled);
        using (RegistryKey key = Registry.CurrentUser.OpenSubKey(_keyPath)!)
            Assert.Equal($"\"{Environment.ProcessPath}\" --bandeja", key.GetValue(Assert.Single(key.GetValueNames())));

        entry.IsEnabled = false;
        entry.IsEnabled = false;
        Assert.False(entry.IsEnabled);
    }
}
