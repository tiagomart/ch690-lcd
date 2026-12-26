using System.IO;
using System.Text.Json;
using Ch690.Protocol;

namespace Ch690.App;

public sealed record Preferences
{
    /// <summary>The layout the user chose, shown when no program rule applies.</summary>
    public Guid? LayoutId { get; init; }

    public IReadOnlyList<ProgramRule> ProgramRules { get; init; } = [];

    /// <summary>Shown while Windows is locked, or null to change nothing.</summary>
    public Guid? LockedLayoutId { get; init; }

    public bool ShowsVolume { get; init; } = true;

    /// <summary>For displays mounted upside down; applies to every layout.</summary>
    public bool IsFlipped { get; init; }

    /// <summary>The highest level is too strong for a display seen up close.</summary>
    public int Brightness { get; init; } = 35;
}

public sealed class PreferencesStore(string path)
{
    /// <summary>Returns the defaults when there is no file yet or its content is not valid.</summary>
    public Preferences Load()
    {
        if (!File.Exists(path))
            return new Preferences();

        try
        {
            Preferences preferences = JsonFile.Read<Preferences>(path);
            return preferences with
            {
                Brightness = Math.Clamp(preferences.Brightness, 0, Brightness.MaxPercent),
                ProgramRules = [.. preferences.ProgramRules.OfType<ProgramRule>()],
            };
        }
        catch (JsonException)
        {
            return new Preferences();
        }
    }

    public void Save(Preferences preferences) => JsonFile.Write(path, preferences);
}
