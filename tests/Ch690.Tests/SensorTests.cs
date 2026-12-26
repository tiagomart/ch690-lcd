using System.IO.Pipes;
using Ch690.App;
using Ch690.Imaging;
using Ch690.SensorReader;
using Ch690.Sensors;
using LibreHardwareMonitor.Hardware;
using Xunit;

namespace Ch690.Tests;

public sealed class SensorTests
{
    private static readonly SensorSnapshot Complete =
        new(new ProcessorReadings(59, 3, 4525, 35.6f), new ProcessorReadings(40, 0, 0, 12), HasDriver: true);

    [Fact]
    public void AmdReadingsAreSelected()
    {
        ProcessorReadings cpu = SensorSelector.SelectCpu([new HardwareValues(HardwareType.Cpu,
        [
            new(SensorType.Load, "CPU Core Max", 60), new(SensorType.Load, "CPU Total", 3),
            new(SensorType.Temperature, "CCD1 (Tdie)", 44), new(SensorType.Temperature, "Core (Tctl/Tdie)", 59),
            new(SensorType.Clock, "Bus Speed", 100), new(SensorType.Clock, "Core #1", 3620),
            new(SensorType.Clock, "Core #2", 4525), new(SensorType.Clock, "Core #2 (Effective)", 9999),
            new(SensorType.Power, "Core #1", 1), new(SensorType.Power, "Package", 35.6f),
        ])]);
        Assert.Equal(new ProcessorReadings(59, 3, 4525, 35.6f), cpu);
    }

    [Fact]
    public void IntelReadingsAreSelected()
    {
        ProcessorReadings cpu = SensorSelector.SelectCpu([new HardwareValues(HardwareType.Cpu,
        [
            new(SensorType.Load, "CPU Total", 12), new(SensorType.Temperature, "Core Max", 71),
            new(SensorType.Temperature, "CPU Package", 70), new(SensorType.Clock, "P-Core #1", 5200),
            new(SensorType.Clock, "E-Core #9", 3900), new(SensorType.Power, "CPU Package", 80),
        ])]);
        Assert.Equal(new ProcessorReadings(70, 12, 5200, 80), cpu);
    }

    [Fact]
    public void ZerosFromMissingPermissionAreNotShownAsValues()
    {
        ProcessorReadings cpu = SensorSelector.SelectCpu([new HardwareValues(HardwareType.Cpu,
        [
            new(SensorType.Load, "CPU Total", 0), new(SensorType.Temperature, "Core (Tctl/Tdie)", 0),
            new(SensorType.Clock, "Core #1", 0), new(SensorType.Power, "Package", 0),
        ])]);
        Assert.Equal(new ProcessorReadings(null, 0, null, null), cpu);
    }

    [Fact]
    public void TheDedicatedGraphicsCardIsPreferred()
    {
        var integrated = new HardwareValues(HardwareType.GpuAmd,
            [new(SensorType.SmallData, "GPU Memory Total", 512), new(SensorType.Temperature, "GPU Core", 45)]);
        var dedicated = new HardwareValues(HardwareType.GpuNvidia,
            [new(SensorType.SmallData, "GPU Memory Total", 12288), new(SensorType.Temperature, "GPU Core", 62)]);

        Assert.Equal(62, SensorSelector.SelectGpu([integrated, dedicated]).Temperature);
        Assert.Equal(ProcessorReadings.Unavailable, SensorSelector.SelectGpu([]));
    }

    [Fact]
    public void SnapshotsSurviveThePipeFormat()
    {
        var partial = Complete with { Cpu = new ProcessorReadings(null, 7.5f, null, null) };
        Assert.Equal(partial, SensorSnapshot.Deserialize(partial.Serialize()));
        Assert.Throws<System.Text.Json.JsonException>(() => SensorSnapshot.Deserialize("{}"));
    }

    /// <summary>Like closing the program and opening it again; the sensors are closed in between.</summary>
    [Fact]
    public async Task TheServiceServesOneProgramAfterAnother()
    {
        string name = $"Ch690Lcd.Tests.{Guid.NewGuid():N}";
        int opened = 0, closed = 0;
        var server = new SensorServer(name, () => { opened++; return new FakeSource(() => Complete, () => closed++); });
        using var stopping = new CancellationTokenSource();
        Task running = server.RunAsync(stopping.Token);
        for (int i = 1; i <= 2; i++)
        {
            var client = new SensorClient(TimeProvider.System, name);
            client.Start();
            await WaitUntil(() => client.Latest is not null);
            Assert.Equal((Complete, SensorStatus.Reading), (client.Latest, client.Status));
            client.Stop();
            await WaitUntil(() => closed == i);
        }

        Assert.Equal(2, opened);
        await stopping.CancelAsync();
        await running.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task TheProgramConnectsWhenTheServiceStartsLater()
    {
        string name = $"Ch690Lcd.Tests.{Guid.NewGuid():N}";
        var client = new SensorClient(TimeProvider.System, name);
        client.Start();
        await WaitUntil(() => client.Status == SensorStatus.Unavailable);

        using var stopping = new CancellationTokenSource();
        Task running = new SensorServer(name, () => new FakeSource(() => Complete)).RunAsync(stopping.Token);
        await WaitUntil(() => client.Status == SensorStatus.Reading);
        await stopping.CancelAsync();
        await running;
        await WaitUntil(() => client.Status == SensorStatus.Unavailable && client.Latest is null);
        client.Stop();
    }

    [Fact]
    public async Task NobodyCanWriteToTheService()
    {
        string name = $"Ch690Lcd.Tests.{Guid.NewGuid():N}";
        using var stopping = new CancellationTokenSource();
        Task running = new SensorServer(name, () => new FakeSource(() => Complete)).RunAsync(stopping.Token);
        using var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => pipe.ConnectAsync(2000, TestContext.Current.CancellationToken));
        await stopping.CancelAsync();
        await running;
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        while (!condition())
            await Task.Delay(10, timeout.Token);
    }

    [Fact]
    public void SensorsAreReopenedWhenValuesDisappear()
    {
        var time = new ManualTimeProvider();
        SensorSnapshot current = Complete;
        int opened = 0;
        using var sensors = new RecoveringSensors(() => { opened++; return new FakeSource(() => current); }, time);

        time.Advance(RecoveringSensors.MinTimeBetweenReopenings);
        sensors.Read();
        current = Complete with { Gpu = ProcessorReadings.Unavailable };
        for (int i = 0; i < RecoveringSensors.MissesBeforeReopening; i++)
            sensors.Read();
        Assert.Equal(2, opened);

        for (int i = 0; i < 20; i++)
            sensors.Read();
        Assert.Equal(2, opened);
    }

    [Fact]
    public void ValuesThatNeverExistedDoNotCauseReopening()
    {
        var time = new ManualTimeProvider();
        int opened = 0;
        SensorSnapshot limited = Complete with { Cpu = new ProcessorReadings(null, 5, null, null) };
        using var sensors = new RecoveringSensors(() => { opened++; return new FakeSource(() => limited); }, time);
        time.Advance(RecoveringSensors.MinTimeBetweenReopenings);
        for (int i = 0; i < 20; i++)
            sensors.Read();
        Assert.Equal(1, opened);
    }

    [Fact]
    public void MissingValuesAreShownAsDashes()
    {
        var now = new DateTime(2026, 12, 24, 9, 5, 0);
        Assert.Equal("09:05", Create(ElementKind.Time, null));
        Assert.Equal("quinta-feira, 24 de dezembro", Create(ElementKind.Date, null));
        Assert.Equal("--°", CreateValue(Metric.CpuTemperature, null));
        Assert.Equal("-- GHz", CreateValue(Metric.CpuClock, null));
        Assert.Equal("40°", CreateValue(Metric.GpuTemperature, Complete));
        Assert.Equal("0%", CreateValue(Metric.GpuLoad, Complete));
        Assert.Equal("4,53 GHz", CreateValue(Metric.CpuClock, Complete));
        Assert.Equal("12 W", CreateValue(Metric.GpuPower, Complete));

        string Create(ElementKind kind, SensorSnapshot? sensors) => CreateText(new LayoutElement { Kind = kind }, sensors);

        string CreateValue(Metric metric, SensorSnapshot? sensors) =>
            CreateText(new LayoutElement { Kind = ElementKind.Value, Metric = metric }, sensors);

        string CreateText(LayoutElement element, SensorSnapshot? sensors) =>
            ElementContent.Create(element, now, sensors is null ? [] : [sensors]).Text;
    }

    private sealed class FakeSource(Func<SensorSnapshot> read, Action? closed = null) : ISensorSource
    {
        public SensorSnapshot Read() => read();

        public void Dispose() => closed?.Invoke();
    }
}
