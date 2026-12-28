namespace NestPhotoCounter.Core;

/// <summary>One photo of a nest camera.</summary>
public sealed class Photo
{
    internal Photo(string file, string cameraFolder, string visitFolder, string path)
    {
        File = file;
        CameraFolder = cameraFolder;
        VisitFolder = visitFolder;
        Path = path;
    }

    /// <summary>The name of the folder directly below the photo root.</summary>
    public string CameraFolder { get; }

    /// <summary>The name of the folder directly below the camera folder.</summary>
    public string VisitFolder { get; }

    /// <summary>The path below the visit folder, with "/" on each system.</summary>
    public string Path { get; }

    /// <summary>The time from the camera without a time zone, or null if the photo has none.</summary>
    public DateTime? CameraTime { get; internal set; }

    /// <summary>The full path. Only the photo library uses it, so that no other part can open a photo.</summary>
    internal string File { get; }
}
