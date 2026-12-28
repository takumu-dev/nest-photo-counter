using System.Diagnostics.CodeAnalysis;

namespace NestPhotoCounter.Core;

/// <summary>All actions of the screens. The screens use no other part of the app.</summary>
[SuppressMessage(
    "Performance", "CA1822:Mark members as static", Justification = "The screens get one service object.")]
public sealed class AppService : IDisposable
{
    // Reading the start of several files at the same time is faster on a USB stick.
    private const int FilesAtTheSameTime = 4;

    private readonly CountStore _store;

    /// <summary>Makes the service. It does not open the database.</summary>
    /// <param name="dataFolder">The folder of the database.</param>
    public AppService(string dataFolder)
        : this(dataFolder, TimeProvider.System, Migrations.All)
    {
    }

    internal AppService(string dataFolder, TimeProvider clock, IReadOnlyList<string> migrations) =>
        _store = new CountStore(dataFolder, clock, migrations);

    /// <summary>
    /// The folder of this app in the user data folder. A new version of the app thus finds the counts
    /// again.
    /// </summary>
    public static string DefaultDataFolder { get; } = Path.Combine(
        // Without the option, Linux gives an empty text if the folder does not exist yet.
        Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "nest-photo-counter");

    /// <summary>The folder of the database.</summary>
    public string DataFolder => _store.Folder;

    public Observer Observer { get; } = SampleSeason.Observer;

    public IReadOnlyList<Species> Species { get; } = SampleSeason.Species;

    internal CountStore Store => _store;

    /// <summary>Opens the database, and makes it if there is none. Call this one time.</summary>
    /// <exception cref="IOException">The app cannot use the database.</exception>
    /// <exception cref="UnauthorizedAccessException">The user may not use the folder.</exception>
    public Task<DatabaseState> OpenDatabaseAsync() => Task.Run(_store.Open);

    /// <summary>Gives the count of the observer for a photo.</summary>
    /// <exception cref="IOException">The app cannot read the database.</exception>
    public Task<PhotoCount> ReadCountAsync(Photo photo) => Task.Run(() => _store.Read(photo, Observer, Species));

    /// <summary>Saves the count of the observer for a photo. It is on the disk when the task is complete.</summary>
    /// <exception cref="IOException">The app cannot save, for example because the disk is full.</exception>
    public Task SaveCountAsync(Photo photo, PhotoCount count) =>
        Task.Run(() => _store.Save(photo, Observer, count));

    /// <summary>Gives the photos of a camera folder that the observer finished.</summary>
    /// <exception cref="IOException">The app cannot read the database.</exception>
    public Task<IReadOnlySet<Photo>> FindFinishedPhotosAsync(CameraFolder folder) =>
        Task.Run<IReadOnlySet<Photo>>(() =>
        {
            HashSet<(string VisitFolder, string Path)> finished = _store.FindFinished(folder.Name, Observer);
            return folder.Photos.Where(photo => finished.Contains((photo.VisitFolder, photo.Path))).ToHashSet();
        });

    public void Dispose() => _store.Dispose();

    /// <summary>Gives the names of the camera folders in a photo root.</summary>
    public Task<IReadOnlyList<string>> FindCameraFoldersAsync(string photoRoot, CancellationToken cancel = default) =>
        Task.Run(() => PhotoLibrary.FindCameraFolders(photoRoot), cancel);

    /// <summary>Reads the camera times and gives the photos of a camera folder in their order.</summary>
    /// <param name="photoRoot">The folder that contains the camera folders.</param>
    /// <param name="name">The name of the camera folder.</param>
    /// <param name="progress">Gets the number of photos that are ready.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <exception cref="IOException">The disk or a folder is not there.</exception>
    /// <exception cref="UnauthorizedAccessException">The user may not open a folder.</exception>
    public Task<CameraFolder> OpenCameraFolderAsync(
        string photoRoot, string name, IProgress<int>? progress = null, CancellationToken cancel = default) =>
        Task.Run(() => OpenCameraFolder(photoRoot, name, progress, cancel), cancel);

    /// <summary>Reads the file of a photo.</summary>
    /// <exception cref="IOException">The disk or the photo is not there, or the file is too large.</exception>
    /// <exception cref="UnauthorizedAccessException">The user may not read the photo.</exception>
    public Task<byte[]> ReadPhotoAsync(Photo photo, CancellationToken cancel = default) =>
        Task.Run(() => PhotoLibrary.Read(photo), cancel);

    /// <summary>
    /// Tells if the file of a photo is on the disk. This is the difference between a damaged photo and a
    /// disk that is gone.
    /// </summary>
    public Task<bool> IsPhotoThereAsync(Photo photo) => Task.Run(() => PhotoLibrary.IsThere(photo));

    private static async Task<CameraFolder> OpenCameraFolder(
        string photoRoot, string name, IProgress<int>? progress, CancellationToken cancel)
    {
        (List<Photo> photos, int outside) = PhotoLibrary.FindPhotos(photoRoot, name);
        Lock oneReport = new();
        int ready = 0;
        int unreadable = 0;
        ParallelOptions options = new() { CancellationToken = cancel, MaxDegreeOfParallelism = FilesAtTheSameTime };
        await Parallel.ForEachAsync(photos, options, (photo, _) =>
        {
            bool isReadable = PhotoLibrary.TryReadCameraTime(photo);
            lock (oneReport)
            {
                unreadable += isReadable ? 0 : 1;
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
            outside,
            unreadable);
    }
}
