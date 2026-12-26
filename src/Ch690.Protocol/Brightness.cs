namespace Ch690.Protocol;

public readonly record struct Brightness
{
    public const int MaxPercent = 100;

    public Brightness(int percent)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(percent);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(percent, MaxPercent);
        Percent = (byte)percent;
    }

    public byte Percent { get; }
}
