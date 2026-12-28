using System.Diagnostics.CodeAnalysis;

namespace NestPhotoCounter.Core;

/// <summary>All actions of the screens. The screens use no other part of the app.</summary>
[SuppressMessage(
    "Performance", "CA1822:Mark members as static", Justification = "The screens get one service object.")]
public sealed class AppService
{
    // Reading the start of several files at the same time is faster on a USB stick.
    private const int FilesAtTheSameTime = 4;

    /// <summary>Gives the names of the camera folders in a photo root.</summary>
    public Task<IReadOnlyList<string>> FindCameraFoldersAsync(string photoRoot, CancellationToken cancel = default) =>
        Task.Run(() => PhotoLibrary.FindCameraFolders(photoRoot), cancel);

    /// <summary>Reads the camera times and gives the photos of a camera folder in their order.</summary>
    /// <param name="photoRoot">The folder that contains the camera folders.</param>
    /// <param name="name">The name of the camera folder.</param>
    /// <param name="progress">Gets the number of photos that are ready.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <exception cref="IOException">The disk or a folder is not there.</exception>
    /// <exception cref="UnauthorizedAccessException">The user may not read a folder or a photo.</exception>
    public Task<CameraFolder> OpenCameraFolderAsync(
        string photoRoot, string name, IProgress<int>? progress = null, CancellationToken cancel = default) =>
        Task.Run(() => OpenCameraFolder(photoRoot, name, progress, cancel), cancel);

    /// <summary>Reads the file of a photo.</summary>
    /// <exception cref="IOException">The disk or the photo is not there.</exception>
    /// <exception cref="UnauthorizedAccessException">The user may not read the photo.</exception>
    public async Task<byte[]> ReadPhotoAsync(Photo photo, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(photo);
        FileStream file = PhotoLibrary.Open(photo.File);
        await using (file.ConfigureAwait(false))
        {
            byte[] content = new byte[file.Length];
            await file.ReadExactlyAsync(content, cancel).ConfigureAwait(false);
            return content;
        }
    }

    private static async Task<CameraFolder> OpenCameraFolder(
        string photoRoot, string name, IProgress<int>? progress, CancellationToken cancel)
    {
        (List<Photo> photos, int outside) = PhotoLibrary.FindPhotos(photoRoot, name);
        Lock oneReport = new();
        int ready = 0;
        ParallelOptions options = new() { CancellationToken = cancel, MaxDegreeOfParallelism = FilesAtTheSameTime };
        await Parallel.ForEachAsync(photos, options, (photo, _) =>
        {
            using FileStream file = PhotoLibrary.Open(photo.File);
            photo.CameraTime = CameraTimeReader.Read(file);
            lock (oneReport)
            {
                progress?.Report(++ready);
            }

            return ValueTask.CompletedTask;
        }).ConfigureAwait(false);

        // The path decides with the same comparison on each system.
        return new CameraFolder(
            name,
            [
                .. photos
                    .OrderBy(photo => photo.CameraTime ?? DateTime.MaxValue)
                    .ThenBy(photo => photo.VisitFolder, StringComparer.Ordinal)
                    .ThenBy(photo => photo.Path, StringComparer.Ordinal),
            ],
            outside);
    }
}
