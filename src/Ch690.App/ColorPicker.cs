using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Ch690.Imaging;
using SkiaSharp;

namespace Ch690.App;

internal static class ColorPicker
{
    /// <summary>Returns null when the user gives up.</summary>
    public static string? Pick(string current)
    {
        SKColor color = ElementPainter.ParseColor(current);
        using var dialog = new System.Windows.Forms.ColorDialog
        {
            Color = System.Drawing.Color.FromArgb(color.Red, color.Green, color.Blue),
            FullOpen = true,
        };
        return dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK
            ? $"#{dialog.Color.R:X2}{dialog.Color.G:X2}{dialog.Color.B:X2}"
            : null;
    }

    public static void Show(Button button, string label, string color)
    {
        SKColor parsed = ElementPainter.ParseColor(color);
        var content = new StackPanel { Orientation = Orientation.Horizontal };
        content.Children.Add(new Border
        {
            Width = 18,
            Height = 18,
            Margin = new Thickness(0, 0, 10, 0),
            CornerRadius = new CornerRadius(4),
            BorderThickness = new Thickness(1),
            BorderBrush = Brushes.Gray,
            Background = new SolidColorBrush(Color.FromRgb(parsed.Red, parsed.Green, parsed.Blue)),
        });
        content.Children.Add(new TextBlock { Text = label });
        button.Content = content;
        AutomationProperties.SetName(button, label);
    }
}
