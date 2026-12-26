namespace Ch690.Protocol;

/// <summary>
/// Keeps the display awake by resending the current frame at a fixed interval. Producers only replace
/// <see cref="CurrentFrame"/> when the image really changes. Brightness goes right after a complete frame, like in the
/// official software, and only the latest requested value is sent.
/// </summary>
public sealed class FrameStreamer(DisplayClient client, TimeProvider timeProvider)
{
    /// <summary>Median interval between frames of the official software.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(62);

    private volatile EncodedFrame? _currentFrame;
    private object? _requestedBrightness;

    public EncodedFrame? CurrentFrame
    {
        get => _currentFrame;
        set => _currentFrame = value;
    }

    public void RequestBrightness(Brightness brightness) => Interlocked.Exchange(ref _requestedBrightness, brightness);

    /// <summary>Runs until cancelled. Any transport failure ends the loop and is rethrown.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(Interval, timeProvider);
        while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
        {
            if (_currentFrame is not { } frame)
                continue;

            client.Show(frame);
            if (Interlocked.Exchange(ref _requestedBrightness, null) is Brightness brightness)
                client.SetBrightness(brightness);
        }
    }
}
