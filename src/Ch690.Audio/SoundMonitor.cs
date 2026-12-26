using System.Runtime.InteropServices;
using Ch690.Imaging;
using Windows.Win32;
using Windows.Win32.Media.Audio;
using Windows.Win32.Media.Audio.Endpoints;
using Windows.Win32.System.Com;

namespace Ch690.Audio;

/// <summary>
/// Listens to what Windows is playing, never to the microphone. Nothing is recorded: only the last moment is kept, to be
/// drawn. It listens only while something plays, because Windows may not sleep while a sound stream is open. Not thread-safe.
/// </summary>
public sealed unsafe class SoundMonitor
{
    private const int Channels = 2;
    private const uint FloatFormat = 3;

    /// <summary>In units of 100 nanoseconds: half a second, much more than the time between readings.</summary>
    private const long BufferDuration = 5_000_000;

    /// <summary>One reading of silence, about the time between two of them.</summary>
    private const int SilenceLength = SoundAnalyzer.SampleRate / 16;

    /// <summary>Longer than the pauses between songs, in readings: about 20 seconds.</summary>
    private const int MaxQuietReadings = 320;

    /// <summary>After a failure, such as no output at all: about 2 seconds.</summary>
    private const int ReadingsBeforeRetry = 32;

    private readonly SoundAnalyzer _analyzer = new();
    private readonly float[] _samples = new float[SoundAnalyzer.WindowLength];
    private readonly OutputChangeCallback _outputCallback;
    private IMMDeviceEnumerator? _devices;
    private IAudioMeterInformation? _meter;
    private IAudioClient? _client;
    private IAudioCaptureClient? _capture;
    private int _quietReadings;
    private int _readingsToSkip;
    private volatile bool _hasOutputChanged;

    public SoundMonitor() => _outputCallback = new OutputChangeCallback(() => _hasOutputChanged = true);

    /// <summary>To be called at every drawing. Starts listening when needed.</summary>
    public SoundFrame Read()
    {
        if (_hasOutputChanged)
            Stop();

        int added = 0;
        if (_readingsToSkip > 0)
        {
            _readingsToSkip--;
        }
        else
        {
            try
            {
                added = ReadSamples();
            }
            catch (Exception exception) when (exception is COMException or InvalidCastException)
            {
                // The output was unplugged or there is none.
                Stop();
                _readingsToSkip = ReadingsBeforeRetry;
            }
        }

        // Windows sends nothing at all while nothing plays.
        if (added == 0)
            Add(new float[SilenceLength]);
        return _analyzer.Analyze(_samples);
    }

    /// <summary>Does nothing if it is not listening.</summary>
    public void Stop()
    {
        StopListening();
        Release(ref _meter);
        if (_devices is null)
            return;

        try
        {
            _devices.UnregisterEndpointNotificationCallback(_outputCallback);
        }
        catch (COMException)
        {
            // The audio service is gone, and the registration with it.
        }

        Release(ref _devices);
        Array.Clear(_samples);
    }

    /// <returns>How many samples were added.</returns>
    private int ReadSamples()
    {
        if (_meter is null)
            Open();
        if (_capture is null)
        {
            _meter!.GetPeakValue(out float peak);
            if (peak == 0)
                return 0;
            StartListening();
        }

        int added = 0;
        bool isQuiet = true;
        while (true)
        {
            _capture!.GetNextPacketSize(out uint size);
            if (size == 0)
                break;

            byte* data;
            _capture.GetBuffer(&data, out uint frames, out uint flags, null, null);
            bool isSilent = (flags & (uint)_AUDCLNT_BUFFERFLAGS.AUDCLNT_BUFFERFLAGS_SILENT) != 0;
            var mixed = new float[frames];
            if (!isSilent)
            {
                var values = new ReadOnlySpan<float>(data, (int)frames * Channels);
                for (int i = 0; i < mixed.Length; i++)
                    mixed[i] = (values[Channels * i] + values[Channels * i + 1]) / Channels;
            }

            _capture.ReleaseBuffer(frames);
            isQuiet &= mixed.All(sample => sample == 0);
            Add(mixed);
            added += mixed.Length;
        }

        _quietReadings = isQuiet ? _quietReadings + 1 : 0;
        if (_quietReadings > MaxQuietReadings)
            StopListening();
        return added;
    }

    private void Open()
    {
        _hasOutputChanged = false;
        _devices = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        _devices.RegisterEndpointNotificationCallback(_outputCallback);
        _meter = Activate<IAudioMeterInformation>();
    }

    private void StartListening()
    {
        _quietReadings = 0;
        _client = Activate<IAudioClient>();
        var format = new WAVEFORMATEX
        {
            wFormatTag = (ushort)FloatFormat,
            nChannels = Channels,
            nSamplesPerSec = SoundAnalyzer.SampleRate,
            wBitsPerSample = 8 * sizeof(float),
            nBlockAlign = Channels * sizeof(float),
            nAvgBytesPerSec = SoundAnalyzer.SampleRate * Channels * sizeof(float),
        };
        _client.Initialize(
            AUDCLNT_SHAREMODE.AUDCLNT_SHAREMODE_SHARED,
            PInvoke.AUDCLNT_STREAMFLAGS_LOOPBACK | PInvoke.AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM
                | PInvoke.AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY,
            BufferDuration, 0, &format, null);
        Guid service = typeof(IAudioCaptureClient).GUID;
        _client.GetService(&service, out void* capture);
        _capture = (IAudioCaptureClient)Marshal.GetObjectForIUnknown((nint)capture);
        Marshal.Release((nint)capture);
        _client.Start();
    }

    private void StopListening()
    {
        Release(ref _capture);
        Release(ref _client);
    }

    private T Activate<T>()
    {
        _devices!.GetDefaultAudioEndpoint(EDataFlow.eRender, ERole.eMultimedia, out IMMDevice device);
        device.Activate(typeof(T).GUID, CLSCTX.CLSCTX_INPROC_SERVER, null, out object service);
        return (T)service;
    }

    private void Add(ReadOnlySpan<float> samples)
    {
        if (samples.Length > _samples.Length)
            samples = samples[^_samples.Length..];
        _samples.AsSpan(samples.Length).CopyTo(_samples);
        samples.CopyTo(_samples.AsSpan(_samples.Length - samples.Length));
    }

    /// <summary>Right away, because waiting for the garbage collector would keep the stream open.</summary>
    private static void Release<T>(ref T? service) where T : class
    {
        if (service is not null)
            Marshal.ReleaseComObject(service);
        service = null;
    }
}
