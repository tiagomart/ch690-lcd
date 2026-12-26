using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Ch690.Imaging;

namespace Ch690.App;

/// <summary>
/// Edits the colors that depend on the value, one per row. Rows are reused, so a click on one of them still works when
/// leaving a number box has just changed the list.
/// </summary>
public sealed class ColorStepList : StackPanel
{
    private IReadOnlyList<ColorStep> _steps = [];

    public event Action<IReadOnlyList<ColorStep>>? Changed;

    public void Show(IReadOnlyList<ColorStep> steps)
    {
        _steps = steps;
        while (Children.Count > steps.Count)
            Children.RemoveAt(Children.Count - 1);
        while (Children.Count < steps.Count)
            Children.Add(new Row(this, Children.Count));
        for (int i = 0; i < steps.Count; i++)
            ((Row)Children[i]).Show(steps[i]);
    }

    private void Replace(int index, ColorStep step) => Apply(_steps.Select((old, i) => i == index ? step : old));

    private void Remove(int index) => Apply(_steps.Where((_, i) => i != index));

    private void Apply(IEnumerable<ColorStep> steps) => Changed?.Invoke([.. steps.OrderBy(step => step.From)]);

    private sealed class Row : DockPanel
    {
        private readonly NumberBox _from = new() { Width = 84 };
        private readonly Button _color = new()
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(6, 0, 6, 0),
        };

        public Row(ColorStepList list, int index)
        {
            var remove = new Button { Content = "✕", ToolTip = "Remover faixa" };
            Margin = new Thickness(0, 0, 0, 6);
            SetDock(_from, Dock.Left);
            SetDock(remove, Dock.Right);
            Children.Add(_from);
            Children.Add(remove);
            Children.Add(_color);
            AutomationProperties.SetName(_from, $"Início da faixa {index + 1}");
            AutomationProperties.SetName(remove, $"Remover faixa {index + 1}");

            _from.ValueEntered += value => list.Replace(index, list._steps[index] with { From = value });
            remove.Click += (_, _) => list.Remove(index);
            _color.Click += (_, _) =>
            {
                // The layout may be replaced while the dialog is open.
                IReadOnlyList<ColorStep> steps = list._steps;
                if (ColorPicker.Pick(steps[index].Color) is { } color && steps == list._steps)
                    list.Replace(index, list._steps[index] with { Color = color });
            };
        }

        public void Show(ColorStep step)
        {
            _from.Value = step.From;
            ColorPicker.Show(_color, "Cor", step.Color);
        }
    }
}
