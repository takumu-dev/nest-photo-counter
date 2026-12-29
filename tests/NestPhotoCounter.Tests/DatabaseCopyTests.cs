using System.Globalization;
using NestPhotoCounter.Core;
using Xunit;

namespace NestPhotoCounter.Tests;

/// <summary>The copies of the database that the app makes at its start.</summary>
public sealed class DatabaseCopyTests : IDisposable
{
    private const string Camera = "CAM01_SiteA";
    private readonly PhotoRoot _root = new();
    private readonly List<AppService> _services = [];
    private readonly FixedClock _clock = new()
    {
        Now = new(2026, 6, 14, 12, 0, 0, TimeSpan.Zero),
        Zone = TimeZoneInfo.CreateCustomTimeZone("Test", TimeSpan.FromHours(-2), null, null),
    };

    private string CopyFolder => Path.Combine(_root.DataFolder, "copies");

    public void Dispose()
    {
        _services.ForEach(service => service.Dispose());
        _root.Dispose();
    }

    [Fact]
    public async Task Each_start_makes_a_copy_and_the_last_10_stay()
    {
        // The first start has no counts to copy. Each start then saves a number for the next copy. A copy thus
        // has the number of the start before it.
        for (int start = 0; start <= 12; start++)
        {
            // After a power failure, the clock of an old computer can start again some years before.
            _clock.Now = start < 6 ? _clock.Now.AddMinutes(1) : new(2020, 1, 1, 0, start, 0, TimeSpan.Zero);
            await StartAndSaveAsync(start);
        }

        // 0 is the first copy of its day.
        Assert.Equal([0, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11], NumbersInCopies());
    }

    [Fact]
    public async Task Many_starts_in_one_day_do_not_remove_the_copies_of_other_days()
    {
        await StartAndSaveAsync(0);
        await StartOnNextDaysAsync(1, 3);
        _clock.Now = _clock.Now.AddDays(1);
        await StartManyTimesAsync(4, 18);

        // One for each day before, the first one of this day, and the last 10.
        Assert.Equal([0, 1, 2, 3, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17], NumbersInCopies());
    }

    [Fact]
    public async Task The_first_copy_of_each_of_the_last_10_days_stays()
    {
        await StartAndSaveAsync(0);
        for (int day = 1; day <= 12; day++)
        {
            // The app is not in use on each day.
            _clock.Now = _clock.Now.AddDays(day);
            await StartManyTimesAsync((day * 2) - 1, day * 2);
        }

        Assert.Equal([4, 6, 8, 10, 12, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23], NumbersInCopies());
    }

    [Theory]
    [InlineData(2099)]
    [InlineData(2020)]
    public async Task A_wrong_date_does_not_remove_the_copies_of_other_days(int year)
    {
        await StartAndSaveAsync(0);
        await StartOnNextDaysAsync(1, 8);
        DateTimeOffset correct = _clock.Now;
        _clock.Now = new(year, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await StartManyTimesAsync(9, 20);
        _clock.Now = correct;
        await StartOnNextDaysAsync(21, 21);

        // The wrong date is one more day. Its first copy has the number 8.
        Assert.Equal([0, 1, 2, 3, 4, 5, 6, 7, 8, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20], NumbersInCopies());
    }

    [Fact]
    public async Task The_name_of_a_copy_has_its_number_and_the_time_of_the_computer()
    {
        // At this time, it is already the next day in UTC.
        _clock.Now = new(2026, 6, 14, 22, 30, 0, TimeSpan.FromHours(-2));
        await StartAndSaveAsync(1);
        await StartAndSaveAsync(2);

        Assert.Equal(["sample-season_copy-000001_2026-06-14_22-30-00.sqlite"], CopyNames());
    }

    [Fact]
    public async Task A_copy_is_one_file_also_after_a_program_reads_it()
    {
        await StartAndSaveAsync(1);
        await StartAndSaveAsync(2);
        string file = Assert.Single(Directory.GetFiles(CopyFolder));

        Assert.Equal("ok", Database.Ask(file, "PRAGMA integrity_check"));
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
        // The last 10, and the first one of the day.
        Assert.Equal(11, CopyNames().Count(name => name.Contains("_copy-", StringComparison.Ordinal)));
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

        Assert.Equal([1], NumbersInCopies());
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
        await StartManyTimesAsync(0, 11);
        // The first copy of the day stays, so the next start removes the second one.
        string oldest = Path.Combine(CopyFolder, CopyNames()[1]);
        // On Windows, a program that has the file open stops its removal. Linux removes it.
        await using FileStream other = new(oldest, FileMode.Open, FileAccess.Read, FileShare.Read);

        AppService service = await StartAndSaveAsync(12);

        // The next start removes it.
        Assert.Null(service.CopyError);
        Assert.Contains(11, NumbersInCopies());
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
        Assert.Equal(11, NumbersInCopies()[^1]);
    }

    private string[] CopyNames() =>
        [.. Directory.GetFiles(CopyFolder).Select(file => Path.GetFileName(file)!).Order(StringComparer.Ordinal)];

    /// <summary>Opens each copy, and gives the number of adults that it contains.</summary>
    private IReadOnlyList<int> NumbersInCopies() =>
        [
            .. CopyNames().Select(name => Convert.ToInt32(
                Database.Ask(Path.Combine(CopyFolder, name), "SELECT adults FROM species_line"),
                CultureInfo.InvariantCulture)),
        ];

    private AppService Track(AppService service)
    {
        _services.Add(service);
        return service;
    }

    private async Task StartManyTimesAsync(int first, int last)
    {
        for (int start = first; start <= last; start++)
        {
            await StartAndSaveAsync(start);
        }
    }

    /// <summary>One start on each day, from the day after the time of the clock.</summary>
    private async Task StartOnNextDaysAsync(int first, int last)
    {
        for (int start = first; start <= last; start++)
        {
            _clock.Now = _clock.Now.AddDays(1);
            await StartAndSaveAsync(start);
        }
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
