using Ch690.App;
using Xunit;

namespace Ch690.Tests;

public sealed class PreferencesTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

    private string FilePath => Path.Combine(_directory, "preferences.json");

    public void Dispose()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public void AreRestoredAfterSaving()
    {
        var saved = new Preferences { LayoutId = Guid.NewGuid(), IsFlipped = true, Brightness = 35, ProgramRules = [new("jogo", Guid.NewGuid())] };
        new PreferencesStore(FilePath).Save(saved);
        Assert.Equivalent(saved, new PreferencesStore(FilePath).Load(), strict: true);
    }

    [Theory]
    [InlineData("{ broken", 35)]
    [InlineData("{ \"Brightness\": 900 }", 100)]
    [InlineData("{ \"Brightness\": -5 }", 0)]
    public void InvalidContentNeverProducesInvalidBrightness(string content, int expected)
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(FilePath, content);
        Assert.Equal(expected, new PreferencesStore(FilePath).Load().Brightness);
    }
}
