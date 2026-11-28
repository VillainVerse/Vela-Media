using Microsoft.Data.Sqlite;
using VelaMedia.Core.Library;
using VelaMedia.Core.Media;

namespace VelaMedia.Core.Tests;

public sealed class LibraryStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "VelaMediaTests", Guid.NewGuid().ToString("N"));
    private string DbPath => Path.Combine(_directory, "library.db");

    private static LibraryEntry Entry(string path, string title = "Title", string? artist = null, string? album = null,
        long size = 100, long ticks = 1) =>
        new(path, title, artist, album, 123.5, size, ticks, MediaKind.Audio);

    [Fact]
    public void NewStore_StartsEmpty()
    {
        Assert.Empty(new LibraryStore(DbPath).GetAll());
    }

    [Fact]
    public void Apply_RoundTripsEntries()
    {
        var store = new LibraryStore(DbPath);
        var entry = Entry(@"C:\Media\song.mp3", "Song", "Artist", "Album");

        store.Apply([entry], []);

        var saved = Assert.Single(store.GetAll());
        Assert.Equal(entry.Path, saved.Path);
        Assert.Equal(entry.Title, saved.Title);
        Assert.Equal(entry.Artist, saved.Artist);
        Assert.Equal(entry.Album, saved.Album);
        Assert.Equal(entry.DurationSeconds, saved.DurationSeconds);
        Assert.Equal(entry.FileSize, saved.FileSize);
        Assert.Equal(entry.ModifiedTicks, saved.ModifiedTicks);
        Assert.Equal(entry.Kind, saved.Kind);
        Assert.True(saved.AddedTicks > 0);
        Assert.Null(saved.Artwork);
        Assert.Equal(1, store.Count());
    }

    [Fact]
    public void Apply_StoresArtwork()
    {
        var store = new LibraryStore(DbPath);
        byte[] artwork = [1, 2, 3, 4, 5];

        store.Apply([Entry(@"C:\Media\song.mp3") with { Artwork = artwork }], []);

        Assert.Equal(artwork, Assert.Single(store.GetAll()).Artwork);
    }

    [Fact]
    public void Apply_ExistingPath_KeepsFirstAddedTicks()
    {
        var store = new LibraryStore(DbPath);
        store.Apply([Entry(@"C:\Media\song.mp3", "Old")], []);
        var added = Assert.Single(store.GetAll()).AddedTicks;

        store.Apply([Entry(@"C:\Media\song.mp3", "New", ticks: 2)], []);

        Assert.Equal(added, Assert.Single(store.GetAll()).AddedTicks);
    }

    [Fact]
    public void Open_IndexWithoutNewColumns_MigratesInPlace()
    {
        Directory.CreateDirectory(_directory);
        using (var connection = new SqliteConnection($"Data Source={DbPath}"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = $"""
                CREATE TABLE Files (
                    Path TEXT PRIMARY KEY COLLATE NOCASE,
                    Title TEXT NOT NULL,
                    Artist TEXT,
                    Album TEXT,
                    DurationSeconds REAL NOT NULL,
                    FileSize INTEGER NOT NULL,
                    ModifiedTicks INTEGER NOT NULL,
                    Kind INTEGER NOT NULL
                );
                INSERT INTO Files VALUES ('C:\Media\old.mp3', 'Old', NULL, NULL, 60, 10, 42, {(int)MediaKind.Audio});
                """;
            command.ExecuteNonQuery();
        }

        var saved = Assert.Single(new LibraryStore(DbPath).GetAll());
        Assert.Equal("Old", saved.Title);
        Assert.Equal(42, saved.AddedTicks);
        Assert.Null(saved.Artwork);
    }

    [Fact]
    public void Apply_ExistingPath_UpdatesInPlace()
    {
        var store = new LibraryStore(DbPath);
        store.Apply([Entry(@"C:\Media\song.mp3", "Old")], []);

        store.Apply([Entry(@"C:\Media\song.mp3", "New", "Artist", "Album", size: 200, ticks: 2)], []);

        var saved = Assert.Single(store.GetAll());
        Assert.Equal("New", saved.Title);
        Assert.Equal(200, saved.FileSize);
        Assert.Equal(2, saved.ModifiedTicks);
    }

    [Fact]
    public void Apply_PathMatchingIsCaseInsensitive()
    {
        var store = new LibraryStore(DbPath);
        store.Apply([Entry(@"C:\Media\song.mp3", "Old")], []);

        store.Apply([Entry(@"c:\media\SONG.mp3", "New")], []);

        Assert.Equal("New", Assert.Single(store.GetAll()).Title);
    }

    [Fact]
    public void Apply_DeletesPaths()
    {
        var store = new LibraryStore(DbPath);
        store.Apply([Entry(@"C:\Media\a.mp3"), Entry(@"C:\Media\b.mp3")], []);

        store.Apply([], [@"C:\Media\a.mp3"]);

        Assert.Equal(@"C:\Media\b.mp3", Assert.Single(store.GetAll()).Path);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // The test temp folder is disposable.
        }
    }
}

public sealed class LibrarySyncTests
{
    private const string Folder = @"C:\Media";

    private static LibraryEntry Entry(string path, long ticks = 1) =>
        new(path, "Title", null, null, 60, 10, ticks, MediaKind.Audio);

    private static readonly Func<string, bool> AllExist = _ => true;

    [Fact]
    public void Diff_UnchangedScannedFiles_ProduceNoWrites()
    {
        var existing = Entry(@"C:\Media\a.mp3");

        var (upserts, deletions) = LibrarySync.Diff([existing], [], [existing.Path], [Folder], AllExist);

        Assert.Empty(upserts);
        Assert.Empty(deletions);
    }

    [Fact]
    public void Diff_ChangedFiles_AreUpserted()
    {
        var changed = Entry(@"C:\Media\a.mp3", ticks: 2);
        var (upserts, deletions) = LibrarySync.Diff([], [changed], [changed.Path], [Folder], AllExist);

        Assert.Equal([changed], upserts);
        Assert.Empty(deletions);
    }

    [Fact]
    public void Diff_MissingFile_IsDeleted()
    {
        var existing = Entry(@"C:\Media\gone.mp3");

        var (_, deletions) = LibrarySync.Diff([existing], [], [], [Folder], _ => false);

        Assert.Equal([existing.Path], deletions);
    }

    [Fact]
    public void Diff_UnscannedFileThatStillExists_IsKept()
    {
        // A locked or temporarily skipped file should survive a rescan.
        var existing = Entry(@"C:\Media\busy.mp3");

        var (_, deletions) = LibrarySync.Diff([existing], [], [], [Folder], AllExist);

        Assert.Empty(deletions);
    }

    [Fact]
    public void Diff_FileUnderRemovedFolder_IsDeletedEvenIfItExists()
    {
        var existing = Entry(@"C:\Old\a.mp3");

        var (_, deletions) = LibrarySync.Diff([existing], [], [existing.Path], [Folder], AllExist);

        Assert.Equal([existing.Path], deletions);
    }

    [Fact]
    public void Diff_ChangedFileOutsideWatchedFolders_IsNotAdded()
    {
        var changed = Entry(@"C:\Elsewhere\a.mp3");

        var (upserts, _) = LibrarySync.Diff([], [changed], [changed.Path], [Folder], AllExist);

        Assert.Empty(upserts);
    }

    [Fact]
    public void IsUnder_MatchesSubfoldersOnly()
    {
        Assert.True(LibrarySync.IsUnder(@"C:\Media\Albums\a.mp3", Folder));
        Assert.True(LibrarySync.IsUnder(@"c:\media\a.mp3", Folder));
        Assert.False(LibrarySync.IsUnder(@"C:\Media2\a.mp3", Folder));
        Assert.False(LibrarySync.IsUnder(Folder, Folder));
    }
}
