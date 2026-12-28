using System.Collections.ObjectModel;
using System.ComponentModel;
using NestPhotoCounter.Core;

namespace NestPhotoCounter.App;

/// <summary>
/// The species lines of the visible photo. It saves each change immediately. All members are for the
/// screen thread.
/// </summary>
internal sealed class CountViewModel(AppService service) : INotifyPropertyChanged
{
    private Photo? _photo;
    private PhotoCount _count = PhotoCount.Empty;

    // Each save starts after the save before it, so that an old count never replaces a new one.
    private Task _lastSave = Task.CompletedTask;
    private string? _saveError;
    private bool _isWarned;

    public event PropertyChangedEventHandler? PropertyChanged;

    public IReadOnlyList<Species> Species => service.Species;

    public string Observer => service.Observer.Name;

    public ObservableCollection<LineViewModel> Lines { get; } = [];

    public bool HasNoLines => Lines.Count == 0;

    /// <summary>False while the app shows no picture. The user cannot count what they do not see.</summary>
    public bool CanCount { get; private set; }

    /// <summary>False from the start of the work for another photo until that photo is visible.</summary>
    public bool IsLocked { get; set; }

    public string? SaveText { get; private set; }

    public bool HasSaveError => _saveError is not null;

    /// <summary>False while a change is not saved. After the warning, the user can close the window.</summary>
    public bool CanClose => _lastSave.IsCompleted && (!HasSaveError || _isWarned);

    private LineViewModel? Selected => Lines.FirstOrDefault(line => line.IsSelected);

    /// <summary>Shows the count of a photo in place of the count before.</summary>
    public void Show(Photo? photo, PhotoCount count, bool canCount)
    {
        _photo = photo;
        _count = count;
        CanCount = canCount;
        // No line is selected, so that a key does not change an old count by mistake.
        Lines.Clear();
        ShowLines();
        SaveText = count.Lines.Count > 0 ? Texts.Saved : null;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    /// <summary>Selects the line of a species, and adds it if there is none.</summary>
    public void SelectSpecies(Species species)
    {
        Change(_count.AddLine(species));
        Select(Lines.FirstOrDefault(line => line.Species == species));
    }

    public void Select(LineViewModel? selected)
    {
        foreach (LineViewModel line in Lines)
        {
            line.IsSelected = line == selected;
        }
    }

    public void AddOne(CountBox box)
    {
        if (Selected is { } line)
        {
            Change(_count.AddOne(line.Species, box));
        }
    }

    public void RemoveOne(CountBox box)
    {
        if (Selected is { } line)
        {
            Change(_count.RemoveOne(line.Species, box));
        }
    }

    /// <summary>Removes the selected line. Then no line is selected, so that a second press does nothing.</summary>
    public void RemoveLine()
    {
        if (Selected is { } line)
        {
            Change(_count.RemoveLine(line.Species));
        }
    }

    /// <summary>
    /// Waits until all changes are saved, and tries again after an error. It gives false if a change is
    /// not saved.
    /// </summary>
    public async Task<bool> FinishSavingAsync()
    {
        await _lastSave;
        if (HasSaveError)
        {
            StartSave();
            await _lastSave;
        }

        return !HasSaveError;
    }

    /// <summary>Tells the user that the next try to close the window loses the change.</summary>
    public void WarnBeforeClose()
    {
        _isWarned = true;
        ShowSaveText(Texts.NotSavedAtClose(_saveError ?? ""));
    }

    private void Change(PhotoCount count)
    {
        if (!CanCount || IsLocked || ReferenceEquals(count, _count))
        {
            return;
        }

        _count = count;
        ShowLines();
        StartSave();
    }

    // The lines on the screen stay the same objects, so that a box keeps its focus and its cursor.
    private void ShowLines()
    {
        foreach (LineViewModel gone in Lines.Where(line => _count.Lines.All(one => one.Species != line.Species)).ToList())
        {
            Lines.Remove(gone);
        }

        foreach (SpeciesLine line in _count.Lines)
        {
            LineViewModel? shown = Lines.FirstOrDefault(one => one.Species == line.Species);
            if (shown is null)
            {
                shown = new LineViewModel(
                    line.Species, (box, number) => Change(_count.SetNumber(line.Species, box, number)));
                Lines.Add(shown);
            }

            shown.Show(line);
        }

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasNoLines)));
    }

    private void StartSave()
    {
        _isWarned = false;
        ShowSaveText(Texts.Saving);
        _lastSave = SaveAsync(_lastSave, _photo!, _count);
    }

    private async Task SaveAsync(Task before, Photo photo, PhotoCount count)
    {
        await before;
        try
        {
            await service.SaveCountAsync(photo, count);
            _saveError = null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // A later save contains this change too. Its result then counts.
            _saveError = error.Message;
        }

        if (ReferenceEquals(count, _count))
        {
            ShowSaveText(_saveError is null ? Texts.Saved : Texts.NotSaved(_saveError));
        }
    }

    private void ShowSaveText(string text)
    {
        SaveText = text;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SaveText)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasSaveError)));
    }
}
