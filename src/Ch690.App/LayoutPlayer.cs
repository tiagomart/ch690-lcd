using System.IO;
using Ch690.Audio;
using Ch690.Imaging;
using Ch690.Protocol;
using SkiaSharp;

namespace Ch690.App;

/// <summary>The picture on the display and how it was turned, which the editor needs to show it upright.</summary>
/// <param name="PictureSize">Size of the picture in the background, or empty when there is none.</param>
public sealed record ShownFrame(JpegFrame Jpeg, LayoutOrientation Orientation, bool IsFlipped, SKSizeI PictureSize);

/// <summary>
/// Draws the current layout whenever something in it changes and hands it to the display. All the drawing happens in one
/// loop, so changes made faster than the display's rate are simply merged.
/// </summary>
public sealed class LayoutPlayer(
    DisplaySession session, SensorClient sensors, MusicMonitor music, SoundMonitor sound, TimeProvider timeProvider)
{
    /// <summary>The clock and the sensors change at most once per second.</summary>
    private static readonly TimeSpan IdleInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan ActiveInterval = FrameStreamer.Interval;

    private static readonly TimeSpan VolumeTime = TimeSpan.FromSeconds(2);

    /// <summary>As large as a cover can be in a layout.</summary>
    private static readonly SKSizeI CoverArea = new((int)LayoutElement.MaxSize, (int)LayoutElement.MaxSize);

    private readonly CancellationTokenSource _closing = new();
    private readonly PeriodicTimer _timer = new(ActiveInterval, timeProvider);
    private volatile Scene? _scene;
    private volatile VolumeChange? _volume;
    private volatile bool _isPreviewOpen;
    private Task _loop = Task.CompletedTask;

    /// <summary>The files used by the current layout. Used only by the loop.</summary>
    private readonly Dictionary<PictureSource, LoadedPicture> _pictures = [];

    /// <summary>The cover of the song and the data it was made from. Used only by the loop.</summary>
    private (byte[]? Data, StillPicture? Picture) _cover;

    /// <summary>Raised on a background thread.</summary>
    public event Action? FrameChanged;

    /// <summary>Raised on a background thread.</summary>
    public event Action? PictureErrorChanged;

    public ShownFrame? Frame { get; private set; }

    /// <summary>Why some picture of the current layout is not being shown.</summary>
    public Exception? PictureError { get; private set; }

    /// <summary>While the editor is open, changes are drawn right away, even without a display.</summary>
    public bool IsPreviewOpen
    {
        get => _isPreviewOpen;
        set
        {
            _isPreviewOpen = value;
            if (value)
                _timer.Period = ActiveInterval;
        }
    }

    public void Show(Layout layout, bool isFlipped)
    {
        _scene = new Scene(layout, isFlipped);
        _timer.Period = ActiveInterval;
        if (layout.Elements.Any(element => element.HasMetric))
            sensors.Start();
        if (layout.Elements.Any(element => element.IsMusic))
            music.Start();
    }

    /// <summary>Shows the volume over the layout for a moment.</summary>
    public void ShowVolume(VolumeLevel level)
    {
        _volume = new VolumeChange(level, timeProvider.GetTimestamp());
        _timer.Period = ActiveInterval;
    }

    /// <summary>Starts drawing and, as soon as there is a picture, the display.</summary>
    public void Start() => _loop = Task.Run(RunAsync);

    public Task StopAsync()
    {
        _closing.Cancel();
        return _loop;
    }

    private async Task RunAsync()
    {
        using var renderer = new LayoutRenderer();
        Scene? shownScene = null;
        ElementContent[] shownContents = [];
        ImageFrame? shownBackground = null;
        VolumeLevel? shownVolume = null;
        try
        {
            while (await _timer.WaitForNextTickAsync(_closing.Token).ConfigureAwait(false))
            {
                bool isWatched = _isPreviewOpen || session.Status == DisplayStatus.Showing || Frame is null;
                if (_scene is not { } scene || !isWatched)
                    continue;

                UpdatePictures(scene.Layout);
                LoadedPicture? background = GetPicture(PictureSource.ForBackground(scene.Layout));
                Music? playing = music.Current;
                UpdateCover(playing?.Cover);
                bool hasSound = scene.Layout.Elements.Any(element => element.Kind == ElementKind.Sound);
                if (!hasSound)
                    sound.Stop();
                ElementContent[] contents = ElementContent.Create(
                    scene.Layout, timeProvider.GetLocalNow().DateTime, sensors.History, playing, hasSound ? sound.Read() : null);
                for (int i = 0; i < contents.Length; i++)
                    contents[i] = contents[i] with { Image = GetImage(scene.Layout.Elements[i]) };

                VolumeChange? change = _volume;
                VolumeLevel? volume = change is not null && timeProvider.GetElapsedTime(change.Timestamp) < VolumeTime
                    ? change.Level
                    : null;

                if (volume != shownVolume || background?.Frame != shownBackground || scene != shownScene || !contents.AsSpan().SequenceEqual(shownContents))
                {
                    JpegFrame jpeg = renderer.Render(scene.Layout, contents, background?.Frame?.Bitmap, scene.IsFlipped, volume);
                    shownVolume = volume;
                    shownScene = scene;
                    shownContents = contents;
                    shownBackground = background?.Frame;
                    session.Show(EncodedFrame.Create(jpeg));
                    if (Frame is null)
                        session.Start();
                    Frame = new ShownFrame(
                        jpeg, scene.Layout.Orientation, scene.IsFlipped, background?.Frame?.Bitmap.Info.Size ?? SKSizeI.Empty);
                    FrameChanged?.Invoke();
                }

                // A scene or a volume that arrived meanwhile already asked for the shorter interval.
                TimeSpan interval = _isPreviewOpen || hasSound || volume is not null || _pictures.Values.Any(picture => picture.IsAnimated)
                    ? ActiveInterval
                    : IdleInterval;
                if (_timer.Period != interval && _scene == scene && _volume == change)
                    _timer.Period = interval;
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            foreach (LoadedPicture picture in _pictures.Values)
                picture.Dispose();
            _cover.Picture?.Dispose();
            sound.Stop();
        }
    }

    /// <summary>Loads what the layout needs, frees what it no longer does and moves the animations on.</summary>
    private void UpdatePictures(Layout layout)
    {
        HashSet<PictureSource> needed =
            [.. layout.Elements.Select(PictureSource.ForElement).Append(PictureSource.ForBackground(layout)).OfType<PictureSource>()];
        foreach (PictureSource source in _pictures.Keys.Where(source => !needed.Contains(source)).ToArray())
        {
            _pictures.Remove(source, out LoadedPicture? picture);
            picture!.Dispose();
        }

        foreach (PictureSource source in needed)
        {
            if (!_pictures.ContainsKey(source))
                _pictures.Add(source, new LoadedPicture(source, timeProvider));
            _pictures[source].Update();
        }

        Exception? error = _pictures.Values.Select(picture => picture.Error).FirstOrDefault(error => error is not null);
        if (error != PictureError)
        {
            PictureError = error;
            PictureErrorChanged?.Invoke();
        }
    }

    private void UpdateCover(byte[]? data)
    {
        if (data == _cover.Data)
            return;

        _cover.Picture?.Dispose();
        StillPicture? picture = null;
        try
        {
            picture = data is null ? null : StillPicture.Decode(data, CoverArea);
        }
        catch (InvalidDataException)
        {
            // Shown like a song without a cover.
        }

        _cover = (data, picture);
    }

    private ImageFrame? GetImage(LayoutElement element) => element.Kind == ElementKind.MusicCover
        ? _cover.Picture is { } cover ? new ImageFrame(cover.Bitmap, Version: 0) : null
        : GetPicture(PictureSource.ForElement(element))?.Frame;

    private LoadedPicture? GetPicture(PictureSource? source) => source is null ? null : _pictures[source];

    private sealed record VolumeChange(VolumeLevel Level, long Timestamp);

    private sealed record Scene(Layout Layout, bool IsFlipped);
}
