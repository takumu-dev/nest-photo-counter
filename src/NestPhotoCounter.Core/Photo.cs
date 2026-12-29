namespace NestPhotoCounter.Core;

/// <summary>One photo of a nest camera.</summary>
public sealed class Photo
{
    internal Photo(string photoRoot, string cameraFolder, string visitFolder, string path)
    {
        File = System.IO.Path.Combine(
            photoRoot, cameraFolder, visitFolder, path.Replace('/', System.IO.Path.DirectorySeparatorChar));
        PhotoRoot = photoRoot;
        CameraFolder = cameraFolder;
        VisitFolder = visitFolder;
        Path = path;
    }

    /// <summary>The folder that the user opened.</summary>
    public string PhotoRoot { get; }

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

    /// <summary>The same photo below another photo root. It has no camera time.</summary>
    public Photo InPhotoRoot(string photoRoot) => new(photoRoot, CameraFolder, VisitFolder, Path);

    /// <summary>True for the same file, also after the user opened the camera folder again.</summary>
    public bool IsSameAs(Photo? other) => other?.File == File;
}
