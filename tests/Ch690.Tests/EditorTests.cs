using Ch690.App;
using Ch690.Imaging;
using SkiaSharp;
using Xunit;

namespace Ch690.Tests;

public sealed class EditorTests
{
    private readonly ManualTimeProvider _time = new();
    private readonly LayoutEditor _editor;

    public EditorTests() => _editor = new LayoutEditor(new Layout { Name = "Teste" }, _time);

    [Fact]
    public void ADragIsUndoneAtOnce()
    {
        _editor.Add(new LayoutElement { Kind = ElementKind.Time });
        for (int x = 1; x <= 50; x++)
            _editor.ChangeSelected(element => element with { X = x }, "drag");
        _editor.Undo();
        Assert.Equal(0, _editor.Selected!.X);
        _editor.Redo();
        Assert.Equal(50, _editor.Selected!.X);
    }

    [Fact]
    public void ChangesFarApartAreUndoneSeparately()
    {
        _editor.Add(new LayoutElement { Kind = ElementKind.Time });
        _editor.ChangeSelected(element => element with { X = 1 }, "keys");
        _time.Advance(TimeSpan.FromSeconds(2));
        _editor.ChangeSelected(element => element with { X = 2 }, "keys");
        _editor.Undo();
        Assert.Equal(1, _editor.Selected!.X);
    }

    [Fact]
    public void UndoingAnAdditionClearsTheSelection()
    {
        _editor.Add(new LayoutElement { Kind = ElementKind.Time });
        _editor.Undo();
        Assert.Null(_editor.SelectedId);
        Assert.Empty(_editor.Layout.Elements);
        Assert.False(_editor.CanUndo);
    }

    [Fact]
    public void TheSelectionAlwaysExistsWhenAChangeIsAnnounced()
    {
        int announced = 0;
        _editor.Changed += Check;
        _editor.SelectionChanged += Check;

        _editor.Add(new LayoutElement { Kind = ElementKind.Graph });
        _editor.DuplicateSelected();
        _editor.RemoveSelected();
        _editor.Undo();
        _editor.Select(_editor.Layout.Elements[^1].Id);
        _editor.Undo();
        _editor.Undo();
        _editor.Redo();
        Assert.True(announced > 0);

        void Check()
        {
            announced++;
            Assert.Equal(_editor.SelectedId, _editor.Selected?.Id);
        }
    }

    [Fact]
    public void ANewChangeDiscardsWhatWasUndone()
    {
        _editor.Add(new LayoutElement { Kind = ElementKind.Time });
        _editor.Undo();
        _editor.Add(new LayoutElement { Kind = ElementKind.Date });
        Assert.False(_editor.CanRedo);
    }

    [Fact]
    public void ElementsAreDuplicatedReorderedAndRemoved()
    {
        _editor.Add(new LayoutElement { Kind = ElementKind.Time });
        Guid original = _editor.SelectedId!.Value;
        _editor.DuplicateSelected();
        Assert.NotEqual(original, _editor.SelectedId);
        _editor.MoveSelected(toFront: false);
        Assert.Equal(original, _editor.Layout.Elements[^1].Id);
        _editor.RemoveSelected();
        Assert.Equal(original, Assert.Single(_editor.Layout.Elements).Id);
    }

    [Fact]
    public void NearbyLinesAttractAndDistantOnesDoNot()
    {
        var canvas = new SKSizeI(1024, 600);
        Snapping.Result center = Snapping.Snap(SKRect.Create(465, 100, 100, 50), canvas, []);
        Assert.Equal((new SKPoint(-3, 0), 512f, (float?)null), (center.Offset, center.GuideX, center.GuideY));

        Snapping.Result other = Snapping.Snap(SKRect.Create(205, 296, 100, 50), canvas, [SKRect.Create(200, 400, 300, 40)]);
        Assert.Equal(-5, other.Offset.X);
        Assert.Equal(200f, other.GuideX);

        Snapping.Result none = Snapping.Snap(SKRect.Create(100, 100, 50, 50), canvas, []);
        Assert.Equal(new Snapping.Result(SKPoint.Empty, null, null), none);
    }
}
