using System.IO;
using Ch690.Imaging;
using Ch690.Protocol;

namespace Ch690.App;

/// <summary>
/// The user's layouts and preferences. Every change is shown at once and saved shortly after. Used only by the UI thread.
/// </summary>
public sealed class Workspace(
    PreferencesStore preferencesStore, LayoutStore layoutStore, ThemeLibrary themes, MediaStore media, DisplaySession session, LayoutPlayer player)
{
    private readonly List<Layout> _layouts = [];
    private Preferences _preferences = new();
    private readonly HashSet<Guid> _unsavedLayouts = [];
    private bool _hasUnsavedPreferences;

    /// <summary>Null unless a layout is being shown because Windows is locked.</summary>
    private Guid? _layoutAfterUnlock;

    public static string DefaultDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Ch690Lcd");

    /// <summary>Raised when layouts are added, removed, renamed or selected.</summary>
    public event Action? LayoutsChanged;

    public event Action? SaveErrorChanged;

    /// <summary>Why the last changes are not in the files. They are kept and saved with the next ones.</summary>
    public Exception? SaveError { get; private set; }

    public IReadOnlyList<Layout> Layouts => _layouts;

    public ThemeLibrary Themes => themes;

    public MediaStore Media => media;

    public Layout Current { get; private set; } = null!;

    public Preferences Preferences => _preferences;

    public void Load()
    {
        _preferences = preferencesStore.Load();
        _layouts.AddRange(layoutStore.LoadAll());
        if (_layouts.Count == 0)
        {
            foreach (LayoutOrientation orientation in Enum.GetValues<LayoutOrientation>())
                Add(Import(themes.All.First(theme => theme.Orientation == orientation)));
        }

        session.SetBrightness(new Brightness(_preferences.Brightness));
        Current = _layouts.Find(layout => layout.Id == _preferences.LayoutId) ?? _layouts[0];
        RemoveBrokenRules();
        Show();
    }

    public void Select(Guid id)
    {
        if (id != _preferences.LayoutId)
            SavePreferences(_preferences with { LayoutId = id });
        SwitchTo(id);
    }

    /// <summary>Shows a layout without making it the user's choice, or goes back to that choice with null.</summary>
    public void ShowForProgram(Guid? id)
    {
        Guid layoutId = id ?? _preferences.LayoutId ?? _layouts[0].Id;
        if (_layoutAfterUnlock is null)
            SwitchTo(layoutId);
        else
            _layoutAfterUnlock = layoutId;
    }

    /// <summary>Shows the layout chosen for when Windows is locked, then goes back to the one that was there.</summary>
    public void SetLocked(bool isLocked)
    {
        if (isLocked && _layoutAfterUnlock is null && _preferences.LockedLayoutId is { } lockedId)
        {
            _layoutAfterUnlock = Current.Id;
            SwitchTo(lockedId);
        }
        else if (!isLocked && _layoutAfterUnlock is { } id)
        {
            _layoutAfterUnlock = null;
            SwitchTo(id);
        }
    }

    public void SetLockedLayout(Guid? id) => SavePreferences(_preferences with { LockedLayoutId = id });

    public void SetShowsVolume(bool showsVolume) => SavePreferences(_preferences with { ShowsVolume = showsVolume });

    public void SetProgramRules(IReadOnlyList<ProgramRule> rules) =>
        SavePreferences(_preferences with { ProgramRules = rules });

    public void Create(Layout theme) => AddAndSelect(Import(theme));

    public void DuplicateCurrent() =>
        AddAndSelect(Current with { Id = Guid.NewGuid(), Name = GetUniqueName($"{Current.Name} (cópia)") });

    /// <summary>
    /// The last layout cannot be deleted, because the display always needs one. If it was being shown, the layout the
    /// user chose takes its place, or the next one in the list when it was the chosen one.
    /// </summary>
    public void Delete(Guid id)
    {
        int index = _layouts.FindIndex(layout => layout.Id == id);
        if (_layouts.Count == 1 || index < 0)
            return;

        layoutStore.Delete(id);
        _layouts.RemoveAt(index);
        _unsavedLayouts.Remove(id);
        RemoveBrokenRules();
        if (!_layouts.Exists(layout => layout.Id == _preferences.LayoutId))
            SavePreferences(_preferences with { LayoutId = _layouts[Math.Min(index, _layouts.Count - 1)].Id });
        if (Current.Id == id)
            SwitchTo(_preferences.LayoutId!.Value);
        else
            LayoutsChanged?.Invoke();
    }

    /// <summary>Replaces the current layout with an edited version of it.</summary>
    public void Update(Layout layout)
    {
        bool isRenamed = layout.Name != Current.Name;
        _layouts[_layouts.IndexOf(Current)] = layout;
        Current = layout;
        _unsavedLayouts.Add(layout.Id);
        Show();
        if (isRenamed)
            LayoutsChanged?.Invoke();
    }

    public void SetFlipped(bool isFlipped)
    {
        SavePreferences(_preferences with { IsFlipped = isFlipped });
        Show();
    }

    public void SetBrightness(int percent)
    {
        if (percent == _preferences.Brightness)
            return;

        session.SetBrightness(new Brightness(percent));
        SavePreferences(_preferences with { Brightness = percent });
    }

    public void SaveChanges()
    {
        Exception? error = null;
        try
        {
            if (_hasUnsavedPreferences)
            {
                preferencesStore.Save(_preferences);
                _hasUnsavedPreferences = false;
            }

            foreach (Layout layout in _layouts.Where(layout => _unsavedLayouts.Contains(layout.Id)))
            {
                layoutStore.Save(layout);
                _unsavedLayouts.Remove(layout.Id);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Another program, such as an antivirus, may be using the file for a moment.
            error = exception;
        }

        if (error == SaveError)
            return;

        SaveError = error;
        SaveErrorChanged?.Invoke();
    }

    private void SwitchTo(Guid id)
    {
        if (id == Current.Id || _layouts.Find(layout => layout.Id == id) is not { } layout)
            return;

        SaveChanges();
        Current = layout;
        Show();
        LayoutsChanged?.Invoke();
    }

    /// <summary>References to layouts that no longer exist.</summary>
    private void RemoveBrokenRules()
    {
        ProgramRule[] rules = [.. _preferences.ProgramRules.Where(rule => _layouts.Exists(layout => layout.Id == rule.LayoutId))];
        if (rules.Length != _preferences.ProgramRules.Count)
            SetProgramRules(rules);
        if (_preferences.LockedLayoutId is { } id && !_layouts.Exists(layout => layout.Id == id))
            SetLockedLayout(null);
    }

    private void Show() => player.Show(Current, _preferences.IsFlipped);

    private Layout Import(Layout theme)
    {
        Layout layout = themes.Import(theme);
        return layout with { Name = GetUniqueName(layout.Name) };
    }

    private void AddAndSelect(Layout layout)
    {
        Add(layout);
        Select(layout.Id);
    }

    private void Add(Layout layout)
    {
        _layouts.Add(layout);
        _unsavedLayouts.Add(layout.Id);
        SaveChanges();
    }

    private string GetUniqueName(string name)
    {
        string unique = name;
        for (int number = 2; _layouts.Exists(layout => layout.Name == unique); number++)
            unique = $"{name} {number}";
        return unique;
    }

    private void SavePreferences(Preferences preferences)
    {
        _preferences = preferences;
        _hasUnsavedPreferences = true;
        SaveChanges();
    }
}
