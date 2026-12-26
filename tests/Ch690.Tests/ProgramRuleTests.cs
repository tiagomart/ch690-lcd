using Ch690.App;
using Ch690.Programs;
using Xunit;

namespace Ch690.Tests;

public sealed class ProgramRuleTests
{
    private static readonly ProgramRule First = new("first", Guid.NewGuid());
    private static readonly ProgramRule Second = new("second", Guid.NewGuid());

    [Fact]
    public void NothingIsChosenWithoutAnOpenProgram() => Assert.Null(Choose(null, First, "explorer"));

    [Fact]
    public void TheProgramBeingUsedWins()
    {
        Assert.Equal(Second, Choose("SECOND", First, "first", "second"));
        Assert.Equal(First, Choose("first", Second, "first", "second"));
    }

    [Fact]
    public void LookingAtAnotherProgramChangesNothing() =>
        Assert.Equal(Second, Choose("explorer", Second, "first", "second", "explorer"));

    [Fact]
    public void WhenOneClosesTheOtherTakesOver() => Assert.Equal(First, Choose("explorer", Second, "first", "explorer"));

    [Fact]
    public void ThisVeryProgramIsFound() =>
        Assert.Contains(Path.GetFileNameWithoutExtension(Environment.ProcessPath!), OpenPrograms.Read().Names);

    private static ProgramRule? Choose(string? foreground, ProgramRule? current, params string[] names) =>
        ProgramRule.Choose(
            [First, Second], new OpenPrograms(names.ToHashSet(StringComparer.OrdinalIgnoreCase), foreground), current);
}
