using System.Security.Cryptography;
using NestPhotoCounter.TestPhotos;

namespace NestPhotoCounter.Tests;

/// <summary>A real folder with small photos. It has spaces and æøå in its path.</summary>
internal sealed class PhotoRoot : IDisposable
{
    private readonly DirectoryInfo _parent = Directory.CreateTempSubdirectory("nest-photo-counter-");

    public PhotoRoot()
    {
        Folder = Path.Combine(_parent.FullName, "bilder fra øya æå");
        Directory.CreateDirectory(Folder);
    }

    public string Folder { get; }

    /// <summary>Adds a photo. The time has the form of the EXIF standard.</summary>
    public string AddPhoto(string path, string? time = null) => Add(path, SamplePhoto.Make(path, time));

    public string Add(string path, byte[] content)
    {
        string file = Path.Combine(Folder, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, content);
        return file;
    }

    /// <summary>The SHA-256 value of each file.</summary>
    public SortedDictionary<string, string> Fingerprints() =>
        new(
            Directory
                .EnumerateFiles(Folder, "*", SearchOption.AllDirectories)
                .ToDictionary(file => file, file => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)))),
            StringComparer.Ordinal);

    public void Dispose() => _parent.Delete(recursive: true);
}
