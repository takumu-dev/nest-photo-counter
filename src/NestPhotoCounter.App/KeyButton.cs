using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace NestPhotoCounter.App;

/// <summary>A button that also shows the key for the same action. A click leaves the focus where it is.</summary>
internal sealed class KeyButton : Button
{
    private static readonly IBrush _keyColor = new SolidColorBrush(Color.FromRgb(0x7C, 0xC4, 0xFF)).ToImmutable();

    public KeyButton() => Focusable = false;

    public string Key { get; set; } = "";

    public string Text { get; set; } = "";

    // Without this, the button gets no design.
    protected override Type StyleKeyOverride => typeof(Button);

    protected override void OnInitialized()
    {
        base.OnInitialized();
        Content = new TextBlock
        {
            Inlines =
            [
                new Run(Key) { FontWeight = FontWeight.Bold, Foreground = _keyColor },
                new Run($"  {Text}"),
            ],
        };
        AutomationProperties.SetName(this, Text);
    }
}
