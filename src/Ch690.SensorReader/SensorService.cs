using System.ServiceProcess;
using Ch690.Sensors;

namespace Ch690.SensorReader;

/// <summary>Runs the server while Windows is on. The installer registers it with the same name.</summary>
internal sealed class SensorService : ServiceBase
{
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(10);

    private readonly CancellationTokenSource _stopping = new();
    private Task _running = Task.CompletedTask;

    public SensorService() => ServiceName = "Ch690LcdSensors";

    protected override void OnStart(string[] args)
    {
        var server = new SensorServer(
            SensorPipe.Name, () => new RecoveringSensors(() => new HardwareSensors(), TimeProvider.System));
        _running = Task.Run(() => server.RunAsync(_stopping.Token));
    }

    protected override void OnStop()
    {
        _stopping.Cancel();
        _running.Wait(StopTimeout);
    }
}
