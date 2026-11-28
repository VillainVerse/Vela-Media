using VelaMedia.Core.Logging;

namespace VelaMedia.Core.Media;

public static class MediaSources
{
    /// <summary>Makes a command-line or dropped source absolute: relative paths resolve against the current directory and file URIs become paths.</summary>
    public static string Normalize(string source)
    {
        if (Uri.TryCreate(source, UriKind.Absolute, out var uri))
        {
            if (!uri.IsFile) return source;
            source = uri.LocalPath;
        }

        try
        {
            return Path.GetFullPath(source);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return source;
        }
    }

    /// <summary>
    /// Turns paths into playable sources. Folders expand to their supported files (recursively, in natural order).
    /// Top-level files are kept even with an unknown extension unless <paramref name="supportedFilesOnly"/> is set.
    /// </summary>
    public static IReadOnlyList<string> Expand(IEnumerable<string> paths, bool supportedFilesOnly)
    {
        var result = new List<string>();
        foreach (var raw in paths)
        {
            var source = Normalize(raw);
            if (Directory.Exists(source)) result.AddRange(EnumerateFolder(source));
            else if (!supportedFilesOnly || MediaFileTypes.IsSupported(source)) result.Add(source);
        }
        return result;
    }

    /// <summary>Expands on a pool thread so a large dropped tree cannot freeze the window.</summary>
    public static Task<IReadOnlyList<string>> ExpandAsync(IEnumerable<string> paths, bool supportedFilesOnly,
        CancellationToken cancellationToken = default)
    {
        var snapshot = paths.ToList();
        return Task.Run<IReadOnlyList<string>>(() =>
        {
            try
            {
                return Expand(snapshot, supportedFilesOnly);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                AppLog.Default.Warning($"Scanning dropped sources failed: {ex.Message}");
                return [];
            }
        }, cancellationToken);
    }

    private static IEnumerable<string> EnumerateFolder(string folder)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        return Directory.EnumerateFiles(folder, "*", options)
            .Where(MediaFileTypes.IsSupported)
            .Order(NaturalStringComparer.Instance);
    }
}
