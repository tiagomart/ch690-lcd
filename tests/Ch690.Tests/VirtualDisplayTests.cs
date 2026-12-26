using Ch690.Protocol;
using Ch690.Simulator;
using Xunit;

namespace Ch690.Tests;

public sealed class VirtualDisplayTests
{
    private const byte ImageEndpoint = 0x02;
    private const byte CommandEndpoint = 0x04;

    private readonly ManualTimeProvider _time = new();
    private readonly VirtualDisplay _display;
    private readonly byte[][] _frame = [.. EncodedFrame.Create(TestImages.CreateFrame()).Packets.Select(p => p.Data.ToArray())];

    public VirtualDisplayTests() => _display = new VirtualDisplay(_time);

    [Fact]
    public void FallsBackToLogoAndTurnsOffWithoutFrames()
    {
        Assert.Equal(DisplayState.Off, _display.State);
        SendFrame();
        Assert.Equal(DisplayState.ShowingFrame, _display.State);
        _time.Advance(VirtualDisplay.FrameTimeout);
        Assert.Equal(DisplayState.PlayingLogo, _display.State);
        _time.Advance(VirtualDisplay.LogoDuration);
        Assert.Equal(DisplayState.Off, _display.State);
        SendFrame();
        Assert.Equal(DisplayState.ShowingFrame, _display.State);
    }

    [Fact]
    public void UnknownCommandsAreRejectedEvenWithAValidChecksum()
    {
        for (int command = 0; command <= byte.MaxValue; command++)
        {
            byte[] packet = BuildCommand((byte)command, 0x02);
            Assert.Throws<ProtocolViolationException>(() => _display.Receive(CommandEndpoint, packet));
        }
    }

    [Fact]
    public void CorruptedImageDataIsRejected()
    {
        _frame[1][100] ^= 0xFF;
        Assert.Throws<ProtocolViolationException>(SendFrame);
        Assert.Equal(0, _display.FrameCount);
    }

    [Fact]
    public void MissingBlocksAreRejected()
    {
        _display.Receive(ImageEndpoint, _frame[0]);
        Assert.Throws<ProtocolViolationException>(() => _display.Receive(ImageEndpoint, _frame[2]));
    }

    [Fact]
    public void CommandsCannotInterruptAFrame()
    {
        _display.Receive(ImageEndpoint, _frame[0]);
        byte[] command = DisplayCommands.Initialize.Data.ToArray();
        Assert.Throws<ProtocolViolationException>(() => _display.Receive(CommandEndpoint, command));
    }

    [Fact]
    public void UnknownEndpointsAreRejected() =>
        Assert.Throws<ProtocolViolationException>(() => _display.Receive(0x01, _frame[0]));

    private void SendFrame()
    {
        foreach (byte[] packet in _frame)
            _display.Receive(ImageEndpoint, packet);
    }

    private static byte[] BuildCommand(byte command, byte value)
    {
        var packet = new byte[46];
        packet[0] = 0xAA;
        packet[1] = 0x2E;
        packet[2] = command;
        packet[3] = value;
        int sum = packet.Sum(b => b);
        packet[44] = (byte)sum;
        packet[45] = (byte)(sum >> 8);
        return packet;
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        private long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _ticks;

        public void Advance(TimeSpan time) => _ticks += time.Ticks;
    }
}
