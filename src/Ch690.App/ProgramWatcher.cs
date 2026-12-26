using System.Windows.Threading;
using Ch690.Programs;

namespace Ch690.App;

/// <summary>Applies the program rules of the workspace. Used only by the UI thread.</summary>
public sealed class ProgramWatcher
{
    private readonly Workspace _workspace;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private ProgramRule? _current;
    private bool _isReading;

    public ProgramWatcher(Workspace workspace)
    {
        _workspace = workspace;
        _timer.Tick += (_, _) => Check();
    }

    public void Start() => _timer.Start();

    private async void Check()
    {
        bool isNeeded = _workspace.Preferences.ProgramRules.Count > 0 || _current is not null;
        if (_isReading || !isNeeded)
            return;

        _isReading = true;
        OpenPrograms open = await Task.Run(OpenPrograms.Read);
        _isReading = false;

        // Only changes are applied, so a layout the user picks while playing stays.
        ProgramRule? rule = ProgramRule.Choose(_workspace.Preferences.ProgramRules, open, _current);
        if (rule == _current)
            return;

        _current = rule;
        _workspace.ShowForProgram(rule?.LayoutId);
    }
}
