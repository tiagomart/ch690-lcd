using System.Diagnostics;

namespace Ch690.SensorReader;

/// <summary>Ends the process if a driver call never returns, so Windows starts the service again.</summary>
internal sealed class Watchdog : IDisposable
{
    /// <summary>Generous because the first detection of the hardware can be slow.</summary>
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    private readonly Timer _timer = new(_ => Process.GetCurrentProcess().Kill(), null, Limit, Timeout.InfiniteTimeSpan);

    public void Reset() => _timer.Change(Limit, Timeout.InfiniteTimeSpan);

    public void Dispose() => _timer.Dispose();
}
