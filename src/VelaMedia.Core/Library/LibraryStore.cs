using Microsoft.Data.Sqlite;
using VelaMedia.Core.Media;

namespace VelaMedia.Core.Library;

/// <summary>SQLite index of the media library. Connections are short-lived, so scanning and the UI can share one store.</summary>
public sealed class LibraryStore
{
    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VELA-Media", "library.db");

    private const string SelectColumns =
        "SELECT Path, Title, Artist, Album, DurationSeconds, FileSize, ModifiedTicks, Kind, AddedTicks, Artwork FROM Files";

    private readonly string _connectionString;

    public LibraryStore(string filePath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = filePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = true,
        }.ToString();

        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            PRAGMA journal_mode = WAL;
            CREATE TABLE IF NOT EXISTS Files (
                Path TEXT PRIMARY KEY COLLATE NOCASE,
                Title TEXT NOT NULL,
                Artist TEXT,
                Album TEXT,
                DurationSeconds REAL NOT NULL,
                FileSize INTEGER NOT NULL,
                ModifiedTicks INTEGER NOT NULL,
                Kind INTEGER NOT NULL,
                AddedTicks INTEGER NOT NULL DEFAULT 0,
                Artwork BLOB
            );
            CREATE INDEX IF NOT EXISTS IX_Files_Artist ON Files(Artist);
            """;
        command.ExecuteNonQuery();
        EnsureColumns(connection);
    }

    public IReadOnlyList<LibraryEntry> GetAll()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectColumns;
        using var reader = command.ExecuteReader();

        var entries = new List<LibraryEntry>();
        while (reader.Read())
        {
            entries.Add(new LibraryEntry(
                reader.GetString(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.GetDouble(4),
                reader.GetInt64(5),
                reader.GetInt64(6),
                (MediaKind)reader.GetInt32(7),
                reader.GetInt64(8),
                reader.IsDBNull(9) ? null : (byte[])reader.GetValue(9)));
        }
        return entries;
    }

    public void Apply(IReadOnlyList<LibraryEntry> upserts, IReadOnlyList<string> deletions)
    {
        if (upserts.Count == 0 && deletions.Count == 0) return;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();

        if (upserts.Count > 0)
        {
            using var insert = connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO Files (Path, Title, Artist, Album, DurationSeconds, FileSize, ModifiedTicks, Kind, AddedTicks, Artwork)
                VALUES ($path, $title, $artist, $album, $duration, $size, $modified, $kind, $added, $artwork)
                ON CONFLICT(Path) DO UPDATE SET
                    Title = excluded.Title,
                    Artist = excluded.Artist,
                    Album = excluded.Album,
                    DurationSeconds = excluded.DurationSeconds,
                    FileSize = excluded.FileSize,
                    ModifiedTicks = excluded.ModifiedTicks,
                    Kind = excluded.Kind,
                    Artwork = excluded.Artwork
                """;
            var path = insert.Parameters.Add("$path", SqliteType.Text);
            var title = insert.Parameters.Add("$title", SqliteType.Text);
            var artist = insert.Parameters.Add("$artist", SqliteType.Text);
            var album = insert.Parameters.Add("$album", SqliteType.Text);
            var duration = insert.Parameters.Add("$duration", SqliteType.Real);
            var size = insert.Parameters.Add("$size", SqliteType.Integer);
            var modified = insert.Parameters.Add("$modified", SqliteType.Integer);
            var kind = insert.Parameters.Add("$kind", SqliteType.Integer);
            var added = insert.Parameters.Add("$added", SqliteType.Integer);
            var artwork = insert.Parameters.Add("$artwork", SqliteType.Blob);
            var now = DateTime.UtcNow.Ticks;

            foreach (var entry in upserts)
            {
                path.Value = entry.Path;
                title.Value = entry.Title;
                artist.Value = (object?)entry.Artist ?? DBNull.Value;
                album.Value = (object?)entry.Album ?? DBNull.Value;
                duration.Value = entry.DurationSeconds;
                size.Value = entry.FileSize;
                modified.Value = entry.ModifiedTicks;
                kind.Value = (int)entry.Kind;
                added.Value = entry.AddedTicks > 0 ? entry.AddedTicks : now;
                artwork.Value = (object?)entry.Artwork ?? DBNull.Value;
                insert.ExecuteNonQuery();
            }
        }

        if (deletions.Count > 0)
        {
            using var delete = connection.CreateCommand();
            delete.Transaction = transaction;
            delete.CommandText = "DELETE FROM Files WHERE Path = $path";
            var path = delete.Parameters.Add("$path", SqliteType.Text);
            foreach (var entry in deletions)
            {
                path.Value = entry;
                delete.ExecuteNonQuery();
            }
        }

        transaction.Commit();
    }

    public int Count()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM Files";
        return Convert.ToInt32(command.ExecuteScalar());
    }

    // Indexes written before artwork and added time existed get the columns in place, keeping every row.
    private static void EnsureColumns(SqliteConnection connection)
    {
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "PRAGMA table_info(Files)";
            using var reader = command.ExecuteReader();
            while (reader.Read()) columns.Add(reader.GetString(1));
        }

        if (!columns.Contains("AddedTicks"))
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                ALTER TABLE Files ADD COLUMN AddedTicks INTEGER NOT NULL DEFAULT 0;
                UPDATE Files SET AddedTicks = ModifiedTicks WHERE AddedTicks = 0;
                """;
            command.ExecuteNonQuery();
        }

        if (!columns.Contains("Artwork"))
        {
            using var command = connection.CreateCommand();
            command.CommandText = "ALTER TABLE Files ADD COLUMN Artwork BLOB";
            command.ExecuteNonQuery();
        }
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }
}
