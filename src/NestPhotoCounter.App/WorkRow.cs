using NestPhotoCounter.Core;

namespace NestPhotoCounter.App;

/// <summary>One line of the screen "My work": a camera folder, or a visit folder below it.</summary>
internal sealed class WorkRow
{
    private readonly bool _isReadable = true;

    private WorkRow(string camera, string? visit, int finished, int photos)
    {
        Camera = camera;
        Visit = visit;
        Finished = finished;
        Photos = photos;
    }

    private WorkRow(CameraWork camera)
        : this(camera.Name, visit: null, camera.Finished, camera.Photos) =>
        _isReadable = camera.IsReadable;

    public string Camera { get; }

    /// <summary>The name of the visit folder, or null for the line of the camera.</summary>
    public string? Visit { get; }

    public int Finished { get; }

    public int Photos { get; }

    public string Name => Visit ?? Camera;

    public bool IsCamera => Visit is null;

    public bool HasPhotos => Photos > 0;

    public bool IsFinished => HasPhotos && Finished == Photos;

    public string Text => !_isReadable
        ? Texts.FolderIsNotReadable
        : HasPhotos ? Texts.Finished(Finished, Photos) : Texts.FolderIsEmpty;

    /// <summary>Each camera with its visits below it.</summary>
    public static IReadOnlyList<WorkRow> Of(IEnumerable<CameraWork> work) =>
        [
            .. work.SelectMany(camera => camera.Visits
                .Select(visit => new WorkRow(camera.Name, visit.Name, visit.Finished, visit.Photos))
                .Prepend(new WorkRow(camera))),
        ];
}
