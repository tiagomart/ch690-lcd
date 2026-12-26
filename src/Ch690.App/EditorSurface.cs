using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Ch690.Imaging;
using SkiaSharp;

namespace Ch690.App;

/// <summary>
/// Lies over the preview, in layout coordinates: draws the selection and turns the mouse and the keyboard into edits.
/// </summary>
public sealed class EditorSurface : FrameworkElement
{
    private const double HandleSize = 16;

    /// <summary>Shorter movements are clicks, which must not move anything.</summary>
    private const double MinDragDistance = 4;
    private const double KeyStep = 1;
    private const double LargeKeyStep = 10;

    private static readonly Pen SelectionPen = CreatePen(Color.FromRgb(0x2D, 0xD4, 0xBF), 2);
    private static readonly Pen GuidePen = CreatePen(Color.FromRgb(0xFF, 0x4D, 0xA6), 1.5);

    private readonly ElementPainter _painter = new();
    private LayoutEditor? _editor;
    private Func<LayoutElement, string> _getText = _ => "";
    private Drag? _drag;
    private bool _hasMoved;
    private float? _guideX;
    private float? _guideY;

    public EditorSurface()
    {
        Focusable = true;
        FocusVisualStyle = null;
    }

    /// <summary>Size of the picture in the background, or empty when there is none.</summary>
    public SKSizeI PictureSize { get; set; }

    public void Edit(LayoutEditor editor, Func<LayoutElement, string> getText)
    {
        _editor = editor;
        _getText = getText;
        EndDrag();
        editor.SelectionChanged += EndDrag;
        SKSizeI size = Imaging.Layout.GetSize(editor.Layout.Orientation);
        Width = size.Width;
        Height = size.Height;
    }

    /// <summary>The horizontal position that keeps the element in place with another alignment.</summary>
    public float GetAnchor(LayoutElement element, ElementAlignment alignment)
    {
        SKRect bounds = Measure(element);
        return alignment switch
        {
            ElementAlignment.Center => bounds.MidX,
            ElementAlignment.Right => bounds.Right,
            _ => bounds.Left,
        };
    }

    /// <summary>Moves the element inside the canvas: 0 is the left or top edge, 0.5 the middle and 1 the opposite edge.</summary>
    public LayoutElement Place(LayoutElement element, float? horizontal = null, float? vertical = null)
    {
        SKRect bounds = Measure(element);
        SKSizeI canvas = GetCanvas();
        return element with
        {
            X = horizontal is { } x ? element.X + (canvas.Width - bounds.Width) * x - bounds.Left : element.X,
            Y = vertical is { } y ? element.Y + (canvas.Height - bounds.Height) * y - bounds.Top : element.Y,
        };
    }

    protected override void OnRender(DrawingContext context)
    {
        // A transparent area still receives the mouse.
        context.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        if (_guideX is { } x)
            context.DrawLine(GuidePen, new Point(x, 0), new Point(x, ActualHeight));
        if (_guideY is { } y)
            context.DrawLine(GuidePen, new Point(0, y), new Point(ActualWidth, y));

        if (_editor?.Selected is { } selected)
        {
            Rect bounds = GetBounds(selected);
            context.DrawRectangle(null, SelectionPen, bounds);
            context.DrawRectangle(SelectionPen.Brush, null, GetHandle(selected));
        }
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (_editor is null)
            return;

        Focus();
        Point position = e.GetPosition(this);
        bool isResizing = _editor.Selected is { } current && GetHandle(current).Contains(position);
        if (!isResizing)
            _editor.Select(FindElement(position)?.Id);

        _drag = new Drag(position, _editor.Layout, _editor.Selected, isResizing, $"drag {Guid.NewGuid()}");
        _hasMoved = false;
        CaptureMouse();
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        Point position = e.GetPosition(this);
        if (e.LeftButton == MouseButtonState.Released && _drag is not null)
            EndDrag();

        if (_drag is not { } drag || _editor is null)
        {
            bool isOverHandle = _editor?.Selected is { } selected && GetHandle(selected).Contains(position);
            Cursor = isOverHandle ? Cursors.SizeNWSE : FindElement(position) is null ? Cursors.Arrow : Cursors.SizeAll;
            return;
        }

        Vector moved = position - drag.Start;
        if (!_hasMoved && moved.Length < MinDragDistance)
            return;

        _hasMoved = true;
        if (drag.Element is not { } element)
            MoveBackground(drag, moved);
        else if (drag.IsResizing)
            Resize(element, moved, drag.MergeKey);
        else
            Move(element, moved, drag.MergeKey);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => EndDrag();

    protected override void OnLostMouseCapture(MouseEventArgs e) => EndDrag();

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (_editor?.Selected is null)
            return;

        double step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? LargeKeyStep : KeyStep;
        (double x, double y) = e.Key switch
        {
            Key.Left => (-step, 0d),
            Key.Right => (step, 0d),
            Key.Up => (0d, -step),
            Key.Down => (0d, step),
            _ => (0d, 0d),
        };

        if (e.Key == Key.Delete)
            _editor.RemoveSelected();
        else if (x != 0 || y != 0)
            _editor.ChangeSelected(item => KeepInside(item with { X = item.X + (float)x, Y = item.Y + (float)y }), "keys");
        else
            return;
        e.Handled = true;
    }

    private static Pen CreatePen(Color color, double thickness)
    {
        var pen = new Pen(new SolidColorBrush(color), thickness);
        pen.Freeze();
        return pen;
    }

    private void EndDrag()
    {
        _drag = null;
        _guideX = null;
        _guideY = null;
        ReleaseMouseCapture();
        InvalidateVisual();
    }

    private void Move(LayoutElement original, Vector moved, string mergeKey)
    {
        LayoutElement target = KeepInside(original with { X = original.X + (float)moved.X, Y = original.Y + (float)moved.Y });
        _guideX = null;
        _guideY = null;
        if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))
        {
            SKRect[] others = [.. _editor!.Layout.Elements.Where(e => e.Id != original.Id).Select(Measure)];
            Snapping.Result snap = Snapping.Snap(Measure(target), GetCanvas(), others);
            target = target with { X = target.X + snap.Offset.X, Y = target.Y + snap.Offset.Y };
            _guideX = snap.GuideX;
            _guideY = snap.GuideY;
        }

        _editor!.ChangeSelected(_ => target, mergeKey);
        InvalidateVisual();
    }

    private void Resize(LayoutElement original, Vector moved, string mergeKey)
    {
        SKRect bounds = Measure(original);
        LayoutElement target = original;
        if (original.Kind == ElementKind.Image)
        {
            // Rotated images grow around the center, so they are moved back to keep the corner in place.
            LayoutElement scaled = original.Scale((bounds.Height + (float)moved.Y) / bounds.Height);
            SKRect grown = Measure(scaled);
            target = scaled with { X = scaled.X + bounds.Left - grown.Left, Y = scaled.Y + bounds.Top - grown.Top };
        }
        else if (original.HasWidth)
        {
            // Centered shapes grow to both sides, so the corner still follows the mouse.
            float growth = (float)moved.X * (original.Alignment == ElementAlignment.Center ? 2 : 1);
            target = original with
            {
                Width = Math.Clamp(original.Width + growth, LayoutElement.MinSize, LayoutElement.MaxWidth),
                Size = Math.Clamp(original.Size * (bounds.Height + (float)moved.Y) / bounds.Height, LayoutElement.MinSize, LayoutElement.MaxSize),
            };
        }
        else if (bounds.Height > 0)
        {
            float scale = (bounds.Height + (float)moved.Y) / bounds.Height;
            target = original with { Size = Math.Clamp(MathF.Round(original.Size * scale), LayoutElement.MinSize, LayoutElement.MaxSize) };
        }

        _editor!.ChangeSelected(_ => target, mergeKey);
    }

    /// <summary>The offset is relative to the part that is cropped, so it is converted from the distance in pixels.</summary>
    private void MoveBackground(Drag drag, Vector moved)
    {
        LayoutBackground original = drag.Layout.Background;
        if (_editor!.Layout.Background.Path is null || PictureSize is not { Width: > 0, Height: > 0 } picture)
            return;

        SKSizeI canvas = GetCanvas();
        SKRect place = original.Place(picture, canvas);
        LayoutBackground target = original with
        {
            OffsetX = MoveOffset(original.OffsetX, canvas.Width - place.Width, (float)moved.X),
            OffsetY = MoveOffset(original.OffsetY, canvas.Height - place.Height, (float)moved.Y),
        };
        if (target != _editor.Layout.Background)
            _editor.Change(_editor.Layout with { Background = target }, drag.MergeKey);
    }

    private static float MoveOffset(float offset, float room, float distance) =>
        Math.Abs(room) < 1 ? offset : Math.Clamp(offset + 2 * distance / room, -1, 1);

    private LayoutElement? FindElement(Point position)
    {
        if (_editor is null)
            return null;
        if (_editor.Selected is { } selected && GetBounds(selected).Contains(position))
            return selected;
        return _editor.Layout.Elements.LastOrDefault(element => GetBounds(element).Contains(position));
    }

    /// <summary>The center never leaves the canvas, so an element cannot be lost.</summary>
    private LayoutElement KeepInside(LayoutElement element)
    {
        SKRect bounds = Measure(element);
        SKSizeI canvas = GetCanvas();
        return element with
        {
            X = element.X + Math.Clamp(bounds.MidX, 0, canvas.Width) - bounds.MidX,
            Y = element.Y + Math.Clamp(bounds.MidY, 0, canvas.Height) - bounds.MidY,
        };
    }

    private SKSizeI GetCanvas() => Imaging.Layout.GetSize(_editor!.Layout.Orientation);

    private SKRect Measure(LayoutElement element) => _painter.Measure(element, _getText(element));

    private Rect GetBounds(LayoutElement element)
    {
        SKRect bounds = Measure(element);
        return new Rect(bounds.Left, bounds.Top, bounds.Width, bounds.Height);
    }

    private Rect GetHandle(LayoutElement element)
    {
        Rect bounds = GetBounds(element);
        return new Rect(bounds.Right - HandleSize / 2, bounds.Bottom - HandleSize / 2, HandleSize, HandleSize);
    }

    private sealed record Drag(Point Start, Layout Layout, LayoutElement? Element, bool IsResizing, string MergeKey);
}
