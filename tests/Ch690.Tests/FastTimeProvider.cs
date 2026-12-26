namespace Ch690.Tests;

/// <summary>
/// The real clock, which can be moved forward. Long delays end almost at once and move it by the time they skipped, so
/// tests go through the real waiting times of the program. Periodic timers keep their pace.
/// </summary>
internal sealed class FastTimeProvider : TimeProvider
{
    private static readonly TimeSpan LongDelay = TimeSpan.FromMilliseconds(500);
    private long _shift;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => System.GetElapsedTime(0).Ticks + Interlocked.Read(ref _shift);

    public void Advance(TimeSpan time) => Interlocked.Add(ref _shift, time.Ticks);

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        if (period != Timeout.InfiniteTimeSpan || dueTime < LongDelay)
            return base.CreateTimer(callback, state, dueTime, period);

        return base.CreateTimer(
            _ =>
            {
                Advance(dueTime);
                callback(state);
            },
            null, TimeSpan.FromMilliseconds(5), period);
    }
}
