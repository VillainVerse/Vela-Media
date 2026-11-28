namespace VelaMedia.Core.Library;

/// <summary>
/// Decides what an index scan adds and removes. Pure so the pruning rules stay testable without a database.
/// Files that vanished are dropped; files under a folder that is no longer watched are dropped even if they still exist.
/// </summary>
public static class LibrarySync
{
    public static (IReadOnlyList<LibraryEntry> Upserts, IReadOnlyList<string> Deletions) Diff(
        IEnumerable<LibraryEntry> existing,
        IEnumerable<LibraryEntry> changed,
        IEnumerable<string> scannedPaths,
        IEnumerable<string> watchedFolders,
        Func<string, bool> fileExists)
    {
        var scanned = scannedPaths.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var folders = watchedFolders.ToList();

        var upserts = changed.Where(entry => IsUnderAny(entry.Path, folders)).ToList();
        var upsertPaths = upserts.Select(entry => entry.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var deletions = existing
            .Where(entry => !upsertPaths.Contains(entry.Path))
            .Where(entry => !IsUnderAny(entry.Path, folders) || (!scanned.Contains(entry.Path) && !fileExists(entry.Path)))
            .Select(entry => entry.Path)
            .ToList();

        return (upserts, deletions);
    }

    public static bool IsUnderAny(string path, IReadOnlyList<string> folders) =>
        folders.Any(folder => IsUnder(path, folder));

    /// <summary>True when <paramref name="path"/> sits below <paramref name="folder"/> (the folder itself is not included).</summary>
    public static bool IsUnder(string path, string folder)
    {
        try
        {
            var root = Path.GetFullPath(folder)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return Path.GetFullPath(path).StartsWith(root, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }
}
