using Ch690.Imaging;

namespace Ch690.App;

internal static class ElementNames
{
    public static IReadOnlyList<(ElementKind Kind, string Name)> Kinds { get; } =
    [
        (ElementKind.Time, "Relógio"),
        (ElementKind.Date, "Data"),
        (ElementKind.Text, "Texto"),
        (ElementKind.Image, "Imagem"),
        (ElementKind.Box, "Retângulo"),
        (ElementKind.Value, "Valor"),
        (ElementKind.Bar, "Barra"),
        (ElementKind.Ring, "Anel"),
        (ElementKind.Graph, "Gráfico"),
        (ElementKind.MusicTitle, "Nome da música"),
        (ElementKind.MusicArtist, "Artista da música"),
        (ElementKind.MusicCover, "Capa da música"),
        (ElementKind.Sound, "Som"),
    ];

    public static IReadOnlyList<(SoundStyle Style, string Name)> SoundStyles { get; } =
    [
        (SoundStyle.Bars, "Barras"),
        (SoundStyle.Wave, "Ondas"),
        (SoundStyle.Circle, "Círculo"),
        (SoundStyle.Mountains, "Montanhas"),
    ];

    public static IReadOnlyList<(Metric Metric, string Name)> Metrics { get; } =
    [
        (Metric.CpuTemperature, "Temperatura da CPU"),
        (Metric.CpuLoad, "Uso da CPU"),
        (Metric.CpuClock, "Frequência da CPU"),
        (Metric.CpuPower, "Consumo da CPU"),
        (Metric.GpuTemperature, "Temperatura da GPU"),
        (Metric.GpuLoad, "Uso da GPU"),
        (Metric.GpuClock, "Frequência da GPU"),
        (Metric.GpuPower, "Consumo da GPU"),
    ];

    public static string Describe(LayoutElement element)
    {
        string kind = Kinds.First(item => item.Kind == element.Kind).Name;
        if (element.HasMetric)
            return $"{kind}: {Metrics.First(item => item.Metric == element.Metric).Name}";
        if (element.Kind == ElementKind.Sound)
            return $"{kind}: {SoundStyles.First(item => item.Style == element.SoundStyle).Name}";
        return element.Kind is ElementKind.Text or ElementKind.Image ? $"{kind}: {element.Text}" : kind;
    }
}
