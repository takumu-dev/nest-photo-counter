namespace NestPhotoCounter.Core;

/// <summary>One species in one photo. An empty box (null) is not counted, and 0 means "none seen".</summary>
public sealed record SpeciesLine(Species Species, int? Adults = null, int? Chicks = null, int? Eggs = null)
{
    /// <summary>True when the user counted nothing in this line.</summary>
    public bool IsEmpty => this is { Adults: null, Chicks: null, Eggs: null };

    public int? this[CountBox box] => box switch
    {
        CountBox.Adults => Adults,
        CountBox.Chicks => Chicks,
        CountBox.Eggs => Eggs,
        _ => throw new ArgumentOutOfRangeException(nameof(box)),
    };

    internal SpeciesLine With(CountBox box, int? number) => box switch
    {
        CountBox.Adults => this with { Adults = number },
        CountBox.Chicks => this with { Chicks = number },
        CountBox.Eggs => this with { Eggs = number },
        _ => throw new ArgumentOutOfRangeException(nameof(box)),
    };
}
