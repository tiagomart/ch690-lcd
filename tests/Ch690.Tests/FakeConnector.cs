using Ch690.App;
using Ch690.Protocol;
using Ch690.Simulator;

namespace Ch690.Tests;

/// <summary>Opens a virtual display and records what it is sent.</summary>
internal sealed class FakeConnector : IDisplayConnector, IDisplayTransport, IDisposable
{
    private readonly List<string> _sent = [];

    public VirtualDisplay Display { get; private set; } = new(TimeProvider.System);
    public IReadOnlyList<string> Sent => _sent;
    public bool Connected { get; set; } = true;
    public bool OfficialSoftwareOpen { get; set; }
    public int FailAfter { get; set; } = int.MaxValue;
    public int OpenCount { get; private set; }
    public int Attempts { get; private set; }
    public bool IsDisposed { get; private set; }

    public bool IsConnected() => Connected;

    public bool IsOfficialSoftwareOpen() => OfficialSoftwareOpen;

    public IDisplayTransport Open()
    {
        Display = new VirtualDisplay(TimeProvider.System);
        Display.FrameReceived += _ => _sent.Add("frame");
        OpenCount++;
        return this;
    }

    public void Send(DisplayPacket packet)
    {
        if (++Attempts > FailAfter || !Connected)
            throw new IOException("Simulated failure.");
        if (packet.Endpoint == DisplayEndpoint.Command)
            _sent.Add(packet.Data.Span[2].ToString("X2"));
        Display.Send(packet);
    }

    public void Dispose() => IsDisposed = true;
}
