using System.IO;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text.Json;
using Ch690.Sensors;

namespace Ch690.App;

public enum SensorStatus
{
    Off,
    Starting,
    Reading,
    Unavailable,
}

/// <summary>
/// Receives the readings of the sensor service, which has the administrator rights that this program must not have. It
/// keeps trying to connect, so the service may start later or be restarted.
/// </summary>
public sealed class SensorClient(TimeProvider timeProvider, string pipeName = SensorPipe.Name)
{
    /// <summary>One minute.</summary>
    public const int HistoryLength = 60;

    private static readonly TimeSpan ConnectionTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan MaxAge = TimeSpan.FromSeconds(5);

    private readonly CancellationTokenSource _closing = new();
    private int _isStarted;
    private volatile Received? _received;

    /// <summary>Raised on a background thread.</summary>
    public event Action? StatusChanged;

    public SensorStatus Status { get; private set; }

    /// <summary>
    /// The readings of the last minute, one per second and the newest last. Empty when they stopped arriving, so an old
    /// value is never shown as current.
    /// </summary>
    public IReadOnlyList<SensorSnapshot> History =>
        _received is { } received && timeProvider.GetElapsedTime(received.Timestamp) < MaxAge ? received.History : [];

    public SensorSnapshot? Latest => History is [.., var latest] ? latest : null;

    /// <summary>Does nothing after the first time.</summary>
    public void Start()
    {
        if (Interlocked.Exchange(ref _isStarted, 1) == 0)
            _ = Task.Run(RunAsync);
    }

    public void Stop() => _closing.Cancel();

    private async Task RunAsync()
    {
        SetStatus(SensorStatus.Starting);
        while (!_closing.IsCancellationRequested)
        {
            try
            {
                await ReceiveAsync().ConfigureAwait(false);
            }
            catch (Exception exception) when (
                exception is IOException or TimeoutException or UnauthorizedAccessException or JsonException)
            {
            }
            catch (OperationCanceledException)
            {
                return;
            }

            SetStatus(SensorStatus.Unavailable);
            await Task.Delay(RetryInterval, timeProvider, _closing.Token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    /// <summary>Returns when the service ends the connection.</summary>
    private async Task ReceiveAsync()
    {
        // Anonymous, so whoever answers cannot act in the name of the user.
        await using var pipe = new NamedPipeClientStream(
            ".", pipeName, PipeDirection.In, PipeOptions.Asynchronous, TokenImpersonationLevel.Anonymous);
        await pipe.ConnectAsync(ConnectionTimeout, _closing.Token).ConfigureAwait(false);

        using var reader = new StreamReader(pipe);
        while (await reader.ReadLineAsync(_closing.Token).ConfigureAwait(false) is { } line)
        {
            SensorSnapshot[] history = [.. History.TakeLast(HistoryLength - 1), SensorSnapshot.Deserialize(line)];
            _received = new Received(history, timeProvider.GetTimestamp());
            if (Status != SensorStatus.Reading)
                SetStatus(SensorStatus.Reading);
        }
    }

    private void SetStatus(SensorStatus status)
    {
        Status = status;
        StatusChanged?.Invoke();
    }

    private sealed record Received(SensorSnapshot[] History, long Timestamp);
}
