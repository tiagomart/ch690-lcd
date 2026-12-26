using Ch690.Sensors;

namespace Ch690.SensorReader;

/// <summary>
/// Reopens the sensors when values that used to work disappear, as may happen when another monitoring program
/// starts or the graphics driver restarts.
/// </summary>
public sealed class RecoveringSensors(Func<ISensorSource> open, TimeProvider timeProvider) : ISensorSource
{
    public const int MissesBeforeReopening = 5;
    public static readonly TimeSpan MinTimeBetweenReopenings = TimeSpan.FromSeconds(30);

    private readonly bool[] _seen = new bool[8];
    private ISensorSource _source = open();
    private long _openedAt = timeProvider.GetTimestamp();
    private int _misses;

    public SensorSnapshot Read()
    {
        SensorSnapshot snapshot = _source.Read();
        _misses = HasLostValues(snapshot) ? _misses + 1 : 0;
        if (_misses < MissesBeforeReopening || timeProvider.GetElapsedTime(_openedAt) < MinTimeBetweenReopenings)
            return snapshot;

        _source.Dispose();
        _source = open();
        _openedAt = timeProvider.GetTimestamp();
        _misses = 0;
        return snapshot;
    }

    public void Dispose() => _source.Dispose();

    private bool HasLostValues(SensorSnapshot snapshot)
    {
        ReadOnlySpan<float?> values =
        [
            snapshot.Cpu.Temperature, snapshot.Cpu.Load, snapshot.Cpu.Clock, snapshot.Cpu.Power,
            snapshot.Gpu.Temperature, snapshot.Gpu.Load, snapshot.Gpu.Clock, snapshot.Gpu.Power,
        ];

        bool lost = false;
        for (int i = 0; i < values.Length; i++)
        {
            lost |= _seen[i] && values[i] is null;
            _seen[i] |= values[i] is not null;
        }

        return lost;
    }
}
