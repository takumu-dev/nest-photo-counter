using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;

namespace NestPhotoCounter.App;

/// <summary>A text box for a whole number from 0 to 9999, or for no number.</summary>
internal sealed class NumberBox : TextBox
{
    public NumberBox()
    {
        MaxLength = 4;
        // The clipboard can have a text that is not a number.
        AddHandler(PastingFromClipboardEvent, (_, e) => e.Handled = true);
        // The app has its own list of changes.
        IsUndoEnabled = false;
    }

    // Without this, the box gets no design.
    protected override Type StyleKeyOverride => typeof(TextBox);

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        // The new number replaces the old one, the same as after Tab. If not, a click and a 5 make 51 of a 1.
        Focus();
        SelectAll();
        // Without this, the text box changes the selection when the mouse moves during the click.
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnTextInput(TextInputEventArgs e)
    {
        if (e.Text?.All(char.IsAsciiDigit) != true)
        {
            e.Handled = true;
        }

        base.OnTextInput(e);
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        // "007" becomes "7".
        if (int.TryParse(Text, NumberStyles.None, CultureInfo.InvariantCulture, out int number))
        {
            Text = number.ToString(CultureInfo.InvariantCulture);
        }

        base.OnLostFocus(e);
    }
}
