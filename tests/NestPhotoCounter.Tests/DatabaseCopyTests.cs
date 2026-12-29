using System.Globalization;
using Microsoft.Data.Sqlite;
using NestPhotoCounter.Core;
using Xunit;

namespace NestPhotoCounter.Tests;

/// <summary>The copies of the database that the app makes at its start.</summary>
public sealed class DatabaseCopyTests : IDisposable
{
    private const string Camera = "CAM01_SiteA";
    private readonly PhotoRoot _root = new();
    private readonly List<AppService> _services = [];
    private readonly FixedClock _clock = new() { Now = new(2026, 6, 14, 12, 0, 0, TimeSpan.Zero) };

    private string CopyFolder => Path.Combine(_root.DataFolder, "copies");

    public void Dispose()
    {
        _services.ForEach(service => service.Dispose());
        _root.Dispose();
    }

    [Fact]
    public async Task Each_start_makes_a_copy_and_the_last_10_stay()
    {
        // The first start has no counts to copy. Each start then saves a number for the next copy.
        for (int start = 0; start <= 12; start++)
        {
            // After a power failure, the clock of an old computer can start again some years before.
            _clock.Now = start < 6 ? _clock.Now.AddMinutes(1) : new(2020, 1, 1, 0, start, 0, TimeSpan.Zero);
            await StartAndSaveAsync(start);
        }

        Assert.Equal([2, 3, 4, 5, 6, 7, 8, 9, 10, 11], await NumbersInCopiesAsync());
    }

    [Fact]
    public async Task The_name_of_a_copy_has_its_number_and_its_time()
    {
        await StartAndSaveAsync(1);
        await StartAndSaveAsync(2);

        Assert.Equal(["sample-season_copy-000001_2026-06-14_12-00-00.sqlite"], CopyNames());
    }

    [Fact]
    public async Task A_copy_is_one_file_also_after_a_program_reads_it()
    {
        await StartAndSaveAsync(1);
        await StartAndSaveAsync(2);
        string file = Assert.Single(Directory.GetFiles(CopyFolder));

        await using SqliteConnection copy = new($"Data Source={file};Mode=ReadOnly;Pooling=False");
        await copy.OpenAsync(TestContext.Current.CancellationToken);
        await using SqliteCommand command = copy.CreateCommand();
        command.CommandText = "PRAGMA integrity_check";

        Assert.Equal("ok", await command.ExecuteScalarAsync(TestContext.Current.CancellationToken));
        Assert.Equal([file], Directory.GetFiles(CopyFolder));
    }

    [Fact]
    public async Task The_copy_from_before_a_migration_stays_after_10_more_starts()
    {
        await StartAndSaveAsync(1, [.. Migrations.All.SkipLast(1)]);
        for (int start = 2; start <= 13; start++)
        {
            await StartAndSaveAsync(start);
        }

        Assert.Single(CopyNames(), name => name.Contains("_step-", StringComparison.Ordinal));
        Assert.Equal(10, CopyNames().Count(name => name.Contains("_copy-", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task A_copy_that_a_power_failure_stopped_goes_away()
    {
        await StartAndSaveAsync(1);
        Directory.CreateDirectory(CopyFolder);
        string part = Path.Combine(CopyFolder, "sample-season_copy-000007_2026-06-14_11-00-00.sqlite.incomplete");
        await File.WriteAllTextAsync(part, "part", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync($"{part}-journal", "part", TestContext.Current.CancellationToken);

        await StartAndSaveAsync(2);

        Assert.Equal([1], await NumbersInCopiesAsync());
        Assert.Single(Directory.GetFiles(CopyFolder));
    }

    [Fact]
    public async Task Without_a_place_for_the_copy_the_user_can_count_and_gets_the_reason()
    {
        await StartAndSaveAsync(1);
        // A file with the name of the folder makes the copy impossible.
        await File.WriteAllTextAsync(CopyFolder, "", TestContext.Current.CancellationToken);

        AppService service = await StartAndSaveAsync(2);

        Assert.NotNull(service.CopyError);
    }

    [Fact]
    public async Task A_copy_that_the_app_cannot_remove_does_not_stop_the_start()
    {
        for (int start = 0; start <= 10; start++)
        {
            await StartAndSaveAsync(start);
        }

        string oldest = Path.Combine(CopyFolder, CopyNames()[0]);
        // On Windows, a program that has the file open stops its removal. Linux removes it.
        await using FileStream other = new(oldest, FileMode.Open, FileAccess.Read, FileShare.Read);

        AppService service = await StartAndSaveAsync(11);

        // The next start removes it.
        Assert.Null(service.CopyError);
        Assert.Contains(10, await NumbersInCopiesAsync());
    }

    [Fact]
    public async Task A_damaged_database_does_not_replace_a_good_copy()
    {
        AppService service = await StartAndSaveAsync(1);
        for (int start = 2; start <= 12; start++)
        {
            await StartAndSaveAsync(start);
        }

        string[] before = CopyNames();
        // The first page stays good, so the database still opens.
        byte[] content = await File.ReadAllBytesAsync(
            service.Store.DatabaseFile, TestContext.Current.CancellationToken);
        content.AsSpan(4096).Fill(0x5A);
        await File.WriteAllBytesAsync(service.Store.DatabaseFile, content, TestContext.Current.CancellationToken);

        AppService next = Track(new(_root.DataFolder, _clock, Migrations.All));
        await Assert.ThrowsAsync<IOException>(next.OpenDatabaseAsync);

        Assert.Equal(before, CopyNames());
        Assert.Equal(11, (await NumbersInCopiesAsync())[^1]);
    }

    private string[] CopyNames() =>
        [.. Directory.GetFiles(CopyFolder).Select(file => Path.GetFileName(file)!).Order(StringComparer.Ordinal)];

    /// <summary>Opens each copy, and gives the number of adults that it contains.</summary>
    private async Task<IReadOnlyList<int>> NumbersInCopiesAsync()
    {
        List<int> numbers = [];
        foreach (string name in CopyNames())
        {
            Assert.EndsWith(".sqlite", name, StringComparison.Ordinal);
            string file = Path.Combine(CopyFolder, name);
            await using SqliteConnection connection = new($"Data Source={file};Mode=ReadOnly;Pooling=False");
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            await using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "SELECT adults FROM species_line";
            object? number = await command.ExecuteScalarAsync(TestContext.Current.CancellationToken);
            numbers.Add(Convert.ToInt32(number, CultureInfo.InvariantCulture));
        }

        return numbers;
    }

    private AppService Track(AppService service)
    {
        _services.Add(service);
        return service;
    }

    /// <summary>One start of the app that saves a number and ends.</summary>
    private async Task<AppService> StartAndSaveAsync(int adults, IReadOnlyList<string>? migrations = null)
    {
        AppService service = Track(new(_root.DataFolder, _clock, migrations ?? Migrations.All));
        Assert.Equal(DatabaseState.Ready, await service.OpenDatabaseAsync());
        Species species = service.Species[0];
        await service.SaveCountAsync(
            new Photo(_root.Folder, Camera, "2026-06-14", "a.jpg"),
            PhotoCount.Empty.AddLine(species).SetNumber(species, CountBox.Adults, adults));
        service.Dispose();
        return service;
    }
}
