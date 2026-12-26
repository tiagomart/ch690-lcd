using System.Text.Json;

namespace Ch690.Sensors;

/// <summary>Temperature in °C, load in %, clock in MHz and power in W. Null means there is no trustworthy value.</summary>
public sealed record ProcessorReadings(float? Temperature, float? Load, float? Clock, float? Power)
{
    public static ProcessorReadings Unavailable { get; } = new(null, null, null, null);
}

/// <summary>What the sensor service sends to the program, as one line of JSON per second.</summary>
public sealed record SensorSnapshot(ProcessorReadings Cpu, ProcessorReadings Gpu, bool HasDriver)
{
    public string Serialize() => JsonSerializer.Serialize(this);

    /// <exception cref="JsonException">The line is not a snapshot.</exception>
    public static SensorSnapshot Deserialize(string line) =>
        JsonSerializer.Deserialize<SensorSnapshot>(line) is { Cpu: not null, Gpu: not null } snapshot
            ? snapshot
            : throw new JsonException("The sensor snapshot is incomplete.");
}
