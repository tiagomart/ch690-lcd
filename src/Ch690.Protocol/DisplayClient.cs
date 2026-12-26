namespace Ch690.Protocol;

/// <summary>
/// Sends frames and commands in the order the official software uses. Packets of different operations are never
/// interleaved, and after the first transport failure nothing else is sent.
/// </summary>
public sealed class DisplayClient(IDisplayTransport transport)
{
    private readonly Lock _gate = new();
    private bool _initialized;
    private bool _faulted;

    public void Initialize()
    {
        lock (_gate)
        {
            if (_initialized)
                throw new InvalidOperationException("The display was already initialized.");

            Send(DisplayCommands.Initialize);
            _initialized = true;
        }
    }

    public void SetBrightness(Brightness brightness)
    {
        lock (_gate)
        {
            ThrowIfNotInitialized();
            Send(DisplayCommands.SetBrightness(brightness));
        }
    }

    public void Show(EncodedFrame frame)
    {
        lock (_gate)
        {
            ThrowIfNotInitialized();
            foreach (DisplayPacket packet in frame.Packets)
                Send(packet);
        }
    }

    private void ThrowIfNotInitialized()
    {
        if (!_initialized)
            throw new InvalidOperationException("The display must be initialized first.");
    }

    private void Send(DisplayPacket packet)
    {
        if (_faulted)
            throw new InvalidOperationException("The connection failed earlier; nothing else will be sent.");

        try
        {
            transport.Send(packet);
        }
        catch
        {
            _faulted = true;
            throw;
        }
    }
}
