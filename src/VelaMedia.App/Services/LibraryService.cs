using System.IO;
using VelaMedia.App.Metadata;
using VelaMedia.Core.Library;
using VelaMedia.Core.Media;

namespace VelaMedia.App.Services;

public readonly record struct LibraryScanResult(int Total, int Added, int Removed);

/// <summary>Scans watched folders into the SQLite index, reusing rows whose size and timestamp haven't changed.</summary>
public sealed class LibraryService(LibraryStore store, MediaMetadataReader metadata)
{
    public IReadOnlyList<LibraryEntry> Load() => store.GetAll();

    public Task<LibraryScanResult> ScanAsync(IReadOnlyList<string> folders, CancellationToken cancellationToken = default) =>
        Task.Run(() => Scan(folders, cancellationToken), cancellationToken);

    /// <summary>Drops every index row below a folder, for when the folder leaves the watch list.</summary>
    public void RemoveFolder(string folder)
    {
        var paths = store.GetAll()
            .Where(entry => LibrarySync.IsUnder(entry.Path, folder))
            .Select(entry => entry.Path)
            .ToList();
        store.Apply([], paths);
    }

    private LibraryScanResult Scan(IReadOnlyList<string> folders, CancellationToken cancellationToken)
    {
        var existing = store.GetAll();
        var known = existing.ToDictionary(entry => entry.Path, StringComparer.OrdinalIgnoreCase);
        var scannedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var changed = new List<LibraryEntry>();

        foreach (var folder in folders)
        {
            if (!Directory.Exists(folder)) continue;

            try
            {
                var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
                foreach (var path in Directory.EnumerateFiles(folder, "*", options))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (!MediaFileTypes.IsSupported(path)) continue;

                    string fullPath;
                    long size, modified;
                    try
                    {
                        fullPath = Path.GetFullPath(path);
                        var info = new FileInfo(fullPath);
                        size = info.Length;
                        modified = info.LastWriteTimeUtc.Ticks;
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
                    {
                        continue;
                    }

                    if (!scannedPaths.Add(fullPath)) continue;
                    if (known.TryGetValue(fullPath, out var old) && old.FileSize == size && old.ModifiedTicks == modified) continue;

                    var tags = metadata.Read(fullPath);
                    var artwork = tags.HasArtwork ? metadata.LoadArtworkThumbnail(fullPath) : null;
                    changed.Add(new LibraryEntry(
                        fullPath,
                        tags.Title ?? Path.GetFileNameWithoutExtension(fullPath),
                        tags.Artist,
                        tags.Album,
                        tags.Duration.TotalSeconds,
                        size,
                        modified,
                        MediaFileTypes.GetKind(fullPath),
                        Artwork: artwork));
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                // A folder that can't be enumerated keeps its cached rows; the next scan retries it.
            }
        }

        var (upserts, deletions) = LibrarySync.Diff(existing, changed, scannedPaths, folders, File.Exists);
        store.Apply(upserts, deletions);
        return new LibraryScanResult(scannedPaths.Count, upserts.Count, deletions.Count);
    }
}
