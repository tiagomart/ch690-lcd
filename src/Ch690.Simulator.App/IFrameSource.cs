using Ch690.Protocol;

namespace Ch690.Simulator.App;

/// <summary>Produces a new frame each time the image changes.</summary>
public interface IFrameSource
{
    string Name { get; }

    IAsyncEnumerable<JpegFrame> GetFramesAsync(CancellationToken cancellationToken);
}
