using System.Buffers.Binary;

namespace Ch690.Protocol;

/// <summary>A frame already split into USB packets. It is immutable, so a still image can be resent at no cost.</summary>
public sealed class EncodedFrame
{
    private const int PacketSize = 512;
    private const int BlockHeaderSize = 7;
    private const int BlockDataSize = PacketSize - BlockHeaderSize;

    private EncodedFrame(IReadOnlyList<DisplayPacket> packets) => Packets = packets;

    public IReadOnlyList<DisplayPacket> Packets { get; }

    public static EncodedFrame Create(JpegFrame frame)
    {
        ReadOnlySpan<byte> jpeg = frame.Data.Span;

        // Like the official software, an exact multiple of the block size is followed by one block of zeros
        // that is not included in the announced block count.
        int sentBlocks = jpeg.Length / BlockDataSize + 1;
        var packets = new List<DisplayPacket>(sentBlocks + 2) { CreateStart(jpeg) };
        for (int block = 0; block < sentBlocks; block++)
        {
            int offset = block * BlockDataSize;
            int length = Math.Min(BlockDataSize, jpeg.Length - offset);
            packets.Add(CreateBlock((ushort)(block + 1), jpeg.Slice(offset, length)));
        }

        packets.Add(CreatePacket("DCLdfinish"u8));
        return new EncodedFrame(packets.AsReadOnly());
    }

    private static DisplayPacket CreateStart(ReadOnlySpan<byte> jpeg)
    {
        int announcedBlocks = (jpeg.Length + BlockDataSize - 1) / BlockDataSize;

        Span<byte> header = stackalloc byte[14];
        "Start"u8.CopyTo(header);
        header[5] = 0x01;
        BinaryPrimitives.WriteInt32LittleEndian(header[6..], jpeg.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(header[10..], Checksum.Compute(jpeg));
        BinaryPrimitives.WriteUInt16LittleEndian(header[12..], (ushort)announcedBlocks);
        return CreatePacket(header);
    }

    private static DisplayPacket CreateBlock(ushort number, ReadOnlySpan<byte> content)
    {
        Span<byte> header = stackalloc byte[BlockHeaderSize];
        "trans"u8.CopyTo(header);
        BinaryPrimitives.WriteUInt16LittleEndian(header[5..], number);
        return CreatePacket(header, content);
    }

    private static DisplayPacket CreatePacket(ReadOnlySpan<byte> header, ReadOnlySpan<byte> content = default)
    {
        var data = new byte[PacketSize];
        header.CopyTo(data);
        content.CopyTo(data.AsSpan(header.Length));
        return new DisplayPacket(DisplayEndpoint.Image, data);
    }
}
