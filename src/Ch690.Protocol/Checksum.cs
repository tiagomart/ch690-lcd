namespace Ch690.Protocol;

internal static class Checksum
{
    /// <summary>Sum of all bytes, truncated to 16 bits.</summary>
    public static ushort Compute(ReadOnlySpan<byte> data)
    {
        uint sum = 0;
        foreach (byte value in data)
            sum += value;

        return (ushort)sum;
    }
}
