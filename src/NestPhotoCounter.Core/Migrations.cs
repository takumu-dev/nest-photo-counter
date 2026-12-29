namespace NestPhotoCounter.Core;

/// <summary>The steps that make the tables of the database.</summary>
internal static class Migrations
{
    /// <summary>
    /// Step 1 is the first one. The database saves the number of its last step. Never change a step that
    /// users have: add a new one.
    /// </summary>
    public static IReadOnlyList<string> All { get; } =
    [
        """
        CREATE TABLE photo (
            id INTEGER PRIMARY KEY,
            camera_folder TEXT NOT NULL,
            visit_folder TEXT NOT NULL,
            path TEXT NOT NULL,
            UNIQUE (camera_folder, visit_folder, path)
        ) STRICT;

        CREATE TABLE result (
            id INTEGER PRIMARY KEY,
            photo_id INTEGER NOT NULL REFERENCES photo (id),
            observer_id BLOB NOT NULL CHECK (length(observer_id) = 16),
            count_type TEXT NOT NULL CHECK (count_type IN ('first', 'check')),
            changed_at TEXT NOT NULL,
            UNIQUE (photo_id, observer_id, count_type)
        ) STRICT;

        -- An empty box is NULL. It is not the same as 0.
        CREATE TABLE species_line (
            result_id INTEGER NOT NULL REFERENCES result (id),
            species_id BLOB NOT NULL CHECK (length(species_id) = 16),
            position INTEGER NOT NULL,
            adults INTEGER CHECK (adults BETWEEN 0 AND 9999),
            chicks INTEGER CHECK (chicks BETWEEN 0 AND 9999),
            eggs INTEGER CHECK (eggs BETWEEN 0 AND 9999),
            PRIMARY KEY (result_id, species_id)
        ) STRICT, WITHOUT ROWID;
        """,
        """
        -- NULL: the species lines decide if the photo is counted.
        ALTER TABLE result ADD COLUMN state TEXT CHECK (state IN ('no birds', 'not clear'));
        ALTER TABLE result ADD COLUMN note TEXT NOT NULL DEFAULT '' CHECK (length(note) <= 500);
        """,
        """
        -- One row: the app opens again with this observer at this photo.
        CREATE TABLE last_use (
            id INTEGER PRIMARY KEY CHECK (id = 1),
            observer_id BLOB NOT NULL CHECK (length(observer_id) = 16),
            count_type TEXT NOT NULL CHECK (count_type IN ('first', 'check')),
            photo_root TEXT NOT NULL,
            camera_folder TEXT NOT NULL,
            visit_folder TEXT NOT NULL,
            path TEXT NOT NULL
        ) STRICT;
        """,
    ];
}
