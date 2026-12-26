using Ch690.Protocol;

namespace Ch690.Simulator.App;

/// <summary>Connects a frame source to the display the same way the final software will.</summary>
public sealed class SimulationSession(VirtualDisplay display)
{
    private readonly DisplayClient _client = new(display);

    public void SetBrightness(Brightness brightness) => _client.SetBrightness(brightness);

    /// <summary>Runs until cancelled or until any part fails; a source that ends keeps its last frame on screen.</summary>
    public async Task RunAsync(IFrameSource source, CancellationToken cancellationToken)
    {
        _client.Initialize();

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var streamer = new FrameStreamer(_client, TimeProvider.System);
        Task streaming = Task.Run(() => streamer.RunAsync(linked.Token), CancellationToken.None);
        Task producing = Task.Run(() => ProduceAsync(source, streamer, linked.Token), CancellationToken.None);

        Task first = await Task.WhenAny(streaming, producing);
        if (!first.IsCompletedSuccessfully)
            await linked.CancelAsync();

        await first;
        await Task.WhenAll(streaming, producing);
    }

    private static async Task ProduceAsync(IFrameSource source, FrameStreamer streamer, CancellationToken cancellationToken)
    {
        await foreach (JpegFrame frame in source.GetFramesAsync(cancellationToken))
            streamer.CurrentFrame = EncodedFrame.Create(frame);
    }
}
