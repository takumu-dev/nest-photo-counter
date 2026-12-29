using System.Globalization;
using Microsoft.Data.Sqlite;

namespace NestPhotoCounter.Core;

/// <summary>
/// The copies of the database. They limit the damage if a disk loses data, or if a new version of the
/// app changes the tables in a wrong way.
/// </summary>
internal sealed class DatabaseCopies(string folder, TimeProvider clock)
{
    private const int CopiesOfStarts = 10;
    private const string Incomplete = ".incomplete";
    private const string OfStart = $"{SampleSeason.DatabaseName}_copy-";

    public string Folder => folder;

    /// <summary>Makes the copy of this start, and removes the oldest one if there are more than 10.</summary>
    public void MakeOfStart(SqliteConnection database)
    {
        Directory.CreateDirectory(folder);
        // SQLite has its own file next to the one that it writes.
        foreach (string part in Directory.GetFiles(folder, $"*{Incomplete}*"))
        {
            File.Delete(part);
        }

        // The number gives the order. The clock of a computer can be wrong after a power failure, and the
        // newest copy would then look like the oldest one.
        List<(int Number, string File)> copies =
            [.. Directory.GetFiles(folder, $"{OfStart}*.sqlite").Select(file => (NumberOf(file), file)).Order()];
        int next = copies.Count == 0 ? 1 : copies[^1].Number + 1;
        Make(database, string.Create(CultureInfo.InvariantCulture, $"{OfStart}{next:000000}"));
        foreach ((_, string file) in copies.SkipLast(CopiesOfStarts - 1))
        {
            TryDelete(file);
        }
    }

    /// <summary>Makes the copy from before a migration. The app never removes it.</summary>
    public void MakeOfStep(SqliteConnection database, int step)
    {
        Directory.CreateDirectory(folder);
        Make(
            database, string.Create(CultureInfo.InvariantCulture, $"{SampleSeason.DatabaseName}_step-{step}"));
    }

    private static int NumberOf(string file)
    {
        string number = Path.GetFileName(file)[OfStart.Length..].Split('_')[0];
        return int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int result) ? result : 0;
    }

    private static void TryDelete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Another program has the file open. The next start removes it.
        }
    }

    private void Make(SqliteConnection database, string name)
    {
        string time = clock.GetUtcNow().ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
        string file = Path.Combine(folder, $"{name}_{time}.sqlite");
        // After a power failure, a copy that is not complete does not look like a good one.
        string incomplete = file + Incomplete;
        File.Delete(incomplete);
        using (SqliteConnection copy = CountStore.Connect(incomplete, timeout: 1))
        {
            copy.Open();
            database.BackupDatabase(copy);
            // The copy is then one complete file. With the mode of the database, each program that reads the copy
            // makes two more files.
            using SqliteCommand command = copy.CreateCommand();
            command.CommandText = "PRAGMA journal_mode = DELETE";
            command.ExecuteNonQuery();
        }

        File.Move(incomplete, file, overwrite: true);
    }
}
