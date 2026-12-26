using System.Buffers.Binary;
using Ch690.Protocol;

namespace Ch690.Simulator;

public enum DisplayState
{
    Off,
    ShowingFrame,
    PlayingLogo,
}

/// <summary>
/// Stand-in for the real screen. It rejects anything the official software was not observed sending.
/// The format is checked from its own literals, on purpose, so a mistake in Ch690.Protocol cannot hide here.
/// </summary>
public sealed class VirtualDisplay(TimeProvider timeProvider) : IDisplayTransport
{
    /// <summary>Time without frames before the logo plays, and the logo's length, as observed on the device.</summary>
    public static readonly TimeSpan FrameTimeout = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan LogoDuration = TimeSpan.FromSeconds(2);

    private readonly Lock _gate = new();
    private Transfer? _transfer;
    private long? _lastFrameTimestamp;
    private int _brightness = 100;
    private long _frameCount;

    /// <summary>Raised on the sending thread with the JPEG bytes of each complete frame.</summary>
    public event Action<ReadOnlyMemory<byte>>? FrameReceived;

    public int Brightness
    {
        get { lock (_gate) return _brightness; }
    }

    public long FrameCount
    {
        get { lock (_gate) return _frameCount; }
    }

    public DisplayState State
    {
        get
        {
            lock (_gate)
            {
                if (_lastFrameTimestamp is not { } last)
                    return DisplayState.Off;

                TimeSpan idle = timeProvider.GetElapsedTime(last);
                if (idle < FrameTimeout)
                    return DisplayState.ShowingFrame;
                return idle < FrameTimeout + LogoDuration ? DisplayState.PlayingLogo : DisplayState.Off;
            }
        }
    }

    public void Send(DisplayPacket packet) => Receive((byte)packet.Endpoint, packet.Data.Span);

    /// <exception cref="ProtocolViolationException">The transfer does not match the documented protocol.</exception>
    public void Receive(byte endpoint, ReadOnlySpan<byte> data)
    {
        byte[]? completedFrame = null;
        lock (_gate)
        {
            switch (endpoint)
            {
                case 0x02:
                    completedFrame = ReceiveImagePacket(data);
                    break;
                case 0x04:
                    ReceiveCommand(data);
                    break;
                default:
                    throw new ProtocolViolationException($"Unknown endpoint 0x{endpoint:X2}.");
            }
        }

        if (completedFrame is not null)
            FrameReceived?.Invoke(completedFrame);
    }

    private byte[]? ReceiveImagePacket(ReadOnlySpan<byte> data)
    {
        Require(data.Length == 512, "Image packets must have 512 bytes.");

        if (data.StartsWith("Start"u8))
        {
            Require(_transfer is null, "A new frame started before the previous one finished.");
            _transfer = Transfer.Begin(data);
            return null;
        }

        Require(_transfer is not null, "Image data arrived without a start packet.");
        if (data.StartsWith("trans"u8))
        {
            _transfer!.Append(data);
            return null;
        }

        Require(data.StartsWith("DCLdfinish"u8), "Unknown image packet.");
        RequireZeros(data[10..]);
        byte[] frame = _transfer!.Complete();
        _transfer = null;
        _lastFrameTimestamp = timeProvider.GetTimestamp();
        _frameCount++;
        return frame;
    }

    private void ReceiveCommand(ReadOnlySpan<byte> data)
    {
        Require(_transfer is null, "A command arrived in the middle of a frame.");
        Require(data.Length == 46 && data[0] == 0xAA && data[1] == 0x2E, "Invalid command header.");
        Require(BinaryPrimitives.ReadUInt16LittleEndian(data[44..]) == Sum(data[..44]), "Invalid command checksum.");

        ReadOnlySpan<byte> payload = data[2..44];
        switch (payload[0])
        {
            case 0x05:
                Require(payload[1] == 0x01, "Unknown initialization value.");
                RequireZeros(payload[2..]);
                break;
            case 0x04:
                Require(payload[1] == 0x00 && payload[2] <= 100, "Invalid brightness.");
                RequireZeros(payload[3..]);
                _brightness = payload[2];
                break;
            default:
                throw new ProtocolViolationException($"Unknown command 0x{payload[0]:X2}.");
        }
    }

    private static ushort Sum(ReadOnlySpan<byte> data)
    {
        int sum = 0;
        foreach (byte value in data)
            sum = (sum + value) & 0xFFFF;

        return (ushort)sum;
    }

    private static void RequireZeros(ReadOnlySpan<byte> data) =>
        Require(!data.ContainsAnyExcept((byte)0), "Padding must be zero.");

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new ProtocolViolationException(message);
    }

    /// <summary>A frame being received.</summary>
    private sealed class Transfer
    {
        private readonly byte[] _buffer;
        private readonly int _length;
        private readonly ushort _checksum;
        private int _receivedBlocks;

        private Transfer(int length, ushort checksum)
        {
            _length = length;
            _checksum = checksum;
            _buffer = new byte[(length / 505 + 1) * 505];
        }

        public static Transfer Begin(ReadOnlySpan<byte> data)
        {
            int length = BinaryPrimitives.ReadInt32LittleEndian(data[6..]);
            int announcedBlocks = BinaryPrimitives.ReadUInt16LittleEndian(data[12..]);
            Require(data[5] == 0x01, "Unknown transfer type.");
            Require(length is > 0 and <= JpegFrame.MaxLength, "Frame size is outside the confirmed range.");
            Require(announcedBlocks == Math.Ceiling(length / 505.0), "Block count does not match the frame size.");
            RequireZeros(data[14..]);
            return new Transfer(length, BinaryPrimitives.ReadUInt16LittleEndian(data[10..]));
        }

        public void Append(ReadOnlySpan<byte> data)
        {
            int offset = _receivedBlocks * 505;
            Require(offset < _buffer.Length, "Too many blocks.");
            _receivedBlocks++;
            Require(BinaryPrimitives.ReadUInt16LittleEndian(data[5..]) == _receivedBlocks, "Block out of order.");
            data[7..].CopyTo(_buffer.AsSpan(offset));
        }

        public byte[] Complete()
        {
            Require(_receivedBlocks * 505 == _buffer.Length, "The frame finished with missing blocks.");
            RequireZeros(_buffer.AsSpan(_length));
            Require(Sum(_buffer.AsSpan(0, _length)) == _checksum, "Invalid frame checksum.");
            return _buffer[.._length];
        }
    }
}
