using System.Globalization;
using Ch690.Sensors;
using SkiaSharp;

namespace Ch690.Imaging;

/// <param name="Version">Changes with the content of the bitmap, which is reused by animations.</param>
public readonly record struct ImageFrame(SKBitmap Bitmap, int Version);

/// <summary>What an element shows at a given moment. Equal contents produce the same picture.</summary>
/// <param name="Text">Empty for elements without text. For a cover, the song it belongs to.</param>
/// <param name="Color">The element's own color or the one of its current value.</param>
/// <param name="Level">From 0 to 1, how full a bar or ring is.</param>
/// <param name="History">The readings behind a graph, from the oldest to the newest.</param>
/// <param name="Image">What an image or a cover shows. Whoever loads the files adds it; without it nothing is drawn.</param>
/// <param name="Sound">Only for the elements that draw it.</param>
public readonly record struct ElementContent(
    string Text, string Color, float Level, IReadOnlyList<SensorSnapshot>? History, ImageFrame? Image = null,
    SoundFrame? Sound = null)
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("pt-BR");

    /// <param name="layout">Its elements define the order of the contents.</param>
    /// <param name="now">Local time.</param>
    /// <param name="history">Recent readings, one per second and the current one last. Empty when there are none.</param>
    /// <param name="music">Null when nothing is playing.</param>
    /// <param name="sound">Null when it is not known, which is drawn like silence.</param>
    public static ElementContent[] Create(
        Layout layout, DateTime now, IReadOnlyList<SensorSnapshot> history, Music? music = null, SoundFrame? sound = null) =>
        [.. layout.Elements.Select(element => Create(element, now, history, music, sound))];

    public static ElementContent Create(
        LayoutElement element, DateTime now, IReadOnlyList<SensorSnapshot> history, Music? music = null, SoundFrame? sound = null)
    {
        if (!element.HasMetric)
        {
            string text = element.Kind switch
            {
                ElementKind.Time => now.ToString("HH:mm", Culture),
                ElementKind.Date => now.ToString("dddd, d 'de' MMMM", Culture),
                ElementKind.Text => element.Text,
                ElementKind.MusicTitle or ElementKind.MusicCover => music?.Title ?? "",
                ElementKind.MusicArtist => music?.Artist ?? "",
                _ => "",
            };
            return new ElementContent(
                text, element.Color, 0, null, Sound: element.Kind == ElementKind.Sound ? sound ?? SoundFrame.Silent : null);
        }

        MetricInfo info = MetricInfo.Get(element.Metric);
        float? value = MetricInfo.Read(element.Metric, history.Count > 0 ? history[^1] : null);
        return new ElementContent(
            element.Kind == ElementKind.Value ? info.Format(value) : "",
            value is { } current ? ValueColors.Get(element, info.Round(current)) : element.Color,
            element.Kind is ElementKind.Bar or ElementKind.Ring ? element.GetLevel(value) : 0,
            element.Kind == ElementKind.Graph ? history : null);
    }
}
