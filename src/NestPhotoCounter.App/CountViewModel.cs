using System.Collections.ObjectModel;
using System.ComponentModel;
using NestPhotoCounter.Core;

namespace NestPhotoCounter.App;

/// <summary>
/// The species lines, the state and the note of the visible photo. It saves each change immediately, and
/// it can undo the last changes. All members are for the screen thread.
/// </summary>
internal sealed class CountViewModel(AppService service) : INotifyPropertyChanged
{
    private const int MaximumChanges = 100;

    private static readonly string[] _namesOfCount =
        [nameof(HasLines), nameof(IsNotStarted), nameof(StateText), nameof(IsFinished), nameof(Note)];

    // The last changes since the start of the app, also of other photos. They are not in the database: a
    // change that is not saved can then be undone too.
    private readonly List<(Photo Photo, PhotoCount Before)> _changes = [];

    // All that the user types in one place, one time, is one change.
    private TypingPlace? _typedIn;
    private Photo? _photo;
    private PhotoCount _count = PhotoCount.Empty;

    // Each save starts after the save before it, so that an old count never replaces a new one.
    private Task _lastSave = Task.CompletedTask;
    private int _saves;
    private string? _saveError;
    private bool _isWarned;

    public event PropertyChangedEventHandler? PropertyChanged;

    public IReadOnlyList<Species> Species => service.Species;

    public string Observer => service.Observer.Name;

    public ObservableCollection<LineViewModel> Lines { get; } = [];

    public bool HasLines => Lines.Count > 0;

    public bool IsNotStarted => CanCount && !HasLines && _count.State == PhotoState.NotCounted;

    public string StateText => _count.State switch
    {
        PhotoState.Counted => Texts.Counted,
        PhotoState.NotCounted => HasLines ? Texts.LineIsEmpty : Texts.NotCounted,
        PhotoState state => NameOf(state),
    };

    public bool IsFinished => _count.State != PhotoState.NotCounted;

    public string Note
    {
        get => _count.Note;
        // The text box can have no text at all.
        set
        {
            if (Change(_count.WithNote(value ?? ""), TypingPlace.Note)
                && _count.Note.Length == PhotoCount.MaximumNoteLength)
            {
                Hint = Texts.NoteIsFull;
            }
        }
    }

    /// <summary>A short message about the last action or about the photo before.</summary>
    public string? Hint
    {
        get;
        set
        {
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Hint)));
        }
    }

    /// <summary>The state that the user selected for a photo with lines. The app waits for their answer.</summary>
    public PhotoState? Question
    {
        get;
        set
        {
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Question)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(QuestionText)));
        }
    }

    public string? QuestionText => Question is { } state ? Texts.RemoveLinesQuestion(NameOf(state)) : null;

    /// <summary>False while the app shows no picture. The user cannot count what they do not see.</summary>
    public bool CanCount { get; private set; }

    /// <summary>
    /// True if the photo can be "Not clear" and can have a note. This is also possible for a photo that is
    /// damaged.
    /// </summary>
    public bool CanMark { get; private set; }

    /// <summary>False from the start of the work for another photo until that photo is visible.</summary>
    public bool IsLocked { get; set; }

    public string? SaveText { get; private set; }

    public bool HasSaveError => _saveError is not null;

    /// <summary>False while a change is not saved. After the warning, the user can close the window.</summary>
    public bool CanClose => _lastSave.IsCompleted && (!HasSaveError || _isWarned);

    /// <summary>The photo of the last change, or null if there is nothing to undo.</summary>
    public Photo? LastChanged => _changes.Count > 0 ? _changes[^1].Photo : null;

    /// <summary>A message if a species line of the photo has no number.</summary>
    public string? NotFinishedText =>
        _photo is not null && _count.EmptyLines.Any()
            ? Texts.NotFinished(
                $"{_photo.VisitFolder}/{_photo.Path}", _count.EmptyLines.Select(species => species.Name))
            : null;

    private LineViewModel? Selected => Lines.FirstOrDefault(line => line.IsSelected);

    /// <summary>Shows the count of a photo in place of the count before.</summary>
    public void Show(Photo? photo, PhotoCount count, bool canCount, bool canMark, string? hint)
    {
        _photo = photo;
        _count = count;
        _typedIn = null;
        CanCount = canCount;
        CanMark = canMark;
        Question = null;
        Hint = hint;
        // No line is selected, so that a key does not change an old count by mistake.
        Lines.Clear();
        ShowLines();
        SaveText = ReferenceEquals(count, PhotoCount.Empty) ? null : Texts.Saved;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    /// <summary>Selects the line of a species, and adds it if there is none.</summary>
    public void SelectSpecies(Species species)
    {
        ChangeLines(_count.AddLine(species));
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
            ChangeLines(_count.AddOne(line.Species, box));
        }
    }

    public void RemoveOne(CountBox box)
    {
        if (Selected is { } line)
        {
            ChangeLines(_count.RemoveOne(line.Species, box));
        }
    }

    /// <summary>Removes the selected line. Then no line is selected, so that a second press does nothing.</summary>
    public void RemoveLine()
    {
        if (Selected is { } line)
        {
            ChangeLines(_count.RemoveLine(line.Species));
        }
    }

    /// <summary>Adds the species of another photo, and selects the first one.</summary>
    public void CopySpecies(PhotoCount other)
    {
        ChangeLines(_count.CopySpecies(other));
        Select(Lines.FirstOrDefault());
    }

    /// <summary>Marks the photo as "No birds" or "Not clear", and removes its lines.</summary>
    public void Mark(PhotoState state) => Change(_count.Mark(state));

    /// <summary>The next number or text that the user types is a new change.</summary>
    public void EndTyping() => _typedIn = null;

    /// <summary>Gives the count from before the last change back. The photo of this change must be visible.</summary>
    public void Undo()
    {
        PhotoCount before = _changes[^1].Before;
        _changes.RemoveAt(_changes.Count - 1);
        _typedIn = null;
        Replace(before);
    }

    /// <summary>Removes the changes of a photo from the changes that the app can undo.</summary>
    public void Forget(Photo photo) => _changes.RemoveAll(change => change.Photo.IsSameAs(photo));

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

    private static string NameOf(PhotoState state) => state == PhotoState.NoBirds ? Texts.NoBirds : Texts.NotClear;

    private void ChangeLines(PhotoCount count, TypingPlace? typedIn = null)
    {
        if (CanCount)
        {
            Change(count, typedIn);
        }
    }

    private bool Change(PhotoCount count, TypingPlace? typedIn = null)
    {
        if (IsLocked || ReferenceEquals(count, _count))
        {
            return false;
        }

        if (typedIn is not null && typedIn == _typedIn)
        {
            if (typedIn.IsSame(count, _changes[^1].Before))
            {
                // The user removed all that they typed. There is nothing to undo.
                _changes.RemoveAt(_changes.Count - 1);
                typedIn = null;
            }
        }
        else
        {
            _changes.Add((_photo!, _count));
            if (_changes.Count > MaximumChanges)
            {
                _changes.RemoveAt(0);
            }
        }

        _typedIn = typedIn;
        Hint = null;
        Replace(count);
        return true;
    }

    private void Replace(PhotoCount count)
    {
        _count = count;
        ShowLines();
        StartSave();
    }

    // The lines on the screen stay the same objects, so that a box keeps its focus and its cursor.
    private void ShowLines()
    {
        List<LineViewModel> allGone =
            [.. Lines.Where(line => _count.Lines.All(one => one.Species != line.Species))];
        foreach (LineViewModel gone in allGone)
        {
            Lines.Remove(gone);
        }

        foreach ((int index, SpeciesLine line) in _count.Lines.Index())
        {
            LineViewModel? shown = Lines.FirstOrDefault(one => one.Species == line.Species);
            if (shown is null)
            {
                shown = new LineViewModel(
                    line.Species,
                    (box, number) =>
                        ChangeLines(
                            _count.SetNumber(line.Species, box, number), new TypingPlace(line.Species, box)));
                // An undo gives a line back at its place.
                Lines.Insert(index, shown);
            }

            shown.Show(line);
        }

        foreach (string name in _namesOfCount)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    private void StartSave()
    {
        _isWarned = false;
        ShowSaveText(Texts.Saving);
        _lastSave = SaveAsync(_lastSave, _photo!, _count, ++_saves);
    }

    private async Task SaveAsync(Task before, Photo photo, PhotoCount count, int number)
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

        if (number == _saves)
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

    /// <summary>A number box, or the note.</summary>
    private sealed record TypingPlace(Species? Species, CountBox Box)
    {
        public static TypingPlace Note { get; } = new(null, default);

        /// <summary>True if this place has the same content in the two counts.</summary>
        public bool IsSame(PhotoCount one, PhotoCount other) =>
            Species is null ? one.Note == other.Note : NumberIn(one) == NumberIn(other);

        private int? NumberIn(PhotoCount count) => count.Lines.Single(line => line.Species == Species)[Box];
    }
}
