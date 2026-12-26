using System.Buffers.Binary;

namespace Ch690.Simulator;

public sealed record CapturedTransfer(DateTimeOffset Timestamp, byte Endpoint, byte[] Data);

/// <summary>Reads the data sent to the display from a USBPcap file.</summary>
public static class CaptureReader
{
    private const uint LittleEndianPcapMagic = 0xA1B2C3D4;
    private const uint UsbPcapLinkType = 249;
    private const byte BulkTransfer = 3;

    public static IEnumerable<CapturedTransfer> ReadSentTransfers(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 1 << 20);
        ReadFileHeader(stream);

        var recordHeader = new byte[16];
        while (stream.ReadAtLeast(recordHeader, recordHeader.Length, throwOnEndOfStream: false) == recordHeader.Length)
        {
            var record = new byte[BinaryPrimitives.ReadUInt32LittleEndian(recordHeader.AsSpan(8))];
            if (stream.ReadAtLeast(record, record.Length, throwOnEndOfStream: false) < record.Length)
                yield break; // The capture was stopped while writing this record.

            if (ParseSentTransfer(recordHeader, record) is { } transfer)
                yield return transfer;
        }
    }

    private static void ReadFileHeader(Stream stream)
    {
        Span<byte> header = stackalloc byte[24];
        stream.ReadExactly(header);
        if (BinaryPrimitives.ReadUInt32LittleEndian(header) != LittleEndianPcapMagic
            || BinaryPrimitives.ReadUInt32LittleEndian(header[20..]) != UsbPcapLinkType)
            throw new InvalidDataException("The file is not a USBPcap capture.");
    }

    private static CapturedTransfer? ParseSentTransfer(ReadOnlySpan<byte> recordHeader, ReadOnlySpan<byte> record)
    {
        int headerLength = BinaryPrimitives.ReadUInt16LittleEndian(record);
        bool isCompletion = (record[16] & 1) != 0;
        byte endpoint = record[21];
        bool isInput = (endpoint & 0x80) != 0;
        if (isCompletion || isInput || record[22] != BulkTransfer || record.Length == headerLength)
            return null;

        DateTimeOffset timestamp = DateTimeOffset
            .FromUnixTimeSeconds(BinaryPrimitives.ReadUInt32LittleEndian(recordHeader))
            .AddMicroseconds(BinaryPrimitives.ReadUInt32LittleEndian(recordHeader[4..]));
        return new CapturedTransfer(timestamp, endpoint, record[headerLength..].ToArray());
    }
}
