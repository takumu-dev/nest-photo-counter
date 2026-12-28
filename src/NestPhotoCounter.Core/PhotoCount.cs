namespace NestPhotoCounter.Core;

/// <summary>
/// The species lines of one photo. It never changes: each action gives a new count, or the same object
/// if the action has no effect.
/// </summary>
public sealed class PhotoCount
{
    public const int Maximum = 9999;

    internal PhotoCount(IReadOnlyList<SpeciesLine> lines) => Lines = lines;

    public static PhotoCount Empty { get; } = new([]);

    /// <summary>The lines in the order in which the user added them.</summary>
    public IReadOnlyList<SpeciesLine> Lines { get; }

    /// <summary>Adds the line of a species if there is none.</summary>
    public PhotoCount AddLine(Species species) =>
        Find(species) is null ? new PhotoCount([.. Lines, new SpeciesLine(species)]) : this;

    public PhotoCount RemoveLine(Species species) =>
        Find(species) is { } line ? new PhotoCount([.. Lines.Where(other => other != line)]) : this;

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
            ? new PhotoCount([.. Lines.Select(other => other == line ? line.With(box, number) : other)])
            : this;
    }

    private SpeciesLine? Find(Species species) => Lines.FirstOrDefault(line => line.Species.Id == species.Id);
}
