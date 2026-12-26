using Ch690.Programs;

namespace Ch690.App;

/// <summary>Shows a layout while a program is open.</summary>
/// <param name="Program">Name of its file, without extension.</param>
public sealed record ProgramRule(string Program, Guid LayoutId)
{
    /// <summary>
    /// With several of them open, the one being used wins. Leaving it for a program without a rule changes nothing, so
    /// the layout does not flicker when the user looks at something else for a moment.
    /// </summary>
    public static ProgramRule? Choose(IReadOnlyList<ProgramRule> rules, OpenPrograms open, ProgramRule? current)
    {
        ProgramRule[] active = [.. rules.Where(rule => open.Names.Contains(rule.Program))];
        return active.FirstOrDefault(rule => rule.IsFor(open.Foreground))
            ?? active.FirstOrDefault(rule => rule.IsFor(current?.Program))
            ?? active.FirstOrDefault();
    }

    public bool IsFor(string? program) => string.Equals(Program, program, StringComparison.OrdinalIgnoreCase);
}
