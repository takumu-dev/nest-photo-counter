using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Microsoft.Data.Sqlite;
using NestPhotoCounter.App;
using NestPhotoCounter.Core;

namespace NestPhotoCounter.PowerFailure;

/// <summary>
/// Counts as fast as it can with the keys, in the real window, until the computer stops. It tells each change
/// to the other computer before the keys, and again when the window shows "Saved".
/// </summary>
[SuppressMessage(
    "Design", "CA1001:Types that own disposable fields should be disposable",
    Justification = "The program ends only when the computer stops.")]
[SuppressMessage("Security", "CA5394:Do not use insecure randomness", Justification = "It selects keys for a test.")]
internal sealed class FastCounter(string photoRoot, string dataFolder, int seed, bool isUnsafe)
{
    private static readonly (PhysicalKey Key, CountBox Box)[] _boxes =
        [(PhysicalKey.A, CountBox.Adults), (PhysicalKey.C, CountBox.Chicks), (PhysicalKey.E, CountBox.Eggs)];

    private static readonly PhysicalKey[] _speciesKeys =
        [PhysicalKey.Digit1, PhysicalKey.Digit2, PhysicalKey.O, PhysicalKey.S, PhysicalKey.X];

    private readonly Random _random = new(seed);
    private readonly AppService _service = new(dataFolder);
    private readonly Dictionary<string, IReadOnlyList<Photo>> _photos = [];
    private MainWindow _window = null!;
    private int _changes;

    public async Task RunAsync()
    {
        _window = new MainWindow(_service) { Width = 1366, Height = 768 };
        Tell("START");
        _window.Show();
        await _window.Started;
        if (isUnsafe)
        {
            // SQLite then does not wait for the disk. The test must find lost counts.
            Execute("PRAGMA synchronous = OFF");
        }

        await TellCountsAsync();
        TellCopies();
        if (Find<Control>("ContinueArea").IsEffectivelyVisible)
        {
            Tell($"LAST {Text("ContinuePhoto")}");
            Press(PhysicalKey.Enter);
        }
        else
        {
            await _window.OpenPhotoRootAsync(photoRoot);
            Find<ComboBox>("CameraFolders").SelectedIndex = 0;
        }

        await WaitAsync(() => Find<Image>("Picture").Source is not null);
        Tell($"SHOWS {VisiblePhoto()}");
        while (true)
        {
            await CountAsync();
            await GoToNextPhotoAsync();
        }
    }

    /// <summary>The content of a count in one line of text.</summary>
    private static string TextOf(PhotoCount count)
    {
        IEnumerable<string> lines = count.Lines.Select(
            line => $"{line.Species.Key}:{NumberOf(line.Adults)},{NumberOf(line.Chicks)},{NumberOf(line.Eggs)}");
        return $"{count.State} [{string.Join(' ', lines)}] {count.Note}";
    }

    private static string NumberOf(int? number) => number?.ToString(CultureInfo.InvariantCulture) ?? "_";

    private static void Tell(string line)
    {
        Console.Out.WriteLine(line);
        Console.Out.Flush();
    }

    // After the answer, the other computer has all lines. Without this, a change could be on the disk that it
    // does not know.
    private static void WaitForAnswer()
    {
        Tell("ASK");
        if (Console.ReadLine() is null)
        {
            throw new InvalidOperationException("The other computer is gone.");
        }
    }

    // It waits longer than a slow disk needs. A stop then shows as an error and not as a test without an end.
    private static async Task WaitAsync(Func<bool> condition)
    {
        for (int tries = 0; !condition(); tries++)
        {
            if (tries > 20_000)
            {
                throw new InvalidOperationException("The window did not change in time.");
            }

            await Task.Delay(1);
        }
    }

    private async Task TellCountsAsync()
    {
        foreach (string camera in await _service.FindCameraFoldersAsync(photoRoot))
        {
            foreach (Photo photo in await PhotosAsync(camera))
            {
                PhotoCount count = await _service.ReadCountAsync(photo);
                if (!ReferenceEquals(count, PhotoCount.Empty))
                {
                    Tell($"COUNT {NameOf(photo)}\t{TextOf(count)}");
                }
            }
        }
    }

    private void TellCopies()
    {
        string folder = _service.Store.CopyFolder;
        string[] files = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.sqlite") : [];
        int damaged = 0;
        foreach (string file in files)
        {
            using SqliteConnection copy = new($"Data Source={file};Mode=ReadOnly;Pooling=False");
            copy.Open();
            using SqliteCommand command = copy.CreateCommand();
            command.CommandText = "PRAGMA integrity_check";
            bool isGood = command.ExecuteScalar() is "ok";
            // An empty file is a good database for SQLite, but not a copy.
            command.CommandText = "PRAGMA user_version";
            damaged += isGood && command.ExecuteScalar() is long and > 0 ? 0 : 1;
        }

        Tell($"COPIES {files.Length} {damaged} {_service.CopyError}");
    }

    // Some keys directly after each other, and then a wait for "Saved".
    private async Task CountAsync()
    {
        PhotoCount count = await _service.ReadCountAsync(((MainViewModel)_window.DataContext!).Photo!);
        Species? selected = null;
        List<Action> keys = [];
        for (int number = _random.Next(1, 7); number > 0; number--)
        {
            (PhotoCount next, Action press) = SelectKey(count, ref selected);
            if (!ReferenceEquals(next, count))
            {
                Tell($"WILL {++_changes} {VisiblePhoto()}\t{TextOf(next)}");
            }

            count = next;
            keys.Add(press);
        }

        WaitForAnswer();
        keys.ForEach(press => press());
        await WaitAsync(() => Text("SaveState") != Texts.Saving);
        if (Text("SaveState") != Texts.Saved || TextOf(await ReadVisibleAsync()) != TextOf(count))
        {
            Tell($"WRONG {VisiblePhoto()}: {Text("SaveState")}");
        }

        Tell($"SAVED {_changes}");
    }

    private Task<PhotoCount> ReadVisibleAsync() =>
        _service.ReadCountAsync(((MainViewModel)_window.DataContext!).Photo!);

    private (PhotoCount Next, Action Press) SelectKey(PhotoCount count, ref Species? selected)
    {
        int choice = _random.Next(10);
        if (choice == 0 && count.Note.Length == 0)
        {
            string note = string.Create(CultureInfo.InvariantCulture, $"n{_random.Next(1000)}");
            return (count.WithNote(note), () => TypeNote(note));
        }

        if (choice == 1 && count.Lines.Count == 0)
        {
            selected = null;
            return (count.Mark(PhotoState.NotClear), () => Press(PhysicalKey.U));
        }

        if (selected is null || choice < 5)
        {
            int index = _random.Next(_speciesKeys.Length);
            Species species = selected = _service.Species[index];
            return (count.AddLine(species), () => Press(_speciesKeys[index]));
        }

        (PhysicalKey key, CountBox box) = _boxes[_random.Next(_boxes.Length)];
        return choice == 5
            ? (count.RemoveOne(selected, box), () => PressShift(key))
            : (count.AddOne(selected, box), () => Press(key));
    }

    private async Task GoToNextPhotoAsync()
    {
        IReadOnlyList<Photo> photos = await PhotosAsync(Text("CameraFolder")!);
        int number = int.Parse(Text("PhotoPosition")!.Split(' ')[0], CultureInfo.InvariantCulture);
        ComboBox cameras = Find<ComboBox>("CameraFolders");
        bool isLast = number == photos.Count;
        Photo next = isLast
            ? await FirstNotFinishedAsync((string)cameras.Items[1 - cameras.SelectedIndex]!)
            : photos[number];
        Tell($"GO {NameOf(next)}");
        WaitForAnswer();
        if (isLast)
        {
            cameras.SelectedIndex = 1 - cameras.SelectedIndex;
        }
        else
        {
            Press(PhysicalKey.ArrowRight);
        }

        await WaitAsync(() => Find<Image>("Picture").Source is not null && VisiblePhoto() == NameOf(next));
        Tell($"SHOWS {VisiblePhoto()}");
    }

    // The app reads the time of each photo. The test does this only one time, because it needs much time.
    private async Task<IReadOnlyList<Photo>> PhotosAsync(string camera)
    {
        if (!_photos.TryGetValue(camera, out IReadOnlyList<Photo>? photos))
        {
            photos = (await _service.OpenCameraFolderAsync(photoRoot, camera)).Photos;
            _photos.Add(camera, photos);
        }

        return photos;
    }

    private async Task<Photo> FirstNotFinishedAsync(string camera)
    {
        IReadOnlyList<Photo> photos = await PhotosAsync(camera);
        foreach (Photo photo in photos)
        {
            if ((await _service.ReadCountAsync(photo)).State == PhotoState.NotCounted)
            {
                return photo;
            }
        }

        return photos[0];
    }

    private static string NameOf(Photo photo) => $"{photo.CameraFolder} / {photo.VisitFolder} / {photo.Path}";

    private string VisiblePhoto() => $"{Text("CameraFolder")} / {Text("VisitFolder")} / {Text("FileName")}";

    private T Find<T>(string name)
        where T : Control =>
        _window.FindControl<T>(name) ?? throw new InvalidOperationException($"The window has no {name}.");

    private string? Text(string name) => Find<TextBlock>(name).Text;

    private void Press(PhysicalKey key) => Press(key, RawInputModifiers.None);

    private void PressShift(PhysicalKey key) => Press(key, RawInputModifiers.Shift);

    private void Press(PhysicalKey key, RawInputModifiers modifiers)
    {
        _window.KeyPressQwerty(key, modifiers);
        _window.KeyReleaseQwerty(key, modifiers);
    }

    private void TypeNote(string text)
    {
        Press(PhysicalKey.M);
        _window.KeyTextInput(text);
        Press(PhysicalKey.Enter);
    }

    private void Execute(string sql)
    {
        using SqliteCommand command = _service.Store.Connection.CreateCommand();
#pragma warning disable CA2100 // The text comes from this program and not from a user.
        command.CommandText = sql;
#pragma warning restore CA2100
        command.ExecuteNonQuery();
    }
}
