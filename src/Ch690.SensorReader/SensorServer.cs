using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;

namespace Ch690.SensorReader;

/// <summary>
/// Runs with all the rights of the computer, so it accepts nothing: whoever connects can only read, one at a time. The
/// sensors are open only while someone is connected.
/// </summary>
public sealed class SensorServer(string pipeName, Func<ISensorSource> open)
{
    private static readonly TimeSpan ReadInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(5);

    /// <summary>A program that stopped reading must not hold the sensors.</summary>
    private static readonly TimeSpan WriteTimeout = TimeSpan.FromSeconds(5);

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await using NamedPipeServerStream pipe = CreatePipe();
                await pipe.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
                await SendReadingsAsync(pipe, cancellationToken).ConfigureAwait(false);
            }
            catch (IOException)
            {
                // The program was closed.
            }
            catch (OperationCanceledException)
            {
                // Either the service is stopping or the program stopped reading.
            }
            catch (UnauthorizedAccessException)
            {
                // Another program is using the name.
                await Task.Delay(RetryInterval, cancellationToken)
                    .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }
    }

    private async Task SendReadingsAsync(NamedPipeServerStream pipe, CancellationToken cancellationToken)
    {
        using var watchdog = new Watchdog();
        using ISensorSource sensors = open();
        await using var writer = new StreamWriter(pipe, leaveOpen: true);
        while (true)
        {
            string line = sensors.Read().Serialize();
            watchdog.Reset();

            using var writing = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            writing.CancelAfter(WriteTimeout);
            await writer.WriteLineAsync(line.AsMemory(), writing.Token).ConfigureAwait(false);
            await writer.FlushAsync(writing.Token).ConfigureAwait(false);
            await Task.Delay(ReadInterval, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>People using this computer may read; the network may not.</summary>
    private NamedPipeServerStream CreatePipe()
    {
        var security = new PipeSecurity();
        using WindowsIdentity owner = WindowsIdentity.GetCurrent();
        security.AddAccessRule(new PipeAccessRule(owner.User!, PipeAccessRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(
            new SecurityIdentifier(WellKnownSidType.InteractiveSid, null),
            PipeAccessRights.Read | PipeAccessRights.Synchronize, AccessControlType.Allow));
        return NamedPipeServerStreamAcl.Create(
            pipeName, PipeDirection.Out, maxNumberOfServerInstances: 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.FirstPipeInstance, inBufferSize: 0, outBufferSize: 0, security);
    }
}
