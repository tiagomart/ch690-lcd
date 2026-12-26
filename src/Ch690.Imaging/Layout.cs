using Ch690.Protocol;
using SkiaSharp;

namespace Ch690.Imaging;

public enum LayoutOrientation
{
    Horizontal,
    Vertical,
}

public enum BackgroundFit
{
    /// <summary>Fills the display and crops what does not fit.</summary>
    Cover,

    /// <summary>Shows everything and fills the rest with the background color.</summary>
    Contain,
}

public enum ElementKind
{
    Time,
    Date,
    Text,
    Image,
    Box,

    /// <summary>The number of a metric with its unit.</summary>
    Value,
    Bar,
    Ring,

    /// <summary>The last minute of a metric.</summary>
    Graph,
    MusicTitle,
    MusicArtist,

    /// <summary>The cover of the song, always a square.</summary>
    MusicCover,

    /// <summary>The sound that is playing, drawn as it changes.</summary>
    Sound,
}

public enum ElementAlignment
{
    Left,
    Center,
    Right,
}

public enum TextWeight
{
    Light = 300,
    Normal = 400,
    SemiBold = 600,
    Bold = 700,
}

/// <summary>What the display shows. Instances never change, so an edit is a new layout and undoing is keeping the old one.</summary>
public sealed record Layout
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public required string Name { get; init; }

    public LayoutOrientation Orientation { get; init; }

    public LayoutBackground Background { get; init; } = new();

    /// <summary>Drawn in this order, so the last one is in front.</summary>
    public IReadOnlyList<LayoutElement> Elements { get; init; } = [];

    /// <summary>Size of the layout as it is read, before being turned to the position of the display.</summary>
    public static SKSizeI GetSize(LayoutOrientation orientation) => orientation == LayoutOrientation.Horizontal
        ? new SKSizeI(JpegFrame.Width, JpegFrame.Height)
        : new SKSizeI(JpegFrame.Height, JpegFrame.Width);

    /// <summary>Brings values of a file edited by hand back to the accepted ranges.</summary>
    public Layout Sanitize() => this with
    {
        Background = Background.Sanitize(),
        Elements = [.. Elements.OfType<LayoutElement>().Select(element => element.Sanitize())],
    };
}

public sealed record LayoutBackground
{
    public const float MaxZoom = 4;

    /// <summary>An image, an animated image or a video.</summary>
    public string? Path { get; init; }

    public BackgroundFit Fit { get; init; }

    public float Zoom { get; init; } = 1;

    /// <summary>From -1, showing the left or top edge of the picture, to 1, showing the opposite one.</summary>
    public float OffsetX { get; init; }

    public float OffsetY { get; init; }

    public string Color { get; init; } = "#0B111A";

    /// <summary>From 0 to 1. Darkens the picture so the texts stay readable.</summary>
    public float Darkness { get; init; } = 0.5f;

    /// <summary>Where a picture of the given size goes.</summary>
    public SKRect Place(SKSizeI picture, SKSizeI canvas)
    {
        float scaleX = (float)canvas.Width / picture.Width;
        float scaleY = (float)canvas.Height / picture.Height;
        float scale = Zoom * (Fit == BackgroundFit.Cover ? Math.Max(scaleX, scaleY) : Math.Min(scaleX, scaleY));
        float width = picture.Width * scale;
        float height = picture.Height * scale;
        return SKRect.Create(
            (canvas.Width - width) / 2 * (1 + OffsetX), (canvas.Height - height) / 2 * (1 + OffsetY), width, height);
    }

    internal LayoutBackground Sanitize() => this with
    {
        Zoom = Math.Clamp(Zoom, 1, MaxZoom),
        OffsetX = Math.Clamp(OffsetX, -1, 1),
        OffsetY = Math.Clamp(OffsetY, -1, 1),
        Darkness = Math.Clamp(Darkness, 0, 1),
    };
}

public sealed record LayoutElement
{
    public const float MinSize = 4;
    public const float MaxSize = 600;
    public const float MaxWidth = 1024;

    public Guid Id { get; init; } = Guid.NewGuid();

    public required ElementKind Kind { get; init; }

    /// <summary>What a text says, or the name of an image for the user.</summary>
    public string Text { get; init; } = "";

    /// <summary>The left, center or right of the element, depending on the alignment, so it stays put as values change.</summary>
    public float X { get; init; }

    public float Y { get; init; }

    /// <summary>The file of an image, which may be animated.</summary>
    public string? Path { get; init; }

    /// <summary>Clockwise degrees around the center. Only for images.</summary>
    public float Rotation { get; init; }

    /// <summary>What a value, bar, ring or graph shows.</summary>
    public Metric Metric { get; init; }

    /// <summary>Where a bar, ring or graph is empty.</summary>
    public float Minimum { get; init; }

    /// <summary>Where a bar, ring or graph is full.</summary>
    public float Maximum { get; init; } = 100;

    /// <summary>Font size, diameter of a ring or circle, side of a cover or height of the other shapes.</summary>
    public float Size { get; init; } = 48;

    /// <summary>Only for images, boxes, bars, graphs, sound that is not a circle and texts about music, which are cut when they do not fit.</summary>
    public float Width { get; init; } = 200;

    /// <summary>Only for boxes and covers. Half of the size of a square makes a circle.</summary>
    public float CornerRadius { get; init; }

    /// <summary>Only for rings.</summary>
    public float Thickness { get; init; } = 20;

    public string Color { get; init; } = "#FFFFFF";

    /// <summary>Only for sound, which blends both colors.</summary>
    public string EndColor { get; init; } = "#FFFFFF";

    public SoundStyle SoundStyle { get; init; }

    /// <summary>Colors that replace <see cref="Color"/> as the metric grows, in ascending order.</summary>
    public IReadOnlyList<ColorStep> ColorSteps { get; init; } = [];

    public bool IsGradual { get; init; }

    public float Opacity { get; init; } = 1;

    public string Font { get; init; } = "Segoe UI";

    public TextWeight Weight { get; init; } = TextWeight.Normal;

    public ElementAlignment Alignment { get; init; }

    public bool HasMetric => Kind is ElementKind.Value or ElementKind.Bar or ElementKind.Ring or ElementKind.Graph;

    public bool HasText => Kind is ElementKind.Time or ElementKind.Date or ElementKind.Text or ElementKind.Value
        or ElementKind.MusicTitle or ElementKind.MusicArtist;

    public bool HasWidth => Kind is ElementKind.Image or ElementKind.Box or ElementKind.Bar or ElementKind.Graph
        or ElementKind.MusicTitle or ElementKind.MusicArtist
        || (Kind == ElementKind.Sound && SoundStyle != SoundStyle.Circle);

    public bool HasCorners => Kind is ElementKind.Box or ElementKind.MusicCover;

    public bool IsMusic => Kind is ElementKind.MusicTitle or ElementKind.MusicArtist or ElementKind.MusicCover;

    /// <summary>From 0 at the minimum to 1 at the maximum.</summary>
    public float GetLevel(float? value) =>
        value is { } number && Maximum > Minimum ? Math.Clamp((number - Minimum) / (Maximum - Minimum), 0, 1) : 0;

    /// <summary>Changes the size and keeps the proportions, as far as the limits of both sides allow.</summary>
    public LayoutElement Scale(float scale)
    {
        // For a very long and thin image both limits cannot be met; the largest size wins.
        scale = Math.Max(scale, Math.Max(MinSize / Size, MinSize / Width));
        scale = Math.Min(scale, Math.Min(MaxSize / Size, MaxWidth / Width));
        return this with { Size = Size * scale, Width = Width * scale };
    }

    internal LayoutElement Sanitize() => this with
    {
        X = Math.Clamp(X, -MaxWidth, 2 * MaxWidth),
        Y = Math.Clamp(Y, -MaxWidth, 2 * MaxWidth),
        Size = Math.Clamp(Size, MinSize, MaxSize),
        Width = Math.Clamp(Width, MinSize, MaxWidth),
        Rotation = Math.Clamp(Rotation, -180, 180),
        CornerRadius = Math.Clamp(CornerRadius, 0, MaxSize),
        Thickness = Math.Clamp(Thickness, 1, MaxSize),
        ColorSteps = [.. ColorSteps.OfType<ColorStep>().OrderBy(step => step.From)],
        Opacity = Math.Clamp(Opacity, 0, 1),
    };
}
