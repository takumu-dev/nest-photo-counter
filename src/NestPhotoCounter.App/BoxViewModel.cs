using System.ComponentModel;
using System.Globalization;
using NestPhotoCounter.Core;

namespace NestPhotoCounter.App;

/// <summary>One box of a species line. An empty text means "not counted".</summary>
internal sealed class BoxViewModel(string name, Action<int?> change) : INotifyPropertyChanged
{
    private int? _number;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The name for a screen reader.</summary>
    public string Name => name;

    public string Text
    {
        get => _number?.ToString(CultureInfo.InvariantCulture) ?? "";
        set
        {
            if (string.IsNullOrEmpty(value))
            {
                change(null);
            }
            else if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int number)
                && number <= PhotoCount.Maximum)
            {
                change(number);
            }
        }
    }

    public void Show(int? number)
    {
        if (_number != number)
        {
            _number = number;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Text)));
        }
    }
}
