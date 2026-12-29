using Microsoft.Data.Sqlite;
using NestPhotoCounter.Core;

namespace NestPhotoCounter.Tests;

/// <summary>Makes the next save fail with the real error of a full disk.</summary>
internal static class FullDisk
{
    /// <summary>Call this only when the app does not save.</summary>
    public static void Set(AppService service, bool full)
    {
        // The database may not grow, and each change of a count needs more than one page. The table and
        // the trigger are only in this connection, or empty.
        using SqliteCommand command = service.Store.Connection.CreateCommand();
        if (full)
        {
            command.CommandText =
                """
                CREATE TABLE IF NOT EXISTS main.large (content BLOB);
                PRAGMA max_page_count = 1;
                CREATE TEMP TRIGGER full_disk AFTER INSERT ON main.species_line
                BEGIN INSERT INTO large VALUES (zeroblob(1000000)); END;
                CREATE TEMP TRIGGER full_disk_result AFTER INSERT ON main.result
                BEGIN INSERT INTO large VALUES (zeroblob(1000000)); END;
                CREATE TEMP TRIGGER full_disk_state AFTER UPDATE ON main.result
                BEGIN INSERT INTO large VALUES (zeroblob(1000000)); END;
                """;
        }
        else
        {
            command.CommandText = "DROP TRIGGER full_disk; DROP TRIGGER full_disk_result; "
                + "DROP TRIGGER full_disk_state; PRAGMA max_page_count = 1000000;";
        }

        command.ExecuteNonQuery();
    }
}
