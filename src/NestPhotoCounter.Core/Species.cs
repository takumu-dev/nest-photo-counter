namespace NestPhotoCounter.Core;

/// <summary>A species that the user can count.</summary>
/// <param name="Id">A random number. A count keeps it when the name or the key changes.</param>
/// <param name="Name">The name that the screens show.</param>
/// <param name="Key">The key that selects the species: a digit from 1 to 9, or a capital letter.</param>
public sealed record Species(Guid Id, string Name, char Key);
