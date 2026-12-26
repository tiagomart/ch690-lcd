using Ch690.Protocol;
using Ch690.Simulator;

namespace Ch690.HardwareCheck;

/// <summary>Takes one frame of a capture and proves that our packets are identical to the official ones.</summary>
internal static class OfficialFrame
{
    public static EncodedFrame Load(string capturePath, int frameNumber)
    {
        JpegFrame? jpeg = null;
        var display = new VirtualDisplay(TimeProvider.System);
        display.FrameReceived += data => jpeg = JpegFrame.Parse(data.Span);

        var official = new List<CapturedTransfer>();
        foreach (CapturedTransfer transfer in CaptureReader.ReadSentTransfers(capturePath))
        {
            display.Receive(transfer.Endpoint, transfer.Data);
            if (transfer.Endpoint != (byte)DisplayEndpoint.Image)
                continue;

            official.Add(transfer);
            if (jpeg is null)
                continue;
            if (display.FrameCount == frameNumber)
                return RequireIdentical(EncodedFrame.Create(jpeg), official);

            official.Clear();
            jpeg = null;
        }

        throw new InvalidDataException($"The capture has no frame {frameNumber}.");
    }

    private static EncodedFrame RequireIdentical(EncodedFrame frame, List<CapturedTransfer> official)
    {
        bool identical = frame.Packets.Count == official.Count
            && frame.Packets.Zip(official).All(pair => pair.First.Data.Span.SequenceEqual(pair.Second.Data));
        return identical ? frame : throw new InvalidDataException("The rebuilt frame differs from the capture.");
    }
}
