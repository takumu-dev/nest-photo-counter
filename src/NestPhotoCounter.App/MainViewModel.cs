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

    // Tells which photo the user left before it was finished. The next photo shows it, also if the user
    // first opens another folder.
    private string? _leftNotFinished;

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

    /// <summary>
    /// Opens a camera folder at its first photo, or at another one. It gives false if the user must try
    /// again.
    /// </summary>
    public async Task<bool> OpenCameraFolderAsync(string name, Photo? start = null)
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
            int index = start is null ? 0 : IndexOf(start);
            if (index < 0)
            {
                // The disk is there, but not the photo. Its changes must not block those before them.
                Count.Forget(start!);
            }

            if (folder.Photos.Count == 0)
            {
                Show(null, Texts.NoPhotos);
                return true;
            }

            await ShowPhotoAsync(Math.Max(index, 0), stop, index < 0 ? Texts.UndoPhotoIsGone : null);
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
        if (!IsBusy && Photo is not null && index >= 0 && index < _folder!.Photos.Count)
        {
            await GoToAsync(index);
        }
    }

    /// <summary>
    /// Goes to the next photo that is not finished. After the last photo, it starts at the first one.
    /// </summary>
    public async Task MoveToNotFinishedAsync()
    {
        if (IsBusy || Photo is null)
        {
            return;
        }

        IReadOnlyList<Photo> photos = _folder!.Photos;
        if (await ReadAsync(service.FindFinishedPhotosAsync(_folder)) is not { } finished)
        {
            return;
        }

        int step = Enumerable.Range(1, photos.Count - 1)
            .FirstOrDefault(one => !finished.Contains(photos[(_index + one) % photos.Count]));
        if (step == 0)
        {
            Count.Hint = Count.IsFinished ? Texts.AllAreFinished : Texts.OthersAreFinished;
            return;
        }

        await GoToAsync((_index + step) % photos.Count);
    }

    /// <summary>
    /// Marks the photo as "No birds" or "Not clear". If it has lines, the app asks first. After "No birds",
    /// the next photo shows.
    /// </summary>
    public async Task MarkAsync(PhotoState state, bool mayRemoveLines = false)
    {
        // Without a picture, nobody can say that there are no birds.
        if (IsBusy || !(state == PhotoState.NoBirds ? Count.CanCount : Count.CanMark))
        {
            return;
        }

        if (Count.HasLines && !mayRemoveLines)
        {
            Count.Question = state;
            return;
        }

        Count.Mark(state);
        if (state == PhotoState.NoBirds)
        {
            await MoveAsync(1);
        }
    }

    /// <summary>The answer to the question of <see cref="MarkAsync"/>.</summary>
    public async Task AnswerAsync(bool removeLines)
    {
        PhotoState? state = Count.Question;
        Count.Question = null;
        if (removeLines && state is not null)
        {
            await MarkAsync(state.Value, mayRemoveLines: true);
        }
    }

    /// <summary>Copies the species of the photo before, with empty boxes, if this photo has no lines.</summary>
    public async Task CopySpeciesAsync()
    {
        if (IsBusy || !Count.CanCount)
        {
            return;
        }

        if (Count.HasLines)
        {
            Count.Hint = Texts.CopyNeedsNoLines;
            return;
        }

        PhotoCount? before = _index == 0
            ? PhotoCount.Empty
            : await ReadAsync(service.ReadCountAsync(_folder!.Photos[_index - 1]));
        if (before is { Lines.Count: 0 })
        {
            Count.Hint = Texts.NothingToCopy;
        }
        else if (before is not null)
        {
            Count.CopySpecies(before);
        }
    }

    /// <summary>Undoes the last change since the start of the app, and shows its photo.</summary>
    public async Task UndoAsync()
    {
        if (IsBusy || Photo is null)
        {
            return;
        }

        if (Count.LastChanged is not { } changed)
        {
            Count.Hint = Texts.NothingToUndo;
            return;
        }

        if (changed.IsSameAs(Photo))
        {
            Count.Hint = null;
        }
        else
        {
            await ShowAgainAsync(changed);
        }

        // The user sees each change. If the photo cannot show because its disk is gone, they can undo later.
        if (!IsBusy && changed.IsSameAs(Photo) && Count.CanMark)
        {
            Count.Undo();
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

    /// <summary>The place of a photo in the open camera folder, or -1.</summary>
    private int IndexOf(Photo photo)
    {
        IReadOnlyList<Photo> photos = _folder!.Photos;
        return Enumerable.Range(0, photos.Count).FirstOrDefault(index => photo.IsSameAs(photos[index]), -1);
    }

    private async Task ShowAgainAsync(Photo photo)
    {
        if (IndexOf(photo) is >= 0 and int index)
        {
            await GoToAsync(index);
            return;
        }

        if (PhotoRoot != photo.PhotoRoot)
        {
            await OpenPhotoRootAsync(photo.PhotoRoot);
        }

        if (PhotoRoot == photo.PhotoRoot)
        {
            await OpenCameraFolderAsync(photo.CameraFolder, photo);
        }
    }

    private async Task GoToAsync(int index)
    {
        CancellationToken stop = _work.Token;
        if (await LeavePhotoAsync() && !stop.IsCancellationRequested)
        {
            await ShowPhotoAsync(index, stop);
        }
    }

    // The keys wait for the database. The result is null after an error, or if the user opened another
    // folder or closed the window.
    private async Task<T?> ReadAsync<T>(Task<T> reading)
        where T : class
    {
        CancellationToken stop = _work.Token;
        IsBusy = true;
        try
        {
            T result = await reading;
            return stop.IsCancellationRequested ? null : result;
        }
        catch (Exception error) when (
            IsExpected(error) || (stop.IsCancellationRequested && error is InvalidOperationException))
        {
            Count.Hint = Texts.CannotReadCounts(error.Message);
            return null;
        }
        finally
        {
            if (!stop.IsCancellationRequested)
            {
                IsBusy = false;
            }
        }
    }

    // The photo with a change that is not saved stays on the screen.
    private async Task<bool> LeavePhotoAsync()
    {
        IsBusy = true;
        bool isSaved = await Count.FinishSavingAsync();
        if (isSaved)
        {
            _leftNotFinished = Count.NotFinishedText ?? _leftNotFinished;
        }
        else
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
    private async Task ShowPhotoAsync(int index, CancellationToken stop, string? hint = null)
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
        bool canMark = true;
        try
        {
            byte[] content = await service.ReadPhotoAsync(photo, stop);
            (picture, message) = await Task.Run(() => Decode(content), stop);
        }
        catch (Exception error) when (IsExpected(error))
        {
            // Without its disk, the photo is possibly good.
            canMark = await service.IsPhotoThereAsync(photo);
            message = canMark ? Texts.CannotReadPhoto(error.Message) : Texts.CannotRead(error.Message);
        }

        if (stop.IsCancellationRequested)
        {
            picture?.Dispose();
            return;
        }

        _index = index;
        string hints = string.Join('\n', new[] { hint, _leftNotFinished }.OfType<string>());
        _leftNotFinished = null;
        Show(photo, message, picture, count, canMark, hints.Length > 0 ? hints : null);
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
            if (result == SKCodecResult.IncompleteInput)
            {
                // The missing part has no color. Without this, the desktop behind the window shows there.
                using SKSurface surface = SKSurface.Create(
                    form.WithAlphaType(SKAlphaType.Premul), pixels.Address, pixels.RowBytes);
                surface.Canvas.DrawColor(SKColors.Black, SKBlendMode.DstOver);
            }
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

    private void Show(
        Photo? photo,
        string? message,
        Bitmap? picture = null,
        PhotoCount? count = null,
        bool canMark = false,
        string? hint = null)
    {
        Bitmap? old = Picture;
        Photo = photo;
        Message = message;
        Picture = picture;
        Count.Show(photo, count ?? PhotoCount.Empty, canCount: picture is not null, canMark, hint);
        // An empty name tells the window to read all properties again.
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
        old?.Dispose();
    }
}
