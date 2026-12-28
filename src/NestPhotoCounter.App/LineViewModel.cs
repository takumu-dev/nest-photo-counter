using System.ComponentModel;
using NestPhotoCounter.Core;

namespace NestPhotoCounter.App;

/// <summary>One species line on the screen.</summary>
internal sealed class LineViewModel(Species species, Action<CountBox, int?> change) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public Species Species => species;

    public BoxViewModel Adults { get; } =
        new($"{species.Name}: {Texts.Adults}", number => change(CountBox.Adults, number));

    public BoxViewModel Chicks { get; } =
        new($"{species.Name}: {Texts.Chicks}", number => change(CountBox.Chicks, number));

    public BoxViewModel Eggs { get; } =
        new($"{species.Name}: {Texts.Eggs}", number => change(CountBox.Eggs, number));

    public bool IsSelected
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
            }
        }
    }

    public void Show(SpeciesLine line)
    {
        Adults.Show(line.Adults);
        Chicks.Show(line.Chicks);
        Eggs.Show(line.Eggs);
    }
}
