using System.Buffers.Binary;

namespace Ch690.Protocol;

/// <summary>
/// The complete list of commands this project may send. Every entry was observed in captures of the official
/// software; see docs/PROTOCOLO.md before adding anything here.
/// </summary>
public static class DisplayCommands
{
    private const int PacketSize = 46;
    private const int PayloadOffset = 2;
    private const int ChecksumOffset = PacketSize - sizeof(ushort);

    public static DisplayPacket Initialize { get; } = Build([0x05, 0x01]);

    public static DisplayPacket SetBrightness(Brightness brightness) => Build([0x04, 0x00, brightness.Percent]);

    private static DisplayPacket Build(ReadOnlySpan<byte> payload)
    {
        var data = new byte[PacketSize];
        data[0] = 0xAA;
        data[1] = PacketSize;
        payload.CopyTo(data.AsSpan(PayloadOffset..ChecksumOffset));
        BinaryPrimitives.WriteUInt16LittleEndian(
            data.AsSpan(ChecksumOffset), Checksum.Compute(data.AsSpan(0, ChecksumOffset)));

        return new DisplayPacket(DisplayEndpoint.Command, data);
    }
}
