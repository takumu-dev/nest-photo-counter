namespace NestPhotoCounter.Core;

/// <summary>The photos of one camera folder.</summary>
/// <param name="Name">The name of the folder.</param>
/// <param name="Photos">The photos of all visit folders: by camera time, then by path.</param>
/// <param name="OutsideVisitFolders">The number of photos that are in no visit folder.</param>
/// <param name="UnreadablePhotos">The number of photos without a time because the app cannot read them.</param>
public sealed record CameraFolder(
    string Name,
    IReadOnlyList<Photo> Photos,
    int OutsideVisitFolders,
    int UnreadablePhotos
);
