namespace NestPhotoCounter.Core;

/// <summary>Finds and reads the photos. It opens files only for reading.</summary>
internal static class PhotoLibrary
{
    /// <summary>A larger file is not a photo of a camera. The limit protects the memory.</summary>
    public const int MaximumBytes = 200 * 1000 * 1000;

    private const FileAttributes Hidden = FileAttributes.Hidden | FileAttributes.System;

    // Windows hides these folders of a disk, but Linux shows them.
    private static readonly string[] _foldersOfWindows = ["$RECYCLE.BIN", "System Volume Information"];

    // A folder that the user may not open is an error. If it were not, photos could be missing
    // without a message.
    private static readonly EnumerationOptions _visible = new()
    {
        AttributesToSkip = Hidden,
        IgnoreInaccessible = false,
    };

    public static IReadOnlyList<string> FindCameraFolders(string photoRoot) =>
        [
            .. VisibleFolders(photoRoot)
                .Select(NameOf)
                .Except(_foldersOfWindows)
                .Order(StringComparer.OrdinalIgnoreCase),
        ];

    /// <summary>Finds the photos of a camera folder. It does not open them.</summary>
    public static (List<Photo> Photos, int OutsideVisitFolders) FindPhotos(string photoRoot, string cameraFolder)
    {
        string folder = Path.Combine(photoRoot, cameraFolder);
        List<Photo> photos =
        [
            .. from visit in VisibleFolders(folder)
            from file in PhotoFiles(visit)
            select new Photo(photoRoot, cameraFolder, NameOf(visit), PathBelow(visit, file)),
        ];
        return (photos, VisiblePhotoFiles(folder).Count());
    }

    /// <summary>Reads the camera time. It gives false if the app cannot read this one photo.</summary>
    /// <exception cref="IOException">The disk is not there.</exception>
    public static bool TryReadCameraTime(Photo photo)
    {
        try
        {
            using FileStream file = Open(photo);
            photo.CameraTime = CameraTimeReader.Read(file);
            return true;
        }
        catch (Exception error) when (
            error is IOException or UnauthorizedAccessException
            && Directory.Exists(Path.GetDirectoryName(photo.File)))
        {
            return false;
        }
    }

    public static bool IsThere(Photo photo) => File.Exists(photo.File);

    public static bool IsFolderThere(string folder) => Directory.Exists(folder);

    public static byte[] Read(Photo photo)
    {
        using FileStream file = Open(photo);
        if (file.Length > MaximumBytes)
        {
            throw new IOException($"The file is larger than {MaximumBytes / 1000 / 1000} MB.");
        }

        byte[] content = new byte[file.Length];
        file.ReadExactly(content);
        return content;
    }

    // Another program can have the photo open at the same time.
    private static FileStream Open(Photo photo) =>
        new(photo.File, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    private static IEnumerable<string> PhotoFiles(string folder) =>
        VisiblePhotoFiles(folder).Concat(VisibleFolders(folder).SelectMany(PhotoFiles));

    private static IEnumerable<string> VisiblePhotoFiles(string folder) =>
        Directory.EnumerateFiles(folder, "*", _visible).Where(file => !HasHiddenName(file) && IsJpeg(file));

    private static IEnumerable<string> VisibleFolders(string folder) =>
        Directory.EnumerateDirectories(folder, "*", _visible).Where(path => !HasHiddenName(path));

    // Other systems hide a file with a "." at the start of its name. On a USB stick, Windows also
    // sees these files.
    private static bool HasHiddenName(string path) => NameOf(path).StartsWith('.');

    private static bool IsJpeg(string file) =>
        Path.GetExtension(file).ToUpperInvariant() is ".JPG" or ".JPEG";

    private static string NameOf(string path) => Path.GetFileName(path);

    private static string PathBelow(string folder, string file) =>
        Path.GetRelativePath(folder, file).Replace(Path.DirectorySeparatorChar, '/');
}
