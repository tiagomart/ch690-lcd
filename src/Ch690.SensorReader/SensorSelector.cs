using Ch690.Sensors;
using LibreHardwareMonitor.Hardware;

namespace Ch690.SensorReader;

public sealed record SensorValue(SensorType Type, string Name, float? Value);

public sealed record HardwareValues(HardwareType Type, IReadOnlyList<SensorValue> Sensors);

/// <summary>Picks the sensors to show. Their names change between AMD, Intel and NVIDIA.</summary>
public static class SensorSelector
{
    public static ProcessorReadings SelectCpu(IEnumerable<HardwareValues> hardware)
    {
        if (hardware.FirstOrDefault(item => item.Type == HardwareType.Cpu) is not { } cpu)
            return ProcessorReadings.Unavailable;

        return new ProcessorReadings(
            RequirePositive(Find(cpu, SensorType.Temperature, "Core (Tctl/Tdie)", "Core (Tctl)", "Core (Tdie)", "CPU Package", "Core Max", "Core Average")),
            Find(cpu, SensorType.Load, "CPU Total"),
            RequirePositive(FastestCore(cpu)),
            RequirePositive(Find(cpu, SensorType.Power, "Package", "CPU Package")));
    }

    /// <summary>With more than one graphics processor, the one with the most dedicated memory is used.</summary>
    public static ProcessorReadings SelectGpu(IEnumerable<HardwareValues> hardware)
    {
        HardwareValues? gpu = hardware
            .Where(item => item.Type is HardwareType.GpuAmd or HardwareType.GpuNvidia or HardwareType.GpuIntel)
            .MaxBy(item => Find(item, SensorType.SmallData, "GPU Memory Total") ?? 0);
        if (gpu is null)
            return ProcessorReadings.Unavailable;

        return new ProcessorReadings(
            RequirePositive(Find(gpu, SensorType.Temperature, "GPU Core", "GPU Hot Spot")),
            Find(gpu, SensorType.Load, "GPU Core", "D3D 3D"),
            Find(gpu, SensorType.Clock, "GPU Core"),
            RequirePositive(Find(gpu, SensorType.Power, "GPU Package", "GPU Power", "GPU Core")));
    }

    private static float? Find(HardwareValues hardware, SensorType type, params ReadOnlySpan<string> namesByPreference)
    {
        foreach (string name in namesByPreference)
        {
            SensorValue? sensor = hardware.Sensors.FirstOrDefault(s => s.Type == type && s.Name == name && s.Value is not null);
            if (sensor?.Value is { } value && float.IsFinite(value))
                return value;
        }

        return null;
    }

    private static float? FastestCore(HardwareValues cpu) => cpu.Sensors
        .Where(s => s.Type == SensorType.Clock && s.Name.Contains("Core #") && !s.Name.Contains("Effective"))
        .Max(s => s.Value);

    /// <summary>Without permission to read them, these sensors report zero instead of nothing.</summary>
    private static float? RequirePositive(float? value) => value > 0 ? value : null;
}
