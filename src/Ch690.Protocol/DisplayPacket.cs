namespace Ch690.Protocol;

public enum DisplayEndpoint : byte
{
    Image = 0x02,
    Command = 0x04,
}

/// <summary>
/// One USB transfer. Only this assembly can create packets, so a transport can never be handed arbitrary bytes.
/// </summary>
public sealed class DisplayPacket
{
    internal DisplayPacket(DisplayEndpoint endpoint, ReadOnlyMemory<byte> data)
    {
        Endpoint = endpoint;
        Data = data;
    }

    public DisplayEndpoint Endpoint { get; }

    public ReadOnlyMemory<byte> Data { get; }
}
