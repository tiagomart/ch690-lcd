namespace Ch690.Imaging;

public enum SoundStyle
{
    Bars,
    Wave,

    /// <summary>Leaves the middle free for a cover.</summary>
    Circle,

    /// <summary>Lines that move away as they get older.</summary>
    Mountains,
}

/// <summary>What is playing at a given moment. Once everything is still, the same instance stands for the whole silence.</summary>
/// <param name="rows">The last levels of every band, the newest first.</param>
/// <param name="phase">Moves the waves on, from 0 to a whole turn in radians.</param>
public sealed class SoundFrame(IReadOnlyList<IReadOnlyList<float>> rows, float phase)
{
    /// <summary>From the lowest to the highest sounds.</summary>
    public const int BandCount = 32;

    public const int RowCount = 18;

    public static SoundFrame Silent { get; } = new([.. Enumerable.Repeat(new float[BandCount], RowCount)], phase: 0);

    public IReadOnlyList<IReadOnlyList<float>> Rows => rows;

    /// <summary>From 0 to 1.</summary>
    public IReadOnlyList<float> Levels => rows[0];

    public float Phase => phase;
}
