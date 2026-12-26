using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Channels;
using Ch690.Imaging;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace Ch690.Audio;

/// <summary>
/// Reads what Windows shows in its own media controls. It only listens: it neither controls the programs that play nor
/// uses the internet.
/// </summary>
public sealed class MusicMonitor
{
    private const uint MaxCoverBytes = 8 * 1024 * 1024;

    /// <summary>Several changes that arrive together are read only once.</summary>
    private readonly Channel<bool> _changes =
        Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });
    private GlobalSystemMediaTransportControlsSession? _session;
    private volatile Music? _current;
    private int _isStarted;

    /// <summary>Null when nothing is open. A paused song is still the current one.</summary>
    public Music? Current => _current;

    /// <summary>Does nothing after the first time.</summary>
    public void Start()
    {
        if (Interlocked.Exchange(ref _isStarted, 1) == 0)
            _ = Task.Run(RunAsync);
    }

    private async Task RunAsync()
    {
        GlobalSystemMediaTransportControlsSessionManager manager;
        try
        {
            manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        }
        catch (Exception)
        {
            // Editions of Windows without media features: there is never a song.
            return;
        }

        manager.CurrentSessionChanged += (_, _) => Notify();
        Notify();
        await foreach (bool _ in _changes.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            try
            {
                Follow(manager.GetCurrentSession());
                _current = await ReadAsync(_session, _current).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // The program may close at any moment; Windows then announces the next one.
                _current = null;
            }
        }
    }

    private void Notify() => _changes.Writer.TryWrite(true);

    private void Follow(GlobalSystemMediaTransportControlsSession? session)
    {
        if (Equals(session, _session))
            return;

        if (_session is not null)
        {
            _session.MediaPropertiesChanged -= OnMediaPropertiesChanged;
            _session.PlaybackInfoChanged -= OnPlaybackInfoChanged;
        }

        _session = session;
        if (session is not null)
        {
            session.MediaPropertiesChanged += OnMediaPropertiesChanged;
            session.PlaybackInfoChanged += OnPlaybackInfoChanged;
        }
    }

    private void OnMediaPropertiesChanged(object sender, MediaPropertiesChangedEventArgs e) => Notify();

    private void OnPlaybackInfoChanged(object sender, PlaybackInfoChangedEventArgs e) => Notify();

    private static async Task<Music?> ReadAsync(GlobalSystemMediaTransportControlsSession? session, Music? previous)
    {
        if (session?.GetPlaybackInfo().PlaybackStatus is null
            or GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed
            or GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped)
            return null;

        GlobalSystemMediaTransportControlsSessionMediaProperties properties = await session.TryGetMediaPropertiesAsync();
        if (string.IsNullOrWhiteSpace(properties.Title))
            return null;

        byte[]? cover = await ReadCoverAsync(properties.Thumbnail).ConfigureAwait(false);

        // The same array for the same picture, so whoever shows it knows that nothing changed.
        if (cover is not null && previous?.Cover is { } known && cover.AsSpan().SequenceEqual(known))
            cover = known;
        return new Music(properties.Title, properties.Artist, cover);
    }

    private static async Task<byte[]?> ReadCoverAsync(IRandomAccessStreamReference? reference)
    {
        if (reference is null)
            return null;

        try
        {
            using IRandomAccessStreamWithContentType stream = await reference.OpenReadAsync();
            if (stream.Size is 0 or > MaxCoverBytes)
                return null;

            var buffer = new Windows.Storage.Streams.Buffer((uint)stream.Size);
            return (await stream.ReadAsync(buffer, buffer.Capacity, InputStreamOptions.None)).ToArray();
        }
        catch (Exception)
        {
            // The song is still worth showing without its cover.
            return null;
        }
    }
}
