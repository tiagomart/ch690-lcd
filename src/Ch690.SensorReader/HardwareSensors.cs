using Ch690.Sensors;
using LibreHardwareMonitor.Hardware;
using Microsoft.Win32;

namespace Ch690.SensorReader;

public interface ISensorSource : IDisposable
{
    SensorSnapshot Read();
}

/// <summary>Reads the processor and the graphics card only; no other device is opened.</summary>
internal sealed class HardwareSensors : ISensorSource
{
    private const string DriverKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO";

    private readonly Computer _computer = new() { IsCpuEnabled = true, IsGpuEnabled = true };
    private readonly bool _hasDriver = IsDriverInstalled();

    public HardwareSensors() => _computer.Open();

    public SensorSnapshot Read()
    {
        var hardware = new List<HardwareValues>();
        foreach (IHardware item in _computer.Hardware)
        {
            item.Update();
            hardware.Add(new HardwareValues(
                item.HardwareType, [.. item.Sensors.Select(s => new SensorValue(s.SensorType, s.Name, s.Value))]));
        }

        return new SensorSnapshot(
            SensorSelector.SelectCpu(hardware), SensorSelector.SelectGpu(hardware), _hasDriver);
    }

    public void Dispose() => _computer.Close();

    private static bool IsDriverInstalled()
    {
        using RegistryKey machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using RegistryKey? key = machine.OpenSubKey(DriverKey);
        return key is not null;
    }
}
