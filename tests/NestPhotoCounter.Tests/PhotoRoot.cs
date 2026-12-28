using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using NestPhotoCounter.TestPhotos;

namespace NestPhotoCounter.Tests;

/// <summary>A real folder with small photos. It has spaces and æøå in its path.</summary>
internal sealed class PhotoRoot : IDisposable
{
    private readonly DirectoryInfo _parent = Directory.CreateTempSubdirectory("nest-photo-counter-");
    private string? _closed;

    public PhotoRoot()
    {
        Folder = Path.Combine(_parent.FullName, "bilder fra øya æå");
        Directory.CreateDirectory(Folder);
    }

    public string Folder { get; }

    /// <summary>A folder for the database. It does not exist before the app makes it.</summary>
    public string DataFolder => Path.Combine(_parent.FullName, "data æå");

    /// <summary>Adds a photo. The time has the form of the EXIF standard.</summary>
    public string AddPhoto(string path, string? time = null) => Add(path, SamplePhoto.Make(path, time));

    public string Add(string path, byte[] content)
    {
        string file = Path.Combine(Folder, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, content);
        return file;
    }

    /// <summary>Takes the permission to list a folder away, or gives it back.</summary>
    public void SetClosed(string path, bool closed)
    {
        DirectoryInfo folder = new(Path.Combine(Folder, path));
        if (OperatingSystem.IsWindows())
        {
            FileSystemAccessRule rule = new(
                WindowsIdentity.GetCurrent().User!, FileSystemRights.ListDirectory, AccessControlType.Deny);
            DirectorySecurity security = folder.GetAccessControl();
            AccessControlModification change = closed ? AccessControlModification.Add : AccessControlModification.Remove;
            security.ModifyAccessRule(change, rule, out _);
            folder.SetAccessControl(security);
        }
        else
        {
            folder.UnixFileMode = closed
                ? UnixFileMode.None
                : UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
        }

        _closed = closed ? path : null;
    }

    /// <summary>The SHA-256 value of each file.</summary>
    public SortedDictionary<string, string> Fingerprints() =>
        new(
            Directory
                .EnumerateFiles(Folder, "*", SearchOption.AllDirectories)
                .ToDictionary(file => file, file => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)))),
            StringComparer.Ordinal);

    public void Dispose()
    {
        if (_closed is not null)
        {
            SetClosed(_closed, false);
        }

        _parent.Delete(recursive: true);
    }
}
