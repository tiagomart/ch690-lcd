using System.IO;
using System.Windows;
using Ch690.Audio;
using Ch690.Imaging;
using Microsoft.Win32;

namespace Ch690.App;

public partial class App : Application
{
    private const string ShowWindowEventName = "Ch690Lcd.ShowWindow";

    /// <summary>Tells the installer that the program is open.</summary>
    private const string RunningMutexName = "Ch690Lcd.Running";
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(2);

    private readonly DisplaySession _session;
    private readonly SensorClient _sensors;
    private readonly LayoutPlayer _player;
    private readonly Workspace _workspace;
    private readonly ProgramWatcher _programs;
    private readonly VolumeMonitor _volume = new();
    private EventWaitHandle? _showWindowEvent;
    private Mutex? _running;
    private TrayIcon? _tray;
    private bool _resumeSession;

    public App()
    {
        _session = new DisplaySession(new UsbDisplayConnector(), TimeProvider.System);
        _sensors = new SensorClient(TimeProvider.System);
        _player = new LayoutPlayer(_session, _sensors, new MusicMonitor(), new SoundMonitor(), TimeProvider.System);
        var media = new MediaStore(Path.Combine(Workspace.DefaultDirectory, "media"));
        _workspace = new Workspace(
            new PreferencesStore(Path.Combine(Workspace.DefaultDirectory, "preferences.json")),
            new LayoutStore(Path.Combine(Workspace.DefaultDirectory, "layouts")),
            new ThemeLibrary(Path.Combine(AppContext.BaseDirectory, "themes"), media), media, _session, _player);
        _programs = new ProgramWatcher(_workspace);
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _showWindowEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowWindowEventName, out bool isFirst);
        if (!isFirst)
        {
            _showWindowEvent.Set();
            Shutdown();
            return;
        }

        _running = new Mutex(initiallyOwned: false, RunningMutexName);
        ThreadPool.RegisterWaitForSingleObject(
            _showWindowEvent, (_, _) => Dispatcher.BeginInvoke(OpenWindow), null, Timeout.Infinite, executeOnlyOnce: false);
        _workspace.Load();
        _player.Start();
        _programs.Start();
        _tray = new TrayIcon(_workspace, OpenWindow, Shutdown);
        _session.StatusChanged += () => Dispatcher.BeginInvoke(ReportProblem);
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.SessionSwitch += OnSessionSwitch;
        _volume.Changed += level => Dispatcher.BeginInvoke(() => ShowVolume(level));
        _volume.Start();
        if (!e.Args.Contains(StartupEntry.TrayArgument))
            OpenWindow();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_tray is not null)
        {
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            _volume.Dispose();
            _workspace.SaveChanges();
            Task.WaitAll([_player.StopAsync(), _session.StopAsync()], StopTimeout);
            _sensors.Stop();
            _tray.Dispose();
        }

        _showWindowEvent?.Dispose();
        _running?.Dispose();
        base.OnExit(e);
    }

    private void OpenWindow()
    {
        MainWindow window = Windows.OfType<MainWindow>().FirstOrDefault()
            ?? new MainWindow(_workspace, _player, _session, _sensors);
        window.Show();
        if (window.WindowState == WindowState.Minimized)
            window.WindowState = WindowState.Normal;
        window.Activate();
    }

    private void ReportProblem()
    {
        if (Windows.OfType<MainWindow>().Any())
            return;

        if (_session.Status == DisplayStatus.OfficialSoftwareOpen)
            _tray?.ShowError(Messages.OfficialSoftwareOpen);
        else if (_session.Status == DisplayStatus.Failed)
            _tray?.ShowError(Messages.Describe(_session));
    }

    private void ShowVolume(VolumeLevel level)
    {
        if (_workspace.Preferences.ShowsVolume)
            _player.ShowVolume(level);
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.SessionUnlock)
            Dispatcher.BeginInvoke(() => _workspace.SetLocked(e.Reason == SessionSwitchReason.SessionLock));
    }

    /// <summary>Stops between frames before the computer sleeps, so no transfer is cut in the middle.</summary>
    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Suspend)
        {
            _resumeSession |= _session.Status is not (DisplayStatus.Stopped or DisplayStatus.Failed);
            _session.StopAsync().Wait(StopTimeout);
        }
        else if (e.Mode == PowerModes.Resume && _resumeSession)
        {
            _resumeSession = false;
            _session.Start();
        }
    }
}
