namespace NestPhotoCounter.Core;

/// <summary>The progress of the observer in one camera folder.</summary>
/// <param name="Name">The name of the folder.</param>
/// <param name="Visits">The visit folders that contain photos, by name.</param>
/// <param name="OutsideVisitFolders">The number of photos that are in no visit folder. The app does not show them.</param>
/// <param name="IsReadable">False if the app cannot open the folder. It then has no visits.</param>
public sealed record CameraWork(string Name, IReadOnlyList<VisitWork> Visits, int OutsideVisitFolders = 0, bool IsReadable = true)
{
    /// <summary>The number of finished photos.</summary>
    public int Finished => Visits.Sum(visit => visit.Finished);

    /// <summary>The number of photos on the disk.</summary>
    public int Photos => Visits.Sum(visit => visit.Photos);
}

/// <summary>The progress of the observer in one visit folder.</summary>
/// <param name="Name">The name of the folder.</param>
/// <param name="Finished">The number of finished photos.</param>
/// <param name="Photos">The number of photos on the disk.</param>
public sealed record VisitWork(string Name, int Finished, int Photos);
