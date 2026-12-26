using Windows.Win32.Foundation;
using Windows.Win32.Media.Audio;

namespace Ch690.Audio;

/// <summary>Tells when Windows starts to play through another output.</summary>
internal sealed class OutputChangeCallback(Action changed) : IMMNotificationClient
{
    public void OnDefaultDeviceChanged(EDataFlow flow, ERole role, PCWSTR id)
    {
        if (flow == EDataFlow.eRender && role == ERole.eMultimedia)
            changed();
    }

    public void OnDeviceStateChanged(PCWSTR id, DEVICE_STATE state)
    {
    }

    public void OnDeviceAdded(PCWSTR id)
    {
    }

    public void OnDeviceRemoved(PCWSTR id)
    {
    }

    public void OnPropertyValueChanged(PCWSTR id, PROPERTYKEY key)
    {
    }
}
