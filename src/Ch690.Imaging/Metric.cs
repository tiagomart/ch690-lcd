using System.Globalization;
using Ch690.Sensors;

namespace Ch690.Imaging;

public enum Metric
{
    CpuTemperature,
    CpuLoad,
    CpuClock,
    CpuPower,
    GpuTemperature,
    GpuLoad,
    GpuClock,
    GpuPower,
}

/// <param name="Unit">Written right after the number.</param>
/// <param name="Decimals">How many are shown. Colors follow the rounded value, so they never contradict the text.</param>
/// <param name="Maximum">Where a full bar starts out for new elements.</param>
public sealed record MetricInfo(string Unit, int Decimals, float Maximum)
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("pt-BR");

    public static MetricInfo Get(Metric metric) => metric switch
    {
        Metric.CpuTemperature or Metric.GpuTemperature => new MetricInfo("°", 0, 100),
        Metric.CpuLoad or Metric.GpuLoad => new MetricInfo("%", 0, 100),
        Metric.CpuClock => new MetricInfo(" GHz", 2, 6),
        Metric.GpuClock => new MetricInfo(" GHz", 2, 3),
        Metric.CpuPower => new MetricInfo(" W", 0, 150),
        _ => new MetricInfo(" W", 0, 400),
    };

    /// <summary>The value in the unit shown, or null when it is not available.</summary>
    public static float? Read(Metric metric, SensorSnapshot? sensors) => metric switch
    {
        Metric.CpuTemperature => sensors?.Cpu.Temperature,
        Metric.CpuLoad => sensors?.Cpu.Load,
        Metric.CpuClock => sensors?.Cpu.Clock / 1000,
        Metric.CpuPower => sensors?.Cpu.Power,
        Metric.GpuTemperature => sensors?.Gpu.Temperature,
        Metric.GpuLoad => sensors?.Gpu.Load,
        Metric.GpuClock => sensors?.Gpu.Clock / 1000,
        _ => sensors?.Gpu.Power,
    };

    public string Format(float? value) => (value?.ToString($"F{Decimals}", Culture) ?? "--") + Unit;

    /// <summary>Rounds like <see cref="Format"/> does.</summary>
    public float Round(float value) => MathF.Round(value, Decimals, MidpointRounding.AwayFromZero);
}
