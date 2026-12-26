using Ch690.Imaging;
using Ch690.Protocol;
using Ch690.Simulator;
using SkiaSharp;
using Xunit;

namespace Ch690.Tests;

public sealed class ProtocolTests
{
    [Fact]
    public void CommandsMatchTheDocumentedBytes()
    {
        AssertCommand(DisplayCommands.Initialize, [0x05, 0x01], checksum: 0xAA + 0x2E + 0x05 + 0x01);
        AssertCommand(DisplayCommands.SetBrightness(new Brightness(48)), [0x04, 0x00, 0x30], 0xAA + 0x2E + 0x04 + 0x30);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void BrightnessOutsideTheRangeIsRejected(int percent) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Brightness(percent));

    [Fact]
    public void RenderedFrameReachesTheDisplayUnchanged()
    {
        JpegFrame frame = TestImages.CreateFrame();
        var display = new VirtualDisplay(TimeProvider.System);
        ReadOnlyMemory<byte> received = default;
        display.FrameReceived += jpeg => received = jpeg;

        var client = new DisplayClient(display);
        client.Initialize();
        client.Show(EncodedFrame.Create(frame));

        Assert.Equal(frame.Data.ToArray(), received.ToArray());
    }

    [Theory]
    [InlineData(1024, 599)]
    [InlineData(600, 1024)]
    public void WrongDimensionsAreRejected(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        Assert.Throws<InvalidDataException>(() => new JpegFrameEncoder().Encode(bitmap));
    }

    [Fact]
    public void ChromaSubsamplingOtherThanTheOfficialOneIsRejected()
    {
        using var bitmap = new SKBitmap(JpegFrame.Width, JpegFrame.Height);
        using SKPixmap pixels = bitmap.PeekPixels();
        using SKData jpeg = pixels.Encode(new SKJpegEncoderOptions(
            80, SKJpegEncoderDownsample.Downsample444, SKJpegEncoderAlphaOption.Ignore))!;
        byte[] data = jpeg.ToArray();

        Assert.Throws<InvalidDataException>(() => JpegFrame.Parse(data));
    }

    [Fact]
    public void OversizedOrIncompleteImagesAreRejected()
    {
        byte[] valid = TestImages.CreateFrame().Data.ToArray();

        Assert.Throws<InvalidDataException>(() => JpegFrame.Parse(new byte[JpegFrame.MaxLength + 1]));
        Assert.Throws<InvalidDataException>(() => JpegFrame.Parse(valid.AsSpan(0, valid.Length - 1)));
        Assert.Throws<InvalidDataException>(() => JpegFrame.Parse([]));
    }

    [Fact]
    public void NothingIsSentAfterAFailure()
    {
        var transport = new FailingTransport();
        var client = new DisplayClient(transport);

        Assert.Throws<IOException>(client.Initialize);
        Assert.Throws<InvalidOperationException>(client.Initialize);
        Assert.Equal(1, transport.Attempts);
    }

    [Fact]
    public void FramesRequireInitialization()
    {
        var client = new DisplayClient(new VirtualDisplay(TimeProvider.System));
        Assert.Throws<InvalidOperationException>(() => client.Show(EncodedFrame.Create(TestImages.CreateFrame())));
    }

    private static void AssertCommand(DisplayPacket packet, byte[] payload, ushort checksum)
    {
        byte[] expected = [0xAA, 0x2E, .. payload, .. new byte[42 - payload.Length], (byte)checksum, (byte)(checksum >> 8)];
        Assert.Equal(DisplayEndpoint.Command, packet.Endpoint);
        Assert.Equal(expected, packet.Data.ToArray());
    }

    private sealed class FailingTransport : IDisplayTransport
    {
        public int Attempts { get; private set; }

        public void Send(DisplayPacket packet)
        {
            Attempts++;
            throw new IOException("Simulated failure.");
        }
    }
}
