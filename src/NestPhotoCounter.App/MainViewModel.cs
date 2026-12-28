using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using NestPhotoCounter.Core;
using SkiaSharp;

namespace NestPhotoCounter.App;

/// <summary>What the main window shows. All members are for the screen thread.</summary>
internal sealed class MainViewModel(AppService service) : INotifyPropertyChanged, IDisposable
{
    // More than the largest cameras make. The limit protects the memory from a damaged size.
    private const long MaximumPixels = 200_000_000;

    private CancellationTokenSource _work = new();
    private CameraFolder? _folder;
    private int _index;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The species lines of the visible photo.</summary>
    public CountViewModel Count { get; } = new(service);

    /// <summary>True when the app can save counts. Without this, the user cannot open photos.</summary>
    public bool IsReady { get; private set; }

    public string? PhotoRoot { get; private set; }

    public IReadOnlyList<string> CameraFolders { get; private set; } = [];

    /// <summary>True until the next photo is visible. A key then has no effect.</summary>
    public bool IsBusy
    {
        get => Count.IsLocked;
        private set => Count.IsLocked = value;
    }

    public bool HasPhotos => Photo is not null;

    public Photo? Photo { get; private set; }

    public string? CameraTime => Photo is null
        ? null
        : Photo.CameraTime?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) ?? Texts.NoCameraTime;

    public string? Position => Photo is null ? null : Texts.Position(_index + 1, _folder!.Photos.Count);

    public string? Notice { get; private set; }

    public string? Message { get; private set; } = Texts.OpeningDatabase;

    public Bitmap? Picture { get; private set; }

    /// <summary>Opens the saved counts. Call this one time, before all other actions.</summary>
    public async Task StartAsync()
    {
        string message;
        try
        {
            DatabaseState state = await service.OpenDatabaseAsync();
            IsReady = state == DatabaseState.Ready;
            message = state switch
            {
                DatabaseState.InUse => Texts.InUse,
                DatabaseState.Newer => Texts.NewerDatabase,
                DatabaseState.NoSafeMode => Texts.NoSafeMode(service.DataFolder),
                _ => Texts.Start,
            };
        }
        catch (Exception error) when (IsExpected(error))
        {
            message = Texts.CannotOpenDatabase(service.DataFolder, error.Message);
        }

        Show(null, message);
    }

    /// <summary>Opens a photo root, if the app can save counts and the last change is saved.</summary>
    public async Task OpenPhotoRootAsync(string path)
    {
        if (!IsReady || !await LeavePhotoAsync())
        {
            return;
        }

        CancellationToken stop = StartWork();
        PhotoRoot = path;
        CameraFolders = [];
        Show(null, message: null);
        try
        {
            IReadOnlyList<string> folders = await service.FindCameraFoldersAsync(path, stop);
            if (!stop.IsCancellationRequested)
            {
                CameraFolders = folders;
                Show(null, message: folders.Count == 0 ? Texts.NoCameraFolders : Texts.SelectCamera);
            }
        }
        catch (Exception error) when (IsExpected(error))
        {
            ShowError(error, stop);
        }
    }

    /// <summary>Opens a camera folder. It gives false if the user must try again.</summary>
    public async Task<bool> OpenCameraFolderAsync(string name)
    {
        if (!await LeavePhotoAsync())
        {
            return false;
        }

        CancellationToken stop = StartWork();
        Show(null, message: null);
        Progress<int> progress = new(count =>
        {
            // A last report can come after the photo is already visible.
            if (!stop.IsCancellationRequested && _folder is null)
            {
                Show(null, Texts.Reading(count));
            }
        });
        try
        {
            CameraFolder folder = await service.OpenCameraFolderAsync(PhotoRoot!, name, progress, stop);
            if (stop.IsCancellationRequested)
            {
                return true;
            }

            _folder = folder;
            Notice = NoticeOf(folder);
            if (folder.Photos.Count == 0)
            {
                Show(null, Texts.NoPhotos);
                return true;
            }

            await ShowPhotoAsync(0, stop);
            return true;
        }
        catch (Exception error) when (IsExpected(error))
        {
            ShowError(error, stop);
            return stop.IsCancellationRequested;
        }
    }

    /// <summary>Goes some photos forward or back. Before the last photo is visible, it does nothing.</summary>
    public async Task MoveAsync(int step)
    {
        int index = _index + step;
        if (IsBusy || Photo is null || index < 0 || index >= _folder!.Photos.Count)
        {
            return;
        }

        CancellationToken stop = _work.Token;
        if (await LeavePhotoAsync() && !stop.IsCancellationRequested)
        {
            await ShowPhotoAsync(index, stop);
        }
    }

    public void Dispose()
    {
        _work.Cancel();
        _work.Dispose();
        Picture?.Dispose();
        service.Dispose();
    }

    private static bool IsExpected(Exception error) =>
        error is IOException or UnauthorizedAccessException or OperationCanceledException;

    // The photo with a change that is not saved stays on the screen.
    private async Task<bool> LeavePhotoAsync()
    {
        IsBusy = true;
        bool isSaved = await Count.FinishSavingAsync();
        if (!isSaved)
        {
            IsBusy = false;
        }

        return isSaved;
    }

    private CancellationToken StartWork()
    {
        _work.Cancel();
        _work.Dispose();
        _work = new CancellationTokenSource();
        IsBusy = true;
        _folder = null;
        Notice = null;
        return _work.Token;
    }

    // The folders, the name and the picture change together, so that the texts are always those of the
    // visible photo.
    private async Task ShowPhotoAsync(int index, CancellationToken stop)
    {
        Photo photo = _folder!.Photos[index];
        PhotoCount count;
        try
        {
            count = await service.ReadCountAsync(photo);
        }
        catch (Exception error) when (
            stop.IsCancellationRequested && (error is InvalidOperationException || IsExpected(error)))
        {
            // The window is closed, and the database too. Or the user opened another folder.
            return;
        }
        catch (Exception error) when (IsExpected(error))
        {
            // Without the saved count, a new count could replace it.
            Show(null, Texts.CannotReadCounts(error.Message));
            return;
        }

        Bitmap? picture = null;
        string? message = null;
        try
        {
            byte[] content = await service.ReadPhotoAsync(photo, stop);
            (picture, message) = await Task.Run(() => Decode(content), stop);
        }
        catch (Exception error) when (IsExpected(error))
        {
            message = Texts.CannotRead(error.Message);
        }

        if (stop.IsCancellationRequested)
        {
            picture?.Dispose();
            return;
        }

        _index = index;
        Show(photo, message, picture, count);
        IsBusy = false;
    }

    private static string? NoticeOf(CameraFolder folder)
    {
        List<string> notices = [];
        if (folder.OutsideVisitFolders > 0)
        {
            notices.Add(Texts.OutsideVisitFolders(folder.OutsideVisitFolders));
        }

        if (folder.UnreadablePhotos > 0)
        {
            notices.Add(Texts.UnreadablePhotos(folder.UnreadablePhotos));
        }

        return notices.Count > 0 ? string.Join("\n\n", notices) : null;
    }

    // The class Bitmap of Avalonia can also read a photo, but it does not tell when a part is missing.
    private static (Bitmap? Picture, string? Message) Decode(byte[] content)
    {
        using MemoryStream stream = new(content);
        using SKCodec? codec = SKCodec.Create(stream, out SKCodecResult result);
        if (result != SKCodecResult.Success || (long)codec.Info.Width * codec.Info.Height > MaximumPixels)
        {
            return (null, Texts.Damaged);
        }

        SKImageInfo form = new(codec.Info.Width, codec.Info.Height, SKColorType.Bgra8888, SKAlphaType.Opaque);
        WriteableBitmap picture = new(
            new PixelSize(form.Width, form.Height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
        using (ILockedFramebuffer pixels = picture.Lock())
        {
            result = codec.GetPixels(form, pixels.Address, pixels.RowBytes, SKCodecOptions.Default);
        }

        switch (result)
        {
            case SKCodecResult.Success:
                return (picture, null);
            case SKCodecResult.IncompleteInput:
                return (picture, Texts.Incomplete);
            default:
                picture.Dispose();
                return (null, Texts.Damaged);
        }
    }

    private void ShowError(Exception error, CancellationToken stop)
    {
        if (!stop.IsCancellationRequested)
        {
            Show(null, Texts.CannotRead(error.Message));
        }
    }

    private void Show(Photo? photo, string? message, Bitmap? picture = null, PhotoCount? count = null)
    {
        Bitmap? old = Picture;
        Photo = photo;
        Message = message;
        Picture = picture;
        Count.Show(photo, count ?? PhotoCount.Empty, canCount: picture is not null);
        // An empty name tells the window to read all properties again.
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
        old?.Dispose();
    }
}
