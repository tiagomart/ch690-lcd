using Ch690.Protocol;
using Ch690.Simulator;
using Xunit;

namespace Ch690.Tests;

/// <summary>Rebuilds every packet of the official software's captures and requires identical bytes.</summary>
public sealed class CaptureTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData("01_uso_normal.pcap", 348, 0)]
    [InlineData("02_sequencia.pcap", 5084, 8)]
    public void PacketsAreIdenticalToTheOfficialSoftware(string fileName, int expectedFrames, int expectedCommands)
    {
        string path = FindCapture(fileName);
        Assert.SkipUnless(File.Exists(path), $"Capture not found: {path}");

        var display = new VirtualDisplay(TimeProvider.System);
        byte[]? completedFrame = null;
        display.FrameReceived += jpeg => completedFrame = jpeg.ToArray();

        var framePackets = new List<CapturedTransfer>();
        int frames = 0, commands = 0;
        long packets = 0;
        foreach (CapturedTransfer transfer in CaptureReader.ReadSentTransfers(path))
        {
            display.Receive(transfer.Endpoint, transfer.Data);
            if (transfer.Endpoint == (byte)DisplayEndpoint.Command)
            {
                AssertSame(transfer, RebuildCommand(transfer, display));
                commands++;
                packets++;
                continue;
            }

            framePackets.Add(transfer);
            if (completedFrame is null)
                continue;

            IReadOnlyList<DisplayPacket> rebuilt = EncodedFrame.Create(JpegFrame.Parse(completedFrame)).Packets;
            Assert.Equal(framePackets.Count, rebuilt.Count);
            for (int i = 0; i < rebuilt.Count; i++)
                AssertSame(framePackets[i], rebuilt[i]);

            packets += rebuilt.Count;
            frames++;
            framePackets.Clear();
            completedFrame = null;
        }

        output.WriteLine($"{frames} frames, {commands} commands, {packets} identical packets");
        Assert.Equal(expectedFrames, frames);
        Assert.Equal(expectedCommands, commands);
    }

    private static DisplayPacket RebuildCommand(CapturedTransfer transfer, VirtualDisplay display) =>
        transfer.Data[2] == 0x05
            ? DisplayCommands.Initialize
            : DisplayCommands.SetBrightness(new Brightness(display.Brightness));

    private static void AssertSame(CapturedTransfer expected, DisplayPacket actual)
    {
        Assert.Equal(expected.Endpoint, (byte)actual.Endpoint);
        Assert.True(expected.Data.AsSpan().SequenceEqual(actual.Data.Span), $"Different packet at {expected.Timestamp:O}");
    }

    private static string FindCapture(string fileName)
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Directory.Build.props")))
            directory = directory.Parent;

        return Path.Combine(directory?.FullName ?? "", "capturas", fileName);
    }
}
