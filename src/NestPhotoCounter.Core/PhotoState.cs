namespace NestPhotoCounter.Core;

/// <summary>What the user knows about the birds of a photo. All states except the first are finished.</summary>
public enum PhotoState
{
    /// <summary>The user did nothing, or a species line has three empty boxes.</summary>
    NotCounted,

    /// <summary>There is one species line or more, and each line has a number.</summary>
    Counted,

    /// <summary>The user looked, and saw no bird, chick or egg.</summary>
    NoBirds,

    /// <summary>The user cannot count, for example because of fog.</summary>
    NotClear,
}
