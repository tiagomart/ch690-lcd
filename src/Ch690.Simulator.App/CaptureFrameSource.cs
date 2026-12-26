using System.IO;
using System.Runtime.CompilerServices;
using Ch690.Protocol;

namespace Ch690.Simulator.App;

/// <summary>Replays the frames of a capture with their original timing.</summary>
public sealed class CaptureFrameSource(string path) : IFrameSource
{
    /// <summary>Pauses in the capture, such as the official software being closed, are shortened to this.</summary>
    private static readonly TimeSpan MaxPause = TimeSpan.FromSeconds(1);

    public string Name => $"Captura {Path.GetFileNameWithoutExtension(path)}";

    public async IAsyncEnumerable<JpegFrame> GetFramesAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        byte[]? jpeg = null;
        var decoder = new VirtualDisplay(TimeProvider.System);
        decoder.FrameReceived += data => jpeg = data.ToArray();

        DateTimeOffset? previous = null;
        foreach (CapturedTransfer transfer in CaptureReader.ReadSentTransfers(path))
        {
            decoder.Receive(transfer.Endpoint, transfer.Data);
            if (jpeg is null)
                continue;

            TimeSpan pause = transfer.Timestamp - (previous ?? transfer.Timestamp);
            await Task.Delay(pause < MaxPause ? pause : MaxPause, cancellationToken);
            yield return JpegFrame.Parse(jpeg);
            previous = transfer.Timestamp;
            jpeg = null;
        }
    }
}
