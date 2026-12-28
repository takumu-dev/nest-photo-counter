using System.ComponentModel;
using System.Globalization;
using Avalonia.Media.Imaging;
using NestPhotoCounter.Core;

namespace NestPhotoCounter.App;

/// <summary>What the main window shows. All members are for the screen thread.</summary>
internal sealed class MainViewModel(AppService service) : INotifyPropertyChanged, IDisposable
{
    private CancellationTokenSource _work = new();
    private CameraFolder? _folder;
    private int _index;
    private bool _busy;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string? PhotoRoot { get; private set; }

    public IReadOnlyList<string> CameraFolders { get; private set; } = [];

    public bool HasPhotos => Photo is not null;

    public Photo? Photo { get; private set; }

    public string? CameraTime => Photo is null
        ? null
        : Photo.CameraTime?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) ?? Texts.NoCameraTime;

    public string? Position => Photo is null ? null : Texts.Position(_index + 1, _folder!.Photos.Count);

    public string? Notice => _folder is { OutsideVisitFolders: > 0 and int count }
        ? Texts.OutsideVisitFolders(count)
        : null;

    public string? Message { get; private set; } = Texts.Start;

    public Bitmap? Picture { get; private set; }

    public async Task OpenPhotoRootAsync(string path)
    {
        CancellationToken stop = StartWork();
        PhotoRoot = path;
        CameraFolders = [];
        _folder = null;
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

    public async Task OpenCameraFolderAsync(string name)
    {
        CancellationToken stop = StartWork();
        _folder = null;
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
                return;
            }

            _folder = folder;
            if (folder.Photos.Count == 0)
            {
                Show(null, Texts.NoPhotos);
                return;
            }

            await ShowPhotoAsync(0, stop);
        }
        catch (Exception error) when (IsExpected(error))
        {
            ShowError(error, stop);
        }
    }

    /// <summary>Goes some photos forward or back. Before the last photo is visible, it does nothing.</summary>
    public async Task MoveAsync(int step)
    {
        int index = _index + step;
        if (_busy || Photo is null || index < 0 || index >= _folder!.Photos.Count)
        {
            return;
        }

        _busy = true;
        await ShowPhotoAsync(index, _work.Token);
    }

    public void Dispose()
    {
        _work.Cancel();
        _work.Dispose();
        Picture?.Dispose();
    }

    private static bool IsExpected(Exception error) =>
        error is IOException or UnauthorizedAccessException or OperationCanceledException;

    private CancellationToken StartWork()
    {
        _work.Cancel();
        _work.Dispose();
        _work = new CancellationTokenSource();
        _busy = true;
        return _work.Token;
    }

    // The folders, the name and the picture change together, so that the texts are always those of the
    // visible photo.
    private async Task ShowPhotoAsync(int index, CancellationToken stop)
    {
        Photo photo = _folder!.Photos[index];
        Bitmap? picture = null;
        string? message = null;
        try
        {
            byte[] content = await service.ReadPhotoAsync(photo, stop);
            picture = await Task.Run(() => Decode(content), stop);
            message = picture is null ? Texts.Damaged : null;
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
        _busy = false;
        Show(photo, message, picture);
    }

    private static Bitmap? Decode(byte[] content)
    {
        try
        {
            using MemoryStream stream = new(content);
            return new Bitmap(stream);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private void ShowError(Exception error, CancellationToken stop)
    {
        if (!stop.IsCancellationRequested)
        {
            Show(null, Texts.CannotRead(error.Message));
        }
    }

    private void Show(Photo? photo, string? message, Bitmap? picture = null)
    {
        Bitmap? old = Picture;
        Photo = photo;
        Message = message;
        Picture = picture;
        // An empty name tells the window to read all properties again.
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
        old?.Dispose();
    }
}
