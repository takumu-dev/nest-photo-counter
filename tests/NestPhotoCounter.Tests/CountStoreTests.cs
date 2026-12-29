using Microsoft.Data.Sqlite;
using NestPhotoCounter.Core;
using Xunit;

namespace NestPhotoCounter.Tests;

/// <summary>The counts in a real database file, through the app service.</summary>
public sealed class CountStoreTests : IDisposable
{
    private const string Camera = "CAM01_SiteA";
    private readonly PhotoRoot _root = new();
    private readonly List<AppService> _services = [];

    public CountStoreTests()
    {
        _root.AddPhoto($"{Camera}/2026-06-14/IMG_0001.JPG", "2026:06:14 08:00:00");
        _root.AddPhoto($"{Camera}/2026-06-21/IMG_0001.JPG", "2026:06:21 08:00:00");
        _root.AddPhoto("CAM02_SiteB/2026-06-14/IMG_0001.JPG", "2026:06:14 08:00:00");
    }

    public void Dispose()
    {
        _services.ForEach(service => service.Dispose());
        _root.Dispose();
    }

    [Fact]
    public async Task The_counts_are_there_after_a_restart()
    {
        AppService service = await StartAsync();
        (Species first, Species second) = (service.Species[0], service.Species[1]);
        PhotoCount count = PhotoCount.Empty
            .AddLine(second)
            .AddLine(first)
            .SetNumber(second, CountBox.Adults, 2)
            .SetNumber(second, CountBox.Chicks, 0)
            .SetNumber(first, CountBox.Eggs, 9999);
        await service.SaveCountAsync(await PhotoAsync(service), count);
        service.Dispose();

        AppService next = await StartAsync();

        // The order, the empty boxes and the 0 are the same as before.
        Assert.Equal(
            [new SpeciesLine(second, 2, 0, null), new SpeciesLine(first, null, null, 9999)],
            (await next.ReadCountAsync(await PhotoAsync(next))).Lines);
    }

    [Fact]
    public async Task Photos_with_the_same_file_name_have_their_own_counts()
    {
        AppService service = await StartAsync();
        Photo[] photos =
        [
            await PhotoAsync(service),
            await PhotoAsync(service, index: 1),
            await PhotoAsync(service, "CAM02_SiteB"),
        ];
        for (int index = 0; index < photos.Length; index++)
        {
            await service.SaveCountAsync(photos[index], CountOf(service, adults: index));
        }

        for (int index = 0; index < photos.Length; index++)
        {
            Assert.Equal(
                [new SpeciesLine(service.Species[0], index)], (await service.ReadCountAsync(photos[index])).Lines);
        }
    }

    [Fact]
    public async Task The_app_refuses_a_database_without_the_safe_mode()
    {
        AppService service = new(_root.DataFolder);
        _services.Add(service);
        // A database in the memory cannot have WAL. Some network disks are the same.
        service.Store.Connection.ConnectionString = "Data Source=:memory:";

        Assert.Equal(DatabaseState.NoSafeMode, await service.OpenDatabaseAsync());
    }

    [Fact]
    public async Task A_count_with_an_unknown_species_is_an_error()
    {
        AppService service = await StartAsync();
        Photo photo = await PhotoAsync(service);
        await service.SaveCountAsync(photo, PhotoCount.Empty.AddLine(new Species(Guid.NewGuid(), "Other", 'Q')));

        // Without the line, the next save would remove it from the database.
        await Assert.ThrowsAsync<IOException>(() => service.ReadCountAsync(photo));
    }

    [Fact]
    public async Task A_new_save_replaces_the_lines_of_the_photo()
    {
        AppService service = await StartAsync();
        Photo photo = await PhotoAsync(service);
        PhotoCount count = CountOf(service, adults: 3).AddLine(service.Species[1]);
        await service.SaveCountAsync(photo, count);

        await service.SaveCountAsync(photo, count.RemoveLine(service.Species[0]));

        Assert.Equal([new SpeciesLine(service.Species[1])], (await service.ReadCountAsync(photo)).Lines);
    }

    [Fact]
    public async Task An_empty_box_and_0_are_different_in_the_database()
    {
        AppService service = await StartAsync();
        PhotoCount count = CountOf(service, adults: 0);
        await service.SaveCountAsync(await PhotoAsync(service), count);

        Assert.Equal("0|", Ask(service, "SELECT adults || '|' || ifnull(chicks, '') FROM species_line"));
        Assert.Equal(1L, Ask(service, "SELECT count(*) FROM species_line WHERE chicks IS NULL AND eggs IS NULL"));
    }

    [Fact]
    public async Task The_database_has_the_time_of_the_last_change()
    {
        FixedClock clock = new(new(2026, 6, 14, 12, 30, 5, TimeSpan.FromHours(2)));
        AppService service = Track(new(_root.DataFolder, clock, Migrations.All));
        await service.OpenDatabaseAsync();
        Photo photo = await PhotoAsync(service);
        await service.SaveCountAsync(photo, CountOf(service, adults: 1));
        clock.Now += TimeSpan.FromMinutes(1);
        await service.SaveCountAsync(photo, CountOf(service, adults: 2));

        Assert.Equal("2026-06-14T10:31:05Z", Ask(service, "SELECT changed_at FROM result"));
    }

    [Fact]
    public async Task A_saved_count_is_on_the_disk_before_the_next_step()
    {
        AppService service = await StartAsync();

        // https://www.sqlite.org/pragma.html#pragma_synchronous: this combination is durable after a power failure.
        Assert.Equal("wal", Ask(service, "PRAGMA journal_mode"));
        Assert.Equal(2L, Ask(service, "PRAGMA synchronous"));
    }

    [Fact]
    public void The_database_is_in_the_user_data_folder_and_not_with_the_app()
    {
        string userData = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);

        Assert.NotEmpty(userData);
        Assert.Equal(Path.Combine(userData, "nest-photo-counter"), AppService.DefaultDataFolder);
        using AppService service = new(_root.DataFolder);
        Assert.Equal(_root.DataFolder, Path.GetDirectoryName(service.Store.DatabaseFile));
    }

    [Fact]
    public async Task Only_one_copy_of_the_app_can_use_the_database()
    {
        AppService first = await StartAsync();
        AppService second = Track(new(_root.DataFolder));

        Assert.Equal(DatabaseState.InUse, await second.OpenDatabaseAsync());

        // The first copy continues to work, and after it closes, the app can start again.
        await first.SaveCountAsync(await PhotoAsync(first), CountOf(first, adults: 1));
        first.Dispose();
        await StartAsync();
    }

    [Fact]
    public async Task A_full_disk_gives_an_error_and_keeps_the_last_saved_count()
    {
        AppService service = await StartAsync();
        Photo photo = await PhotoAsync(service);
        await service.SaveCountAsync(photo, CountOf(service, adults: 1));

        FullDisk.Set(service, true);
        IOException error = await Assert.ThrowsAsync<IOException>(
            () => service.SaveCountAsync(photo, CountOf(service, adults: 2)));
        Assert.Contains("full", error.Message, StringComparison.Ordinal);
        Assert.Equal(1, (await service.ReadCountAsync(photo)).Lines[0].Adults);

        FullDisk.Set(service, false);
        await service.SaveCountAsync(photo, CountOf(service, adults: 2));
        Assert.Equal(2, (await service.ReadCountAsync(photo)).Lines[0].Adults);
    }

    [Fact]
    public async Task A_damaged_database_gives_an_error_and_stays_as_it_is()
    {
        using AppService service = new(_root.DataFolder);
        Directory.CreateDirectory(_root.DataFolder);
        string text = string.Concat(Enumerable.Repeat("This is not a database. ", 100));
        await File.WriteAllTextAsync(service.Store.DatabaseFile, text, TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<IOException>(service.OpenDatabaseAsync);
        service.Dispose();

        Assert.Equal(
            text, await File.ReadAllTextAsync(service.Store.DatabaseFile, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task The_app_makes_a_copy_of_the_database_before_a_migration()
    {
        AppService old = await StartAsync();
        await old.SaveCountAsync(await PhotoAsync(old), CountOf(old, adults: 7));
        // A new database, or one that needs no migration, needs no copy.
        old.Dispose();
        (await StartAsync()).Dispose();
        Assert.False(Directory.Exists(old.Store.CopyFolder));

        AppService service = await StartAsync([.. Migrations.All, "ALTER TABLE photo ADD COLUMN size INTEGER"]);

        Assert.Equal(7, (await service.ReadCountAsync(await PhotoAsync(service))).Lines[0].Adults);
        Assert.Equal(0L, Ask(service, "SELECT count(size) FROM photo"));
        string copy = Assert.Single(Directory.GetFiles(service.Store.CopyFolder));
        Assert.EndsWith(".sqlite", copy, StringComparison.Ordinal);
        await using SqliteConnection connection = new($"Data Source={copy};Mode=ReadOnly;Pooling=False");
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        Assert.Equal(7L, Ask(connection, "SELECT adults FROM species_line"));
        Assert.Equal((long)Migrations.All.Count, Ask(connection, "PRAGMA user_version"));
        Assert.Equal(0L, Ask(connection, "SELECT count(*) FROM pragma_table_info('photo') WHERE name = 'size'"));
    }

    [Fact]
    public async Task There_is_no_migration_without_a_copy()
    {
        AppService old = await StartAsync();
        old.Dispose();
        // A file with the name of the folder makes the copy impossible.
        await File.WriteAllTextAsync(old.Store.CopyFolder, "", TestContext.Current.CancellationToken);

        AppService service = Track(
            new(_root.DataFolder, TimeProvider.System, [.. Migrations.All, "CREATE TABLE more (id INTEGER)"]));
        await Assert.ThrowsAnyAsync<IOException>(service.OpenDatabaseAsync);
        service.Dispose();

        Assert.Equal((long)Migrations.All.Count, Ask(await StartAsync(), "PRAGMA user_version"));
    }

    [Fact]
    public async Task A_migration_with_an_error_changes_nothing()
    {
        AppService old = await StartAsync();
        await old.SaveCountAsync(await PhotoAsync(old), CountOf(old, adults: 7));
        old.Dispose();

        AppService service = Track(new(
            _root.DataFolder, TimeProvider.System, [.. Migrations.All, "DELETE FROM species_line; This is not SQL;"]));
        await Assert.ThrowsAsync<IOException>(service.OpenDatabaseAsync);
        service.Dispose();

        AppService next = await StartAsync();
        Assert.Equal(7, (await next.ReadCountAsync(await PhotoAsync(next))).Lines[0].Adults);
    }

    [Fact]
    public async Task An_older_app_refuses_a_newer_database()
    {
        (await StartAsync([.. Migrations.All, "CREATE TABLE more (id INTEGER)"])).Dispose();
        AppService old = Track(new(_root.DataFolder));

        Assert.Equal(DatabaseState.Newer, await old.OpenDatabaseAsync());
    }

    [Theory]
    [InlineData(PhotoState.NoBirds)]
    [InlineData(PhotoState.NotClear)]
    public async Task The_state_is_there_after_a_restart_and_its_lines_are_gone(PhotoState state)
    {
        AppService service = await StartAsync();
        Photo photo = await PhotoAsync(service);
        PhotoCount count = CountOf(service, adults: 3);
        await service.SaveCountAsync(photo, count);
        await service.SaveCountAsync(photo, count.Mark(state));
        service.Dispose();

        AppService next = await StartAsync();
        PhotoCount read = await next.ReadCountAsync(await PhotoAsync(next));

        Assert.Equal(state, read.State);
        Assert.Empty(read.Lines);
        Assert.Equal(0L, Ask(next, "SELECT count(*) FROM species_line"));
    }

    [Fact]
    public async Task A_note_is_the_same_after_a_restart()
    {
        const string Note = " She said \"3 eggs\", it's ; -- 'æøå ÆØÅ'\r\nline 2\n\n\tline 4 🐣 ";
        AppService service = await StartAsync();
        Photo photo = await PhotoAsync(service);
        // A note is possible in each state, also without a count.
        await service.SaveCountAsync(photo, PhotoCount.Empty.WithNote("The user continues to type."));
        await service.SaveCountAsync(photo, PhotoCount.Empty.WithNote(Note));
        await service.SaveCountAsync(
            await PhotoAsync(service, index: 1), CountOf(service, adults: 1).WithNote(new string('å', 500)));
        service.Dispose();

        AppService next = await StartAsync();

        PhotoCount read = await next.ReadCountAsync(await PhotoAsync(next));
        Assert.Equal(Note, read.Note);
        Assert.Equal(PhotoState.NotCounted, read.State);
        PhotoCount other = await next.ReadCountAsync(await PhotoAsync(next, index: 1));
        Assert.Equal(new string('å', 500), other.Note);
        Assert.Equal(1, other.Lines[0].Adults);
    }

    [Fact]
    public async Task The_app_finds_the_finished_photos_of_one_camera_folder()
    {
        for (int day = 1; day <= 5; day++)
        {
            _root.AddPhoto($"{Camera}/2026-07-0{day}/IMG_0001.JPG", $"2026:07:0{day} 08:00:00");
        }

        AppService service = await StartAsync();
        PhotoCount counted = CountOf(service, adults: 0);
        PhotoCount[] counts =
        [
            counted,
            PhotoCount.Empty.Mark(PhotoState.NoBirds),
            PhotoCount.Empty.Mark(PhotoState.NotClear),
            // These three are not finished. Nobody opened the last photo.
            PhotoCount.Empty.WithNote("Only a note"),
            counted.AddLine(service.Species[1]),
            counted.RemoveLine(service.Species[0]),
        ];
        CameraFolder folder = await service.OpenCameraFolderAsync(
            _root.Folder, Camera, null, TestContext.Current.CancellationToken);
        foreach ((int index, PhotoCount count) in counts.Index())
        {
            await service.SaveCountAsync(folder.Photos[index], count);
        }

        // Another camera has a photo with the same visit folder and the same name.
        await service.SaveCountAsync(await PhotoAsync(service, "CAM02_SiteB"), counted.AddLine(service.Species[1]));
        IReadOnlySet<Photo> finished = await service.FindFinishedPhotosAsync(folder);

        Assert.Equal(7, folder.Photos.Count);
        Assert.Equal(folder.Photos.Take(3), folder.Photos.Where(finished.Contains));
    }

    [Fact]
    public async Task The_counts_of_the_first_version_are_there_after_the_migration()
    {
        AppService old = await StartAsync([Migrations.All[0]]);
        await using (SqliteCommand command = old.Store.Connection.CreateCommand())
        {
            command.CommandText =
                """
                INSERT INTO photo VALUES (1, $camera, '2026-06-14', 'IMG_0001.JPG');
                INSERT INTO result VALUES (1, 1, $observer, 'first', '2026-06-14T10:00:00Z');
                INSERT INTO species_line VALUES (1, $species, 0, 7, NULL, 0);
                """;
            command.Parameters.AddWithValue("$camera", Camera);
            command.Parameters.AddWithValue("$observer", old.Observer.Id.ToByteArray(bigEndian: true));
            command.Parameters.AddWithValue("$species", old.Species[0].Id.ToByteArray(bigEndian: true));
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }

        old.Dispose();
        AppService service = await StartAsync();
        PhotoCount read = await service.ReadCountAsync(await PhotoAsync(service));

        Assert.Equal([new SpeciesLine(service.Species[0], 7, null, 0)], read.Lines);
        Assert.Equal(PhotoState.Counted, read.State);
        Assert.Equal("", read.Note);
    }

    [Fact]
    public async Task A_photo_that_the_app_cannot_read_is_still_there_until_its_file_is_gone()
    {
        AppService service = await StartAsync();
        Photo photo = await PhotoAsync(service);
        string file = Path.Combine(_root.Folder, Camera, "2026-06-14", "IMG_0001.JPG");
        await using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.True(await service.IsPhotoThereAsync(photo));
        }

        Directory.Delete(_root.Folder, recursive: true);

        Assert.False(await service.IsPhotoThereAsync(photo));
    }

    private static PhotoCount CountOf(AppService service, int adults) =>
        PhotoCount.Empty.AddLine(service.Species[0]).SetNumber(service.Species[0], CountBox.Adults, adults);

    private static object? Ask(AppService service, string question) => Ask(service.Store.Connection, question);

    private static object? Ask(SqliteConnection connection, string question)
    {
        using SqliteCommand command = connection.CreateCommand();
#pragma warning disable CA2100 // The text comes from this test and not from a user.
        command.CommandText = question;
#pragma warning restore CA2100
        return command.ExecuteScalar();
    }

    private AppService Track(AppService service)
    {
        _services.Add(service);
        return service;
    }

    private async Task<AppService> StartAsync(IReadOnlyList<string>? migrations = null)
    {
        AppService service = Track(new(_root.DataFolder, TimeProvider.System, migrations ?? Migrations.All));
        Assert.Equal(DatabaseState.Ready, await service.OpenDatabaseAsync());
        return service;
    }

    private async Task<Photo> PhotoAsync(AppService service, string camera = Camera, int index = 0) =>
        (await service.OpenCameraFolderAsync(_root.Folder, camera, null, TestContext.Current.CancellationToken))
            .Photos[index];

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();
    }
}
