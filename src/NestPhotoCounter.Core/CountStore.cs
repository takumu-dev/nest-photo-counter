using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.Data.Sqlite;

namespace NestPhotoCounter.Core;

/// <summary>Saves and reads the counts. It is the only part that uses the database.</summary>
internal sealed class CountStore : IDisposable
{
    private const int DatabaseIsBusy = 5;

    // The other type is the check count.
    private const string FirstCount = "first";

    private const string NoBirds = "no birds";
    private const string NotClear = "not clear";

    private readonly Lock _oneAtATime = new();
    private readonly TimeProvider _clock;
    private readonly IReadOnlyList<string> _migrations;
    private readonly SqliteConnection _connection;
    private readonly DatabaseCopies _copies;

    public CountStore(string folder, TimeProvider clock, IReadOnlyList<string> migrations)
    {
        Folder = folder;
        _clock = clock;
        _migrations = migrations;
        DatabaseFile = Path.Combine(folder, $"{SampleSeason.DatabaseName}.sqlite");
        _copies = new DatabaseCopies(Path.Combine(folder, "copies"), clock);
        // The timeout is the time in seconds that a second start waits. An app that closes at this
        // moment thus does not cause a message.
        _connection = Connect(DatabaseFile, timeout: 1);
    }

    internal static SqliteConnection Connect(string file, int timeout) =>
        new(new SqliteConnectionStringBuilder
        {
            DataSource = file,
            DefaultTimeout = timeout,
            ForeignKeys = true,
            // A pool would keep the file open after the end.
            Pooling = false,
        }.ToString());

    public string Folder { get; }

    public string DatabaseFile { get; }

    /// <summary>The folder with the copies of the last starts and days, and from before each migration.</summary>
    public string CopyFolder => _copies.Folder;

    /// <summary>The reason why there is no copy of this start, or null.</summary>
    public string? CopyError { get; private set; }

    /// <summary>The open database. Only the tests use it.</summary>
    internal SqliteConnection Connection => _connection;

    public DatabaseState Open()
    {
        lock (_oneAtATime)
        {
            DatabaseState? state = null;
            try
            {
                state = WithDiskErrors(OpenDatabase);
                return state.Value;
            }
            finally
            {
                if (state != DatabaseState.Ready)
                {
                    // Another copy of the app, or a person who repairs the file, can then use it.
                    _connection.Close();
                }
            }
        }
    }

    public PhotoCount Read(Photo photo, Observer observer, IReadOnlyList<Species> species)
    {
        lock (_oneAtATime)
        {
            return WithDiskErrors(() => ReadCount(photo, observer, species));
        }
    }

    /// <summary>Gives the visit folder and the path of each finished photo of a camera folder.</summary>
    public HashSet<(string VisitFolder, string Path)> FindFinished(string cameraFolder, Observer observer)
    {
        lock (_oneAtATime)
        {
            return WithDiskErrors(() => ReadFinished(cameraFolder, observer));
        }
    }

    public void Save(Photo photo, Observer observer, PhotoCount count)
    {
        lock (_oneAtATime)
        {
            WithDiskErrors(() => SaveCount(photo, observer, count));
        }
    }

    /// <summary>Saves the photo that is on the screen, for the next start of the app.</summary>
    public void SaveLastPhoto(Photo photo, Observer observer)
    {
        lock (_oneAtATime)
        {
            WithDiskErrors(() => ReplaceLastPhoto(photo, observer));
        }
    }

    public Photo? ReadLastPhoto(Observer observer)
    {
        lock (_oneAtATime)
        {
            return WithDiskErrors(() => FindLastPhoto(observer));
        }
    }

    public void Dispose()
    {
        lock (_oneAtATime)
        {
            _connection.Dispose();
        }
    }

    // The screens know only the errors of a disk. They have no part of the database library.
    private static T WithDiskErrors<T>(Func<T> action)
    {
        try
        {
            return action();
        }
        catch (SqliteException error)
        {
            throw new IOException(error.Message, error);
        }
    }

    // The database has only the states that the user selects. The lines give the two others.
    private static string? NameOf(PhotoState state) => state switch
    {
        PhotoState.NoBirds => NoBirds,
        PhotoState.NotClear => NotClear,
        _ => null,
    };

    private static PhotoState MarkOf(string name) => name == NoBirds ? PhotoState.NoBirds : PhotoState.NotClear;

    private static byte[] Bytes(Guid id) => id.ToByteArray(bigEndian: true);

    private DatabaseState OpenDatabase()
    {
        Directory.CreateDirectory(Folder);
        _connection.Open();
        try
        {
            // This connection locks the file until it closes, also after a crash of the app.
            Execute("PRAGMA locking_mode = EXCLUSIVE");
            long step = (long)Ask("PRAGMA user_version")!;
            if (step > _migrations.Count)
            {
                return DatabaseState.Newer;
            }

            // Both together keep each complete transaction after a power failure.
            if (Ask("PRAGMA journal_mode = WAL") is not "wal")
            {
                return DatabaseState.NoSafeMode;
            }

            Execute("PRAGMA synchronous = FULL");
            if (step > 0)
            {
                Copy((int)step);
            }

            if (step < _migrations.Count)
            {
                Migrate((int)step);
            }

            return DatabaseState.Ready;
        }
        catch (SqliteException error) when (error.SqliteErrorCode == DatabaseIsBusy)
        {
            return DatabaseState.InUse;
        }
    }

    private void Migrate(int step)
    {
        using SqliteTransaction transaction = _connection.BeginTransaction();
        foreach (string migration in _migrations.Skip(step))
        {
            Execute(migration);
        }

        Execute(string.Create(CultureInfo.InvariantCulture, $"PRAGMA user_version = {_migrations.Count}"));
        transaction.Commit();
    }

    private void Copy(int step)
    {
        // Without this check, the copies of a damaged database replace the good ones, one at each start.
        if (Ask("PRAGMA quick_check(1)") is not "ok" and string damage)
        {
            throw new IOException($"The database is damaged: {damage}");
        }

        if (step < _migrations.Count)
        {
            // There is no migration without a copy.
            _copies.MakeOfStep(_connection, step);
            return;
        }

        try
        {
            _copies.MakeOfStart(_connection);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SqliteException)
        {
            // The database is good, so the user can count. They get the reason.
            CopyError = error.Message;
        }
    }

    private HashSet<(string VisitFolder, string Path)> ReadFinished(string cameraFolder, Observer observer)
    {
        // This is the rule of PhotoCount.State, for all photos of the camera folder in one step.
        using SqliteCommand command = Command(
            """
            SELECT visit_folder, path
            FROM photo
            JOIN result ON photo_id = photo.id
            LEFT JOIN species_line ON result_id = result.id
            WHERE camera_folder = $camera AND observer_id = $observer AND count_type = $type
            GROUP BY result.id
            HAVING state IS NOT NULL
                OR (count(species_id) > 0 AND min(coalesce(adults, chicks, eggs) IS NOT NULL))
            """,
            ("$camera", cameraFolder),
            ("$observer", Bytes(observer.Id)),
            ("$type", FirstCount));
        using SqliteDataReader reader = command.ExecuteReader();
        HashSet<(string VisitFolder, string Path)> finished = [];
        while (reader.Read())
        {
            finished.Add((reader.GetString(0), reader.GetString(1)));
        }

        return finished;
    }

    private PhotoCount ReadCount(Photo photo, Observer observer, IReadOnlyList<Species> species)
    {
        // A photo without lines gives one row, because it can have a state and a note.
        using SqliteCommand command = Command(
            """
            SELECT species_id, adults, chicks, eggs, state, note
            FROM photo
            JOIN result ON photo_id = photo.id
            LEFT JOIN species_line ON result_id = result.id
            WHERE camera_folder = $camera AND visit_folder = $visit AND path = $path
              AND observer_id = $observer AND count_type = $type
            ORDER BY position
            """,
            ("$camera", photo.CameraFolder),
            ("$visit", photo.VisitFolder),
            ("$path", photo.Path),
            ("$observer", Bytes(observer.Id)),
            ("$type", FirstCount));
        using SqliteDataReader reader = command.ExecuteReader();
        List<SpeciesLine> lines = [];
        PhotoState? mark = null;
        string note = "";
        while (reader.Read())
        {
            mark = reader.IsDBNull(4) ? null : MarkOf(reader.GetString(4));
            note = reader.GetString(5);
            if (reader.IsDBNull(0))
            {
                break;
            }

            Guid id = new(reader.GetFieldValue<byte[]>(0), bigEndian: true);
            // Without this line, the next save would remove it from the database.
            Species known = species.FirstOrDefault(one => one.Id == id)
                ?? throw new IOException($"A saved count has a species that is not in the list: {id}");
            lines.Add(new SpeciesLine(known, Number(1), Number(2), Number(3)));
        }

        return lines.Count == 0 && mark is null && note.Length == 0
            ? PhotoCount.Empty
            : new PhotoCount(lines, mark, note);

        int? Number(int column) => reader.IsDBNull(column) ? null : reader.GetInt32(column);
    }

    private bool SaveCount(Photo photo, Observer observer, PhotoCount count)
    {
        // Without "Commit", the end of the block takes all changes back.
        using SqliteTransaction transaction = _connection.BeginTransaction();
        // The update changes nothing, but without it a photo that is already there gives no id.
        object savedPhoto = Ask(
            """
            INSERT INTO photo (camera_folder, visit_folder, path) VALUES ($camera, $visit, $path)
            ON CONFLICT (camera_folder, visit_folder, path) DO UPDATE SET path = excluded.path
            RETURNING id
            """,
            ("$camera", photo.CameraFolder),
            ("$visit", photo.VisitFolder),
            ("$path", photo.Path))!;
        object result = Ask(
            """
            INSERT INTO result (photo_id, observer_id, count_type, changed_at, state, note)
            VALUES ($photo, $observer, $type, $time, $state, $note)
            ON CONFLICT (photo_id, observer_id, count_type)
            DO UPDATE SET changed_at = excluded.changed_at, state = excluded.state, note = excluded.note
            RETURNING id
            """,
            ("$photo", savedPhoto),
            ("$observer", Bytes(observer.Id)),
            ("$type", FirstCount),
            ("$time", _clock.GetUtcNow().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)),
            ("$state", NameOf(count.State)),
            ("$note", count.Note))!;
        Execute("DELETE FROM species_line WHERE result_id = $result", ("$result", result));
        foreach ((int position, SpeciesLine line) in count.Lines.Index())
        {
            Execute(
                """
                INSERT INTO species_line (result_id, species_id, position, adults, chicks, eggs)
                VALUES ($result, $species, $position, $adults, $chicks, $eggs)
                """,
                ("$result", result),
                ("$species", Bytes(line.Species.Id)),
                ("$position", position),
                ("$adults", line.Adults),
                ("$chicks", line.Chicks),
                ("$eggs", line.Eggs));
        }

        transaction.Commit();
        return true;
    }

    private bool ReplaceLastPhoto(Photo photo, Observer observer)
    {
        Execute(
            """
            INSERT OR REPLACE INTO last_use
                (id, observer_id, count_type, photo_root, camera_folder, visit_folder, path)
            VALUES (1, $observer, $type, $root, $camera, $visit, $path)
            """,
            ("$observer", Bytes(observer.Id)),
            ("$type", FirstCount),
            ("$root", photo.PhotoRoot),
            ("$camera", photo.CameraFolder),
            ("$visit", photo.VisitFolder),
            ("$path", photo.Path));
        return true;
    }

    private Photo? FindLastPhoto(Observer observer)
    {
        using SqliteCommand command = Command(
            "SELECT photo_root, camera_folder, visit_folder, path FROM last_use WHERE observer_id = $observer",
            ("$observer", Bytes(observer.Id)));
        using SqliteDataReader reader = command.ExecuteReader();
        return reader.Read()
            ? new Photo(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3))
            : null;
    }

    private void Execute(string sql, params ReadOnlySpan<(string Name, object? Value)> values)
    {
        using SqliteCommand command = Command(sql, values);
        command.ExecuteNonQuery();
    }

    private object? Ask(string sql, params ReadOnlySpan<(string Name, object? Value)> values)
    {
        using SqliteCommand command = Command(sql, values);
        return command.ExecuteScalar();
    }

    [SuppressMessage(
        "Security", "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "Each text is a constant of this class or of the migrations. Values are parameters.")]
    private SqliteCommand Command(string sql, params ReadOnlySpan<(string Name, object? Value)> values)
    {
        SqliteCommand command = _connection.CreateCommand();
        command.CommandText = sql;
        foreach ((string name, object? value) in values)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        return command;
    }
}
