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

    private static readonly TimeSpan _betweenLooksAtDisk = TimeSpan.FromSeconds(1);

    private CancellationTokenSource _loading = new();
    private CancellationTokenSource _wait = new();

    // The photo that shows when its disk is back.
    private Photo? _waitsFor;
    private Photo? _lastVisible;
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

    /// <summary>The lines of the screen "My work", or null when another screen shows.</summary>
    public IReadOnlyList<WorkRow>? Work { get; private set; }

    /// <summary>The line of "My work" where the keyboard starts.</summary>
    public WorkRow? FirstRow { get; private set; }

    public string? AllWork { get; private set; }

    /// <summary>
    /// The photo from before the start of the app, or null. While it is there, the app waits for the user to
    /// confirm their name.
    /// </summary>
    public Photo? LastPhoto { get; private set; }

    public string? LastPhotoText =>
        LastPhoto is { } last ? $"{last.CameraFolder} / {last.VisitFolder} / {last.Path}" : null;

    public Bitmap? Picture { get; private set; }

    /// <summary>Opens the saved counts. Call this one time, before all other actions.</summary>
    public async Task StartAsync()
    {
        string? message;
        Photo? last = null;
        try
        {
            DatabaseState state = await service.OpenDatabaseAsync();
            if (state == DatabaseState.Ready)
            {
                last = await service.ReadLastPhotoAsync();
                IsReady = true;
            }

            message = state switch
            {
                DatabaseState.InUse => Texts.InUse,
                DatabaseState.Newer => Texts.NewerDatabase,
                DatabaseState.NoSafeMode => Texts.NoSafeMode(service.DataFolder),
                _ => last is null ? Texts.Start : null,
            };
        }
        catch (Exception error) when (IsExpected(error))
        {
            message = Texts.CannotOpenDatabase(service.DataFolder, error.Message);
        }

        Notice = CopyNotice;
        Show(null, message, last: last);
    }

    /// <summary>The user confirmed the name. The app opens the last photo from before the start.</summary>
    public async Task ContinueAsync()
    {
        if (LastPhoto is { } last)
        {
            await ShowAgainAsync(last, Texts.LastPhotoIsGone);
        }
    }

    /// <summary>
    /// Opens a photo root with the screen "My work", if the app can save counts and the last change is saved.
    /// </summary>
    public async Task OpenPhotoRootAsync(string path)
    {
        // The same disk can come back with another letter. The app then continues at the same photo.
        if ((_waitsFor ?? _lastVisible) is { } last
            && !await service.IsFolderThereAsync(last.PhotoRoot)
            && last.InPhotoRoot(path) is var photo
            && await service.IsPhotoThereAsync(photo))
        {
            await ShowAgainAsync(photo, Texts.LastPhotoIsGone);
        }
        else if (IsReady)
        {
            await OpenWorkAsync(path);
        }
    }

    /// <summary>Shows the cameras and the visits of the open photo root with their progress.</summary>
    public async Task ShowWorkAsync()
    {
        if (PhotoRoot is not null)
        {
            await OpenWorkAsync(PhotoRoot);
        }
    }

    /// <summary>
    /// Opens a camera folder, or one visit of it, at the first photo that is not finished, or at another
    /// photo. It gives false if the user must try again.
    /// </summary>
    public async Task<bool> OpenCameraFolderAsync(
        string name, string? visit = null, Photo? start = null, string? goneHint = null)
    {
        if (!await LeavePhotoAsync())
        {
            return false;
        }

        CancellationToken stop = StartLoading();
        Show(null, message: null);
        Progress<int> progress = new(count =>
        {
            // A last report can come after the photo is already visible.
            if (!stop.IsCancellationRequested && _folder is null)
            {
                Show(null, Texts.Reading(count));
            }
        });
        CameraFolder folder;
        try
        {
            folder = await service.OpenCameraFolderAsync(PhotoRoot!, name, progress, stop);
        }
        catch (Exception error) when (IsExpected(error))
        {
            await ShowErrorAsync(
                error, name, start, () => OpenCameraFolderAsync(name, visit, start, goneHint), stop);
            return stop.IsCancellationRequested;
        }

        if (stop.IsCancellationRequested)
        {
            return true;
        }

        _folder = folder;
        Notice = NoticeOf(folder.OutsideVisitFolders, folder.UnreadablePhotos);
        int index = start is null ? -1 : IndexOf(start);
        string? hint = null;
        if (start is not null && index < 0)
        {
            // The disk is there, but not the photo. Its changes must not block those before them.
            Count.Forget(start);
            hint = goneHint;
        }

        if (folder.Photos.Count == 0)
        {
            Show(null, Texts.NoPhotos);
            return true;
        }

        if (index < 0)
        {
            try
            {
                // The user can open another folder during this wait.
                (index, string? finishedHint) = FirstNotFinished(
                    folder.Photos, await service.FindFinishedPhotosAsync(folder), visit);
                hint ??= finishedHint;
            }
            catch (Exception error) when (IsExpected(error) || IsClosed(error, stop))
            {
                if (!stop.IsCancellationRequested)
                {
                    Show(null, Texts.CannotReadCounts(error.Message));
                }

                return stop.IsCancellationRequested;
            }
        }

        if (!stop.IsCancellationRequested)
        {
            await ShowPhotoAsync(index, stop, hint);
        }

        return true;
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

        // The disk can have another letter since this change.
        Photo here = changed.InPhotoRoot(PhotoRoot!);
        if (here.IsSameAs(Photo))
        {
            Count.Hint = null;
        }
        else
        {
            bool isHere = await service.IsPhotoThereAsync(here);
            // The user can do something else during this wait.
            if (IsBusy || !changed.IsSameAs(Count.LastChanged))
            {
                return;
            }

            here = isHere ? here : changed;
            await ShowAgainAsync(here, Texts.UndoPhotoIsGone);
        }

        // The user sees each change. If the photo cannot show because its disk is gone, they can undo later.
        if (!IsBusy && here.IsSameAs(Photo) && Count.CanMark && changed.IsSameAs(Count.LastChanged))
        {
            Count.Undo();
        }
    }

    public void Dispose()
    {
        _loading.Cancel();
        _loading.Dispose();
        _wait.Cancel();
        _wait.Dispose();
        Picture?.Dispose();
        service.Dispose();
    }

    private static bool IsExpected(Exception error) =>
        error is IOException or UnauthorizedAccessException or OperationCanceledException;

    // The user closed the window, and this also closed the database.
    private static bool IsClosed(Exception error, CancellationToken stop) =>
        stop.IsCancellationRequested && error is InvalidOperationException;

    /// <summary>
    /// The place of the first photo that is not finished. If all are finished, it is the first photo, with a
    /// message.
    /// </summary>
    private static (int Index, string? Hint) FirstNotFinished(
        IReadOnlyList<Photo> all, IReadOnlySet<Photo> finished, string? visit)
    {
        (int Index, Photo Item)[] photos =
            [.. all.Index().Where(photo => visit is null || photo.Item.VisitFolder == visit)];
        foreach ((int index, Photo photo) in photos)
        {
            if (!finished.Contains(photo))
            {
                return (index, null);
            }
        }

        // Without a photo, the visit folder is gone since the user saw "My work".
        return photos.Length == 0
            ? (0, Texts.VisitIsGone)
            : (photos[0].Index, visit is null ? Texts.AllAreFinished : Texts.VisitIsFinished);
    }

    /// <summary>The place of a photo in the open camera folder, or -1.</summary>
    private int IndexOf(Photo photo)
    {
        IReadOnlyList<Photo> photos = _folder?.Photos ?? [];
        return Enumerable.Range(0, photos.Count).FirstOrDefault(index => photo.IsSameAs(photos[index]), -1);
    }

    private async Task OpenWorkAsync(string path)
    {
        if (!await LeavePhotoAsync())
        {
            return;
        }

        Photo? from = Photo;
        CancellationToken stop = StartLoading();
        if (!await OpenFoldersAsync(path, waitsFor: null, () => OpenWorkAsync(path), stop))
        {
            return;
        }

        Show(null, Texts.FindingPhotos);
        try
        {
            IReadOnlyList<CameraWork> cameras = await service.FindWorkAsync(path, stop);
            if (!stop.IsCancellationRequested)
            {
                IReadOnlyList<WorkRow> work = WorkRow.Of(cameras);
                FirstRow = work.FirstOrDefault(row => row.Camera == from?.CameraFolder && row.Visit == from.VisitFolder)
                    ?? work.FirstOrDefault(row => row.HasPhotos && !row.IsFinished)
                    ?? work[0];
                AllWork = Texts.Finished(
                    cameras.Sum(camera => camera.Finished), cameras.Sum(camera => camera.Photos));
                Notice = NoticeOf(cameras.Sum(camera => camera.OutsideVisitFolders), unreadablePhotos: 0);
                Show(null, message: null, work: work);
            }
        }
        catch (Exception error) when (IsExpected(error) || IsClosed(error, stop))
        {
            if (!stop.IsCancellationRequested && await service.IsFolderThereAsync(path))
            {
                // The app finds the photos, so this is an error of the database.
                Show(null, Texts.CannotReadCounts(error.Message));
                return;
            }

            await ShowErrorAsync(error, "", waitsFor: null, () => OpenWorkAsync(path), stop);
        }
    }

    // Finds the camera folders of a photo root. It gives false if there are none, or after an error.
    private async Task<bool> OpenFoldersAsync(string path, Photo? waitsFor, Func<Task> again, CancellationToken stop)
    {
        PhotoRoot = path;
        CameraFolders = [];
        Show(null, message: null);
        try
        {
            IReadOnlyList<string> folders = await service.FindCameraFoldersAsync(path, stop);
            if (stop.IsCancellationRequested)
            {
                return false;
            }

            CameraFolders = folders;
            Show(null, message: folders.Count == 0 ? Texts.NoCameraFolders : null);
            return folders.Count > 0;
        }
        catch (Exception error) when (IsExpected(error))
        {
            await ShowErrorAsync(error, "", waitsFor, again, stop);
            return false;
        }
    }

    // Shows a photo of the open camera folder, of another one, or of another photo root.
    private async Task ShowAgainAsync(Photo photo, string goneHint)
    {
        if (IndexOf(photo) is >= 0 and int index)
        {
            await GoToAsync(index);
            return;
        }

        if (PhotoRoot != photo.PhotoRoot || CameraFolders.Count == 0)
        {
            if (!await LeavePhotoAsync()
                || !await OpenFoldersAsync(
                    photo.PhotoRoot, photo, () => ShowAgainAsync(photo, goneHint), StartLoading()))
            {
                return;
            }
        }

        await OpenCameraFolderAsync(photo.CameraFolder, start: photo, goneHint: goneHint);
    }

    private async Task GoToAsync(int index)
    {
        StopWaiting();
        CancellationToken stop = _loading.Token;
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
        CancellationToken stop = _loading.Token;
        IsBusy = true;
        try
        {
            T result = await reading;
            return stop.IsCancellationRequested ? null : result;
        }
        catch (Exception error) when (
            IsExpected(error) || IsClosed(error, stop))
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

    private CancellationToken StartLoading()
    {
        StopWaiting();
        _loading.Cancel();
        _loading.Dispose();
        _loading = new CancellationTokenSource();
        IsBusy = true;
        _folder = null;
        Notice = CopyNotice;
        return _loading.Token;
    }

    private void StopWaiting()
    {
        _wait.Cancel();
        _wait.Dispose();
        _wait = new CancellationTokenSource();
        _waitsFor = null;
    }

    // Looks at the disk again and again. An action of the user that opens or shows something ends this.
    private async void TryAgainWhenBack(Func<Task<bool>> isBack, Func<Task> again, Photo? waitsFor)
    {
        StopWaiting();
        _waitsFor = waitsFor;
        CancellationToken stop = _wait.Token;
        do
        {
            try
            {
                await Task.Delay(_betweenLooksAtDisk, stop);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
        while (!await isBack());

        if (!stop.IsCancellationRequested)
        {
            await again();
        }
    }

    // The folders, the name and the picture change together, so that the texts are always those of the
    // visible photo.
    private async Task ShowPhotoAsync(int index, CancellationToken stop, string? hint = null)
    {
        Photo photo = _folder!.Photos[index];
        // This and the picture need their time together, and not one after the other.
        Task<string?> lastPhoto = SaveLastPhotoAsync(photo);
        PhotoCount count;
        try
        {
            count = await service.ReadCountAsync(photo);
        }
        catch (Exception error) when (
            IsClosed(error, stop) || (stop.IsCancellationRequested && IsExpected(error)))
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
            message = canMark
                ? Texts.CannotReadPhoto(error.Message)
                : await service.IsFolderThereAsync(photo.PhotoRoot)
                    ? Texts.CannotRead(error.Message)
                    : Texts.DiskIsGone(photo.PhotoRoot);
        }

        // The user sees a photo only when a restart also opens it.
        string? lastPhotoError = await lastPhoto;
        if (stop.IsCancellationRequested)
        {
            picture?.Dispose();
            return;
        }

        _index = index;
        string hints = string.Join('\n', new[] { hint, _leftNotFinished, lastPhotoError }.OfType<string>());
        _leftNotFinished = null;
        _lastVisible = photo;
        Show(photo, message, picture, count, canMark, hints.Length > 0 ? hints : null);
        IsBusy = false;
        if (!canMark)
        {
            TryAgainWhenBack(() => service.IsPhotoThereAsync(photo), () => GoToAsync(index), photo);
        }
    }

    // Gives a message if the app cannot save the photo. The user can count, so this does not stop them.
    private async Task<string?> SaveLastPhotoAsync(Photo photo)
    {
        CancellationToken stop = _loading.Token;
        try
        {
            await service.SaveLastPhotoAsync(photo);
            return null;
        }
        catch (Exception error) when (IsExpected(error) || IsClosed(error, stop))
        {
            return Texts.LastPhotoIsNotSaved(error.Message);
        }
    }

    private string? CopyNotice => service.CopyError is { } reason ? Texts.NoCopy(reason) : null;

    private string? NoticeOf(int outsideVisitFolders, int unreadablePhotos)
    {
        List<string> notices = [];
        if (CopyNotice is { } noCopy)
        {
            notices.Add(noCopy);
        }

        if (outsideVisitFolders > 0)
        {
            notices.Add(Texts.OutsideVisitFolders(outsideVisitFolders));
        }

        if (unreadablePhotos > 0)
        {
            notices.Add(Texts.UnreadablePhotos(unreadablePhotos));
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

    // Shows an error of the photo root or of a camera folder in it. If the folder is not there, the app
    // tries again when it is back.
    private async Task ShowErrorAsync(
        Exception error, string cameraFolder, Photo? waitsFor, Func<Task> again, CancellationToken stop)
    {
        string root = PhotoRoot!;
        bool isThere = await service.IsFolderThereAsync(root, cameraFolder);
        bool isDiskThere = isThere || await service.IsFolderThereAsync(root);
        if (stop.IsCancellationRequested)
        {
            return;
        }

        Show(null, isDiskThere ? Texts.CannotRead(error.Message) : Texts.DiskIsGone(root));
        if (!isThere)
        {
            TryAgainWhenBack(() => service.IsFolderThereAsync(root, cameraFolder), again, waitsFor);
        }
    }

    private void Show(
        Photo? photo,
        string? message,
        Bitmap? picture = null,
        PhotoCount? count = null,
        bool canMark = false,
        string? hint = null,
        IReadOnlyList<WorkRow>? work = null,
        Photo? last = null)
    {
        Bitmap? old = Picture;
        Work = work;
        LastPhoto = last;
        Photo = photo;
        Message = message;
        Picture = picture;
        Count.Show(photo, count ?? PhotoCount.Empty, canCount: picture is not null, canMark, hint);
        // An empty name tells the window to read all properties again.
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
        old?.Dispose();
    }
}
