using System.Globalization;
using System.Windows.Controls;
using System.Windows.Input;

namespace Ch690.App;

/// <summary>A text box for a number, accepted with Enter or when leaving it. Anything else brings the old value back.</summary>
public sealed class NumberBox : TextBox
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("pt-BR");
    private float _value;

    public NumberBox() => SetResourceReference(StyleProperty, typeof(TextBox));

    /// <summary>Raised only when the user enters another number.</summary>
    public event Action<float>? ValueEntered;

    public float Value
    {
        get => _value;
        set
        {
            _value = value;
            string text = value.ToString("0.##", Culture);
            if (Text != text)
                Text = text;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Accept();
            e.Handled = true;
        }

        base.OnKeyDown(e);
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        Accept();
    }

    private void Accept()
    {
        bool isNumber = float.TryParse(Text.Replace('.', ','), NumberStyles.Float, Culture, out float entered)
            && float.IsFinite(entered);
        bool isNew = isNumber && entered != _value;
        Value = isNumber ? entered : _value;
        if (isNew)
            ValueEntered?.Invoke(entered);
    }
}
