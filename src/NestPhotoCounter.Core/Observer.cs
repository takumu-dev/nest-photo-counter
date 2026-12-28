namespace NestPhotoCounter.Core;

/// <summary>A person who counts.</summary>
/// <param name="Id">A random number. A count keeps it when the name changes.</param>
/// <param name="Name">The name that the screens show.</param>
public sealed record Observer(Guid Id, string Name);
