using System.Runtime.InteropServices;
using Ch690.Imaging;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Media.Audio;
using Windows.Win32.Media.Audio.Endpoints;
using Windows.Win32.System.Com;

namespace Ch690.Audio;

/// <summary>Announces changes of the volume of Windows, always of the output in use. It never changes the volume.</summary>
public sealed unsafe class VolumeMonitor : IDisposable
{
    private readonly Lock _gate = new();
    private readonly VolumeCallback _volumeCallback;
    private readonly OutputChangeCallback _deviceCallback;
    private IMMDeviceEnumerator? _devices;
    private IAudioEndpointVolume? _output;
    private VolumeLevel? _level;

    public VolumeMonitor()
    {
        _volumeCallback = new VolumeCallback(OnVolumeChanged);

        // Windows does not allow changing registrations inside its own notifications.
        _deviceCallback = new OutputChangeCallback(() => ThreadPool.QueueUserWorkItem(_ => FollowOutput()));
    }

    /// <summary>Raised on a background thread, and not for the volume that was already there at the start.</summary>
    public event Action<VolumeLevel>? Changed;

    public void Start() => ThreadPool.QueueUserWorkItem(_ =>
    {
        try
        {
            lock (_gate)
            {
                _devices = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                _devices.RegisterEndpointNotificationCallback(_deviceCallback);
            }
        }
        catch (COMException)
        {
            // Without the audio service there is no volume to show.
            return;
        }

        FollowOutput();
    });

    public void Dispose()
    {
        lock (_gate)
        {
            try
            {
                _output?.UnregisterControlChangeNotify(_volumeCallback);
                _devices?.UnregisterEndpointNotificationCallback(_deviceCallback);
            }
            catch (COMException)
            {
                // The output is already gone.
            }

            _output = null;
            _devices = null;
        }
    }

    private void FollowOutput()
    {
        lock (_gate)
        {
            if (_devices is null)
                return;

            try
            {
                _output?.UnregisterControlChangeNotify(_volumeCallback);
            }
            catch (COMException)
            {
                // It was unplugged.
            }

            _output = null;
            _level = null;
            try
            {
                _devices.GetDefaultAudioEndpoint(EDataFlow.eRender, ERole.eMultimedia, out IMMDevice device);
                device.Activate(typeof(IAudioEndpointVolume).GUID, CLSCTX.CLSCTX_INPROC_SERVER, null, out object output);
                _output = (IAudioEndpointVolume)output;
                _output.RegisterControlChangeNotify(_volumeCallback);
                _output.GetMasterVolumeLevelScalar(out float level);
                _output.GetMute(out BOOL isMuted);
                _level = new VolumeLevel(level, isMuted);
            }
            catch (COMException)
            {
                // No output is connected; the next one is announced.
                _output = null;
            }
        }
    }

    /// <summary>Does not wait for the lock, because Windows waits for this to finish when a registration is removed.</summary>
    private void OnVolumeChanged(VolumeLevel level)
    {
        if (level == _level)
            return;

        _level = level;
        Changed?.Invoke(level);
    }

    private sealed class VolumeCallback(Action<VolumeLevel> changed) : IAudioEndpointVolumeCallback
    {
        public void OnNotify(AUDIO_VOLUME_NOTIFICATION_DATA* data) => changed(new VolumeLevel(data->fMasterVolume, data->bMuted));
    }
}
