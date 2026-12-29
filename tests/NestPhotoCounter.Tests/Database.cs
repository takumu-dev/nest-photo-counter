using Microsoft.Data.Sqlite;

namespace NestPhotoCounter.Tests;

/// <summary>Asks a database directly, without the app.</summary>
internal static class Database
{
    /// <summary>Opens a file as another program does, and does not change it.</summary>
    public static object? Ask(string file, string question)
    {
        using SqliteConnection connection = new($"Data Source={file};Mode=ReadOnly;Pooling=False");
        connection.Open();
        return Ask(connection, question);
    }

    public static object? Ask(SqliteConnection connection, string question)
    {
        using SqliteCommand command = connection.CreateCommand();
#pragma warning disable CA2100 // The text comes from a test and not from a user.
        command.CommandText = question;
#pragma warning restore CA2100
        return command.ExecuteScalar();
    }
}
