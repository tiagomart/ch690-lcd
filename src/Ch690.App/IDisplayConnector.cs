using Ch690.Programs;
using Ch690.Protocol;
using Ch690.Usb;

namespace Ch690.App;

public interface IDisplayConnector
{
    bool IsConnected();

    /// <summary>Even hidden in the tray, the software of the manufacturer uses the display.</summary>
    bool IsOfficialSoftwareOpen();

    /// <summary>Opens the display; the session disposes the transport when it ends.</summary>
    IDisplayTransport Open();
}

internal sealed class UsbDisplayConnector : IDisplayConnector
{
    private const string OfficialSoftware = "DeepCool";

    public bool IsConnected() => WinUsbDisplay.IsConnected();

    public bool IsOfficialSoftwareOpen() => OpenPrograms.IsOpen(OfficialSoftware);

    public IDisplayTransport Open() => WinUsbDisplay.Open();
}
