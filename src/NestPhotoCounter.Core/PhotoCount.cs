namespace NestPhotoCounter.Core;

/// <summary>
/// The species lines, the state and the note of one photo. It never changes: each action gives a new
/// count, or the same object if the action has no effect.
/// </summary>
public sealed class PhotoCount
{
    public const int Maximum = 9999;
    public const int MaximumNoteLength = 500;

    // "No birds", "Not clear" or null. In the last case, the lines decide.
    private readonly PhotoState? _mark;

    internal PhotoCount(IReadOnlyList<SpeciesLine> lines, PhotoState? mark = null, string note = "")
    {
        Lines = lines;
        _mark = mark;
        Note = note;
    }

    public static PhotoCount Empty { get; } = new([]);

    /// <summary>The lines in the order in which the user added them.</summary>
    public IReadOnlyList<SpeciesLine> Lines { get; }

    /// <summary>A note is possible in each state. It does not finish a photo.</summary>
    public string Note { get; }

    public PhotoState State =>
        _mark ?? (Lines.Count > 0 && !EmptyLines.Any() ? PhotoState.Counted : PhotoState.NotCounted);

    /// <summary>The species whose line has three empty boxes. A photo with such a line is not finished.</summary>
    public IEnumerable<Species> EmptyLines => Lines.Where(line => line.IsEmpty).Select(line => line.Species);

    /// <summary>Adds the line of a species if there is none. "No birds" and "Not clear" then end.</summary>
    public PhotoCount AddLine(Species species) =>
        Find(species) is null ? WithLines([.. Lines, new SpeciesLine(species)]) : this;

    public PhotoCount RemoveLine(Species species) =>
        Find(species) is { } line ? WithLines([.. Lines.Where(other => other != line)]) : this;

    /// <summary>Adds one. An empty box becomes 1.</summary>
    public PhotoCount AddOne(Species species, CountBox box) =>
        SetNumber(species, box, Math.Min((Find(species)?[box] ?? 0) + 1, Maximum));

    /// <summary>Removes one. An empty box stays empty, and 0 stays 0.</summary>
    public PhotoCount RemoveOne(Species species, CountBox box) =>
        Find(species)?[box] is { } number ? SetNumber(species, box, Math.Max(number - 1, 0)) : this;

    /// <summary>Puts a number in a box, or makes it empty (null).</summary>
    /// <exception cref="ArgumentOutOfRangeException">The number is not from 0 to 9999.</exception>
    public PhotoCount SetNumber(Species species, CountBox box, int? number)
    {
        if (number is < 0 or > Maximum)
        {
            throw new ArgumentOutOfRangeException(nameof(number));
        }

        return Find(species) is { } line && line[box] != number
            ? WithLines([.. Lines.Select(other => other == line ? line.With(box, number) : other)])
            : this;
    }

    /// <summary>Marks the photo as "No birds" or "Not clear", and removes all lines.</summary>
    /// <exception cref="ArgumentOutOfRangeException">It is another state.</exception>
    public PhotoCount Mark(PhotoState state)
    {
        if (state is not (PhotoState.NoBirds or PhotoState.NotClear))
        {
            throw new ArgumentOutOfRangeException(nameof(state));
        }

        return _mark == state ? this : new PhotoCount([], state, Note);
    }

    /// <summary>
    /// Adds the species of another photo with empty boxes, but only if this photo has no lines. It never
    /// copies a number.
    /// </summary>
    public PhotoCount CopySpecies(PhotoCount other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Lines.Count == 0 && other.Lines.Count > 0
            ? WithLines([.. other.Lines.Select(line => new SpeciesLine(line.Species))])
            : this;
    }

    /// <exception cref="ArgumentOutOfRangeException">The note is longer than 500 characters.</exception>
    public PhotoCount WithNote(string note)
    {
        ArgumentNullException.ThrowIfNull(note);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(note.Length, MaximumNoteLength, nameof(note));
        return note == Note ? this : new PhotoCount(Lines, _mark, note);
    }

    private PhotoCount WithLines(IReadOnlyList<SpeciesLine> lines) => new(lines, mark: null, Note);

    private SpeciesLine? Find(Species species) => Lines.FirstOrDefault(line => line.Species.Id == species.Id);
}
