using System.Buffers.Binary;

namespace Ch690.Protocol;

/// <summary>
/// A JPEG image checked against what the official software was observed sending:
/// baseline, 1024x600, YCbCr 4:2:0, no restart intervals and no larger than the largest captured frame.
/// </summary>
public sealed class JpegFrame
{
    public const int Width = 1024;
    public const int Height = 600;

    /// <summary>Largest frame seen in the captures. The size the device can really buffer is unknown.</summary>
    public const int MaxLength = 50_872;

    private const byte StartOfImage = 0xD8;
    private const byte EndOfImage = 0xD9;
    private const byte StartOfScan = 0xDA;
    private const byte BaselineFrame = 0xC0;
    private const byte HuffmanTables = 0xC4;
    private const byte QuantizationTables = 0xDB;
    private const byte JfifHeader = 0xE0;
    private const byte Comment = 0xFE;

    private JpegFrame(byte[] data) => Data = data;

    public ReadOnlyMemory<byte> Data { get; }

    /// <exception cref="InvalidDataException">The image is outside the format confirmed for the display.</exception>
    public static JpegFrame Parse(ReadOnlySpan<byte> jpeg)
    {
        if (jpeg.Length > MaxLength)
            throw new InvalidDataException($"JPEG has {jpeg.Length} bytes; the confirmed limit is {MaxLength}.");
        if (!jpeg.StartsWith([(byte)0xFF, StartOfImage]) || !jpeg.EndsWith([(byte)0xFF, EndOfImage]))
            throw new InvalidDataException("Data is not a complete JPEG image.");

        ValidateSegments(jpeg);
        return new JpegFrame(jpeg.ToArray());
    }

    private static void ValidateSegments(ReadOnlySpan<byte> jpeg)
    {
        bool hasFrameHeader = false;
        int position = 2;
        while (position + 4 <= jpeg.Length)
        {
            if (jpeg[position] != 0xFF)
                throw new InvalidDataException("JPEG segment marker not found.");

            byte marker = jpeg[position + 1];
            int length = BinaryPrimitives.ReadUInt16BigEndian(jpeg[(position + 2)..]);
            int end = position + 2 + length;
            if (length < 2 || end > jpeg.Length)
                throw new InvalidDataException("JPEG segment is truncated.");

            switch (marker)
            {
                case StartOfScan when hasFrameHeader:
                    return;
                case BaselineFrame when !hasFrameHeader:
                    ValidateFrameHeader(jpeg[(position + 4)..end]);
                    hasFrameHeader = true;
                    break;
                case HuffmanTables or QuantizationTables or JfifHeader or Comment:
                    break;
                default:
                    throw new InvalidDataException($"JPEG segment 0x{marker:X2} is not allowed here.");
            }

            position = end;
        }

        throw new InvalidDataException("JPEG has no image data.");
    }

    private static void ValidateFrameHeader(ReadOnlySpan<byte> header)
    {
        const int componentsOffset = 6;
        const int componentSize = 3;
        ReadOnlySpan<byte> samplingFactors = [0x22, 0x11, 0x11];

        if (header.Length != componentsOffset + samplingFactors.Length * componentSize
            || header[0] != 8
            || header[5] != samplingFactors.Length)
            throw new InvalidDataException("JPEG must have three 8-bit components.");

        int height = BinaryPrimitives.ReadUInt16BigEndian(header[1..]);
        int width = BinaryPrimitives.ReadUInt16BigEndian(header[3..]);
        if (width != Width || height != Height)
            throw new InvalidDataException($"JPEG is {width}x{height}; expected {Width}x{Height}.");

        for (int i = 0; i < samplingFactors.Length; i++)
        {
            if (header[componentsOffset + i * componentSize + 1] != samplingFactors[i])
                throw new InvalidDataException("JPEG must use 4:2:0 chroma subsampling.");
        }
    }
}
