using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Ch690.Imaging;
using Ch690.Sensors;
using SkiaSharp;

namespace Ch690.App;

/// <summary>Shows the ready-made layouts, drawn like on the display and with example readings.</summary>
public partial class ThemeWindow : Window
{
    private const double PictureHeight = 170;
    private static readonly SensorSnapshot[] Example = [.. Enumerable.Range(0, SensorClient.HistoryLength).Select(CreateExample)];

    private static readonly Music ExampleMusic = new("Nome da música", "Artista", Cover: null);

    private static readonly SoundFrame ExampleSound = new([.. Enumerable.Range(0, SoundFrame.RowCount).Select(CreateExampleSound)], phase: 1);

    private readonly ThemeLibrary _themes;
    private CancellationTokenSource _drawing = new();

    public ThemeWindow(ThemeLibrary themes, LayoutOrientation orientation)
    {
        _themes = themes;
        InitializeComponent();
        OrientationBox.SelectedIndex = (int)orientation;
        Closed += (_, _) => _drawing.Cancel();
    }

    /// <summary>Set when the dialog is accepted.</summary>
    public Imaging.Layout? Chosen { get; private set; }

    private static SensorSnapshot CreateExample(int second)
    {
        float wave = MathF.Sin(second / 5f) + MathF.Sin(second / 2.3f) / 2;
        return new SensorSnapshot(
            new ProcessorReadings(56 + 4 * wave, 38 + 16 * wave, 4450, 72),
            new ProcessorReadings(64 + 3 * wave, 72 + 14 * wave, 2520, 190), HasDriver: true);
    }

    private static float[] CreateExampleSound(int row) =>
        [.. Enumerable.Range(0, SoundFrame.BandCount).Select(band =>
            (0.95f - 0.5f * band / SoundFrame.BandCount) * (0.6f + 0.4f * MathF.Sin(1.3f * band + 0.7f * row)))];

    private async void OnOrientationChanged(object sender, SelectionChangedEventArgs e)
    {
        _drawing.Cancel();
        _drawing = new CancellationTokenSource();
        CancellationToken token = _drawing.Token;

        var orientation = (LayoutOrientation)OrientationBox.SelectedIndex;
        (Imaging.Layout Theme, Image Picture)[] items =
            [.. _themes.All.Where(theme => theme.Orientation == orientation).Select(theme => (theme, AddItem(theme)))];
        while (Items.Children.Count > items.Length)
            Items.Children.RemoveAt(0);

        foreach ((Imaging.Layout theme, Image picture) in items)
        {
            BitmapSource drawn = await Task.Run(() => Draw(theme));
            if (token.IsCancellationRequested)
                return;
            picture.Source = drawn;
        }
    }

    private Image AddItem(Imaging.Layout theme)
    {
        SKSizeI size = Imaging.Layout.GetSize(theme.Orientation);
        var picture = new Image { Height = PictureHeight, Width = PictureHeight * size.Width / size.Height };
        if (theme.Orientation == LayoutOrientation.Vertical)
        {
            picture.Height *= 1.6;
            picture.Width *= 1.6;
        }

        var content = new StackPanel();
        content.Children.Add(picture);
        content.Children.Add(new TextBlock { Text = theme.Name, Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Center });
        var button = new Button { Content = content, Padding = new Thickness(8), Margin = new Thickness(0, 0, 10, 10) };
        AutomationProperties.SetName(button, theme.Name);
        button.Click += (_, _) =>
        {
            Chosen = theme;
            DialogResult = true;
        };
        Items.Children.Add(button);
        return picture;
    }

    private static IPicture? LoadBackground(Imaging.Layout theme)
    {
        try
        {
            return theme.Background.Path is { } path ? PictureFile.Load(path, Imaging.Layout.GetSize(theme.Orientation)) : null;
        }
        catch (Exception)
        {
            // Windows may be unable to play videos; the theme is still worth showing without its background.
            return null;
        }
    }

    private static BitmapSource Draw(Imaging.Layout theme)
    {
        using IPicture? background = LoadBackground(theme);
        using var renderer = new LayoutRenderer();
        ElementContent[] contents = ElementContent.Create(theme, DateTime.Now, Example, ExampleMusic, ExampleSound);
        return FrameImage.Create(new ShownFrame(
            renderer.Render(theme, contents, background?.Bitmap, isFlipped: false), theme.Orientation, IsFlipped: false, SKSizeI.Empty));
    }
}
