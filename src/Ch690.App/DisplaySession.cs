using System.IO;
using Ch690.Protocol;

namespace Ch690.App;

public enum DisplayStatus
{
    Stopped,

    /// <summary>Nothing is sent while the software of the manufacturer is open.</summary>
    OfficialSoftwareOpen,
    WaitingForDisplay,

    /// <summary>Everything is ready, but the display may still be playing its logo.</summary>
    WaitingForLogo,
    Showing,
    Failed,
}

/// <summary>
/// Keeps the current frame on the display. Any failure stops the sending. It only starts again when asked to or when the
/// display was unplugged and plugged back in, so a display with problems is never sent the same thing over and over.
/// </summary>
public sealed class DisplaySession(IDisplayConnector connector, TimeProvider timeProvider)
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// When frames stop, the display keeps the last one for about 5 seconds and then plays its logo for up to 4. It also
    /// plays it when it is turned on. What it does with packets received meanwhile is unknown, so none is ever sent.
    /// </summary>
    private static readonly TimeSpan LogoTime = TimeSpan.FromSeconds(15);

    /// <summary>A display that fails sooner than this may be restarting because of what it receives.</summary>
    private static readonly TimeSpan MinTimeToResume = TimeSpan.FromMinutes(1);

    private readonly Lock _gate = new();
    private EncodedFrame? _frame;
    private Brightness _brightness = new(Brightness.MaxPercent);
    private FrameStreamer? _streamer;
    private CancellationTokenSource _cancellation = new();
    private Task _loop = Task.CompletedTask;

    /// <summary>Raised on a background thread.</summary>
    public event Action? StatusChanged;

    public DisplayStatus Status { get; private set; }

    public Exception? Error { get; private set; }

    public void Show(EncodedFrame frame)
    {
        lock (_gate)
        {
            _frame = frame;
            if (_streamer is not null)
                _streamer.CurrentFrame = frame;
        }
    }

    /// <summary>Applied now if the display is on, and again every time it is opened.</summary>
    public void SetBrightness(Brightness brightness)
    {
        lock (_gate)
        {
            _brightness = brightness;
            _streamer?.RequestBrightness(brightness);
        }
    }

    public void Start()
    {
        lock (_gate)
        {
            bool isRunning = !_loop.IsCompleted && !_cancellation.IsCancellationRequested;
            if (isRunning && Status != DisplayStatus.Failed)
                return;

            _cancellation.Cancel();
            Task previous = _loop;
            _cancellation = new CancellationTokenSource();
            CancellationToken token = _cancellation.Token;
            _loop = Task.Run(async () =>
            {
                await previous.ConfigureAwait(false);
                await RunAsync(token).ConfigureAwait(false);
            });
        }
    }

    /// <summary>Completes after the frame being sent, if any, is finished.</summary>
    public Task StopAsync()
    {
        lock (_gate)
        {
            _cancellation.Cancel();
            return _loop;
        }
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        bool canResume;
        do
        {
            long? shownSince = null;
            try
            {
                await WaitUntilSafeAsync(cancellationToken).ConfigureAwait(false);
                IDisplayTransport transport = connector.Open();
                using var disposable = transport as IDisposable;
                var client = new DisplayClient(transport);
                client.Initialize();
                FrameStreamer streamer = CreateStreamer(client);
                SetStatus(DisplayStatus.Showing);
                shownSince = timeProvider.GetTimestamp();
                await StreamUntilOfficialSoftwareOpensAsync(streamer, cancellationToken).ConfigureAwait(false);
                canResume = true;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                SetStatus(DisplayStatus.Stopped);
                return;
            }
            catch (Exception exception)
            {
                SetStatus(DisplayStatus.Failed, exception);
                canResume = shownSince is { } start && timeProvider.GetElapsedTime(start) >= MinTimeToResume
                    && await WaitUntilUnpluggedAsync(cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                lock (_gate)
                    _streamer = null;
            }
        }
        while (canResume);
    }

    /// <summary>Returns after enough time in a row with the display connected and no other software using it.</summary>
    private async Task WaitUntilSafeAsync(CancellationToken cancellationToken)
    {
        long? readySince = null;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            DisplayStatus status = connector.IsOfficialSoftwareOpen() ? DisplayStatus.OfficialSoftwareOpen
                : connector.IsConnected() ? DisplayStatus.WaitingForLogo
                : DisplayStatus.WaitingForDisplay;
            if (status != Status)
                SetStatus(status);

            if (status != DisplayStatus.WaitingForLogo)
                readySince = null;
            else if (readySince is null)
                readySince = timeProvider.GetTimestamp();
            else if (timeProvider.GetElapsedTime(readySince.Value) >= LogoTime)
                return;

            await Task.Delay(CheckInterval, timeProvider, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Always stops between frames, so no transfer is cut in the middle.</summary>
    private async Task StreamUntilOfficialSoftwareOpensAsync(FrameStreamer streamer, CancellationToken cancellationToken)
    {
        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task streaming = streamer.RunAsync(stopping.Token);
        using var timer = new PeriodicTimer(CheckInterval, timeProvider);
        try
        {
            while (!streaming.IsCompleted && !connector.IsOfficialSoftwareOpen())
            {
                Task next = await Task.WhenAny(streaming, timer.WaitForNextTickAsync(cancellationToken).AsTask()).ConfigureAwait(false);
                await next.ConfigureAwait(false);
            }
        }
        finally
        {
            stopping.Cancel();
            try
            {
                await streaming.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Only asks Windows whether the display is there; nothing is sent.</summary>
    /// <returns>False if it was not possible to find out, which keeps the session stopped.</returns>
    private async Task<bool> WaitUntilUnpluggedAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (connector.IsConnected())
                await Task.Delay(CheckInterval, timeProvider, cancellationToken).ConfigureAwait(false);
            return !cancellationToken.IsCancellationRequested;
        }
        catch (Exception exception) when (exception is OperationCanceledException or IOException)
        {
            return false;
        }
    }

    private FrameStreamer CreateStreamer(DisplayClient client)
    {
        lock (_gate)
        {
            _streamer = new FrameStreamer(client, timeProvider) { CurrentFrame = _frame };
            _streamer.RequestBrightness(_brightness);
            return _streamer;
        }
    }

    private void SetStatus(DisplayStatus status, Exception? error = null)
    {
        Error = error;
        Status = status;
        StatusChanged?.Invoke();
    }
}
