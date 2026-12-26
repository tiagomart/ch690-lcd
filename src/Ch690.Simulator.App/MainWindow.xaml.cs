using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Ch690.Protocol;

namespace Ch690.Simulator.App;

public partial class MainWindow : Window
{
    /// <summary>Keeps the image faintly visible at 0%, since the real panel's darkest level was not measured.</summary>
    private const double MaxDimming = 0.9;

    private readonly VirtualDisplay _display = new(TimeProvider.System);
    private readonly DispatcherTimer _refreshTimer;
    private ReadOnlyMemory<byte> _shownFrame;
    private volatile FrameHolder? _latestFrame;
    private SimulationSession? _session;
    private CancellationTokenSource? _cancellation;
    private string? _error;

    public MainWindow()
    {
        InitializeComponent();
        Sources.ItemsSource = CreateSources();
        Sources.SelectedIndex = 0;

        _display.FrameReceived += jpeg => _latestFrame = new FrameHolder(jpeg);
        _refreshTimer = new DispatcherTimer(
            TimeSpan.FromMilliseconds(33), DispatcherPriority.Render, (_, _) => Refresh(), Dispatcher);
        Closed += (_, _) =>
        {
            _refreshTimer.Stop();
            _cancellation?.Cancel();
        };
    }

    private static List<IFrameSource> CreateSources()
    {
        List<IFrameSource> sources = [new ClockFrameSource()];
        if (FindCaptureDirectory() is { } directory)
            sources.AddRange(Directory.EnumerateFiles(directory, "*.pcap").Order().Select(p => new CaptureFrameSource(p)));

        return sources;
    }

    private static string? FindCaptureDirectory()
    {
        for (DirectoryInfo? current = new(AppContext.BaseDirectory); current is not null; current = current.Parent)
        {
            string candidate = Path.Combine(current.FullName, "capturas");
            if (Directory.Exists(candidate))
                return candidate;
        }

        return null;
    }

    private async void OnToggleClicked(object sender, RoutedEventArgs e)
    {
        if (_cancellation is not null)
        {
            await _cancellation.CancelAsync();
            return;
        }

        using var cancellation = new CancellationTokenSource();
        _cancellation = cancellation;
        _session = new SimulationSession(_display);
        _error = null;
        SetRunning(true);
        try
        {
            await _session.RunAsync((IFrameSource)Sources.SelectedItem, cancellation.Token);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            _error = exception.Message;
        }
        finally
        {
            _session = null;
            _cancellation = null;
            SetRunning(false);
        }
    }

    private void SetRunning(bool running)
    {
        ToggleButton.Content = running ? "Parar" : "Iniciar";
        Sources.IsEnabled = !running;
        BrightnessSlider.IsEnabled = running;
    }

    private void OnBrightnessChanged(object sender, RoutedPropertyChangedEventArgs<double> e) =>
        _session?.SetBrightness(new Brightness((int)e.NewValue));

    private void Refresh()
    {
        DisplayState state = _display.State;
        Logo.Visibility = state == DisplayState.PlayingLogo ? Visibility.Visible : Visibility.Collapsed;
        Screen.Visibility = state == DisplayState.ShowingFrame ? Visibility.Visible : Visibility.Collapsed;
        Dimmer.Opacity = MaxDimming * (1 - _display.Brightness / 100.0);

        if (state == DisplayState.ShowingFrame && _latestFrame is { } latest && !latest.Jpeg.Span.SequenceEqual(_shownFrame.Span))
        {
            Screen.Source = Decode(latest.Jpeg);
            _shownFrame = latest.Jpeg;
        }

        Status.Text = _error is null ? DescribeStatus(state) : $"Interrompido: {_error}";
    }

    private string DescribeStatus(DisplayState state)
    {
        string description = state switch
        {
            DisplayState.ShowingFrame => "Exibindo",
            DisplayState.PlayingLogo => "Sem quadros: tocando a logo",
            _ => "Apagada",
        };
        return $"{description}   |   Quadros recebidos: {_display.FrameCount}   |   Brilho: {_display.Brightness}%";
    }

    private static BitmapImage Decode(ReadOnlyMemory<byte> jpeg)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = new MemoryStream(jpeg.ToArray());
        image.EndInit();
        image.Freeze();
        return image;
    }

    /// <summary>Lets the frame be swapped atomically between the sending and UI threads.</summary>
    private sealed record FrameHolder(ReadOnlyMemory<byte> Jpeg);
}
