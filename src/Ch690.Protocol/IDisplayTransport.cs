namespace Ch690.Protocol;

public interface IDisplayTransport
{
    /// <summary>Delivers one packet, or throws if it was not fully accepted.</summary>
    void Send(DisplayPacket packet);
}
