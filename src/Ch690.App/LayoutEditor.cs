using Ch690.Imaging;

namespace Ch690.App;

/// <summary>The layout being edited, what is selected in it and the changes that can be undone.</summary>
public sealed class LayoutEditor(Layout layout, TimeProvider timeProvider)
{
    private const int MaxUndoSteps = 200;
    private static readonly TimeSpan MergeInterval = TimeSpan.FromSeconds(1);

    private readonly List<Layout> _undo = [];
    private readonly Stack<Layout> _redo = [];
    private string? _lastMergeKey;
    private long _lastChange;

    public event Action? Changed;

    public event Action? SelectionChanged;

    public Layout Layout { get; private set; } = layout;

    /// <summary>Null when the background is selected.</summary>
    public LayoutElement? Selected => Layout.Elements.FirstOrDefault(element => element.Id == SelectedId);

    public Guid? SelectedId { get; private set; }

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    public void Select(Guid? id)
    {
        if (id == SelectedId)
            return;

        SelectedId = id;
        _lastMergeKey = null;
        SelectionChanged?.Invoke();
    }

    /// <param name="next">The layout after the change.</param>
    /// <param name="mergeKey">Quick changes with the same key, such as dragging, are undone together.</param>
    public void Change(Layout next, string? mergeKey = null)
    {
        bool isMerged = mergeKey is not null && mergeKey == _lastMergeKey
            && timeProvider.GetElapsedTime(_lastChange) < MergeInterval;
        if (!isMerged)
        {
            _undo.Add(Layout);
            if (_undo.Count > MaxUndoSteps)
                _undo.RemoveAt(0);
        }

        _redo.Clear();
        _lastMergeKey = mergeKey;
        _lastChange = timeProvider.GetTimestamp();
        SetLayout(next);
    }

    public void ChangeSelected(Func<LayoutElement, LayoutElement> change, string? mergeKey = null)
    {
        if (Selected is not { } selected)
            return;

        LayoutElement changed = change(selected);
        if (changed != selected)
            Change(Layout with { Elements = [.. Layout.Elements.Select(e => e.Id == selected.Id ? changed : e)] }, mergeKey);
    }

    public void Add(LayoutElement element)
    {
        Change(Layout with { Elements = [.. Layout.Elements, element] });
        Select(element.Id);
    }

    public void RemoveSelected()
    {
        if (Selected is not { } selected)
            return;

        Change(Layout with { Elements = [.. Layout.Elements.Where(e => e.Id != selected.Id)] });
    }

    public void DuplicateSelected()
    {
        const float distance = 20;
        if (Selected is { } selected)
            Add(selected with { Id = Guid.NewGuid(), X = selected.X + distance, Y = selected.Y + distance });
    }

    public void MoveSelected(bool toFront)
    {
        if (Selected is not { } selected)
            return;

        IEnumerable<LayoutElement> others = Layout.Elements.Where(e => e.Id != selected.Id);
        Change(Layout with { Elements = toFront ? [.. others, selected] : [selected, .. others] });
    }

    public void Undo()
    {
        if (!CanUndo)
            return;

        _redo.Push(Layout);
        Layout previous = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        Restore(previous);
    }

    public void Redo()
    {
        if (!CanRedo)
            return;

        _undo.Add(Layout);
        Restore(_redo.Pop());
    }

    private void Restore(Layout layout)
    {
        _lastMergeKey = null;
        SetLayout(layout);
    }

    private void SetLayout(Layout layout)
    {
        Layout = layout;

        // Before telling anyone, so nobody ever sees a selected element that no longer exists.
        bool isSelectionGone = SelectedId is not null && Selected is null;
        if (isSelectionGone)
            SelectedId = null;
        Changed?.Invoke();
        if (isSelectionGone)
            SelectionChanged?.Invoke();
    }
}
