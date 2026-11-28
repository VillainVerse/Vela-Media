namespace VelaMedia.Core.Media;

public static class MediaFileTypes
{
    public static IReadOnlySet<string> VideoExtensions { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".webm", ".flv", ".m4v",
        ".mpg", ".mpeg", ".ts", ".m2ts", ".mts", ".3gp", ".ogv", ".vob",
    };

    public static IReadOnlySet<string> AudioExtensions { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".flac", ".wav", ".aac", ".m4a", ".ogg", ".oga", ".opus",
        ".wma", ".aiff", ".aif", ".ape", ".wv", ".mka", ".ac3", ".dts",
    };

    public static IReadOnlySet<string> SubtitleExtensions { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".srt", ".ass", ".ssa", ".vtt", ".sub", ".idx", ".smi",
    };

    public static MediaKind GetKind(string pathOrUri)
    {
        var extension = Path.GetExtension(StripQuery(pathOrUri));
        if (VideoExtensions.Contains(extension)) return MediaKind.Video;
        if (AudioExtensions.Contains(extension)) return MediaKind.Audio;
        return MediaKind.Unknown;
    }

    public static bool IsSupported(string pathOrUri) => GetKind(pathOrUri) != MediaKind.Unknown;

    public static bool IsSubtitle(string path) => SubtitleExtensions.Contains(Path.GetExtension(path));

    public static string BuildDialogFilter()
    {
        var all = VideoExtensions.Concat(AudioExtensions);
        return $"Media files|{Patterns(all)}|Video files|{Patterns(VideoExtensions)}|Audio files|{Patterns(AudioExtensions)}|All files|*.*";
    }

    public static string BuildSubtitleDialogFilter() => $"Subtitle files|{Patterns(SubtitleExtensions)}|All files|*.*";

    private static string Patterns(IEnumerable<string> extensions) => string.Join(";", extensions.Order().Select(e => "*" + e));

    private static string StripQuery(string value)
    {
        var index = value.IndexOfAny(['?', '#']);
        return index >= 0 && Uri.IsWellFormedUriString(value, UriKind.Absolute) ? value[..index] : value;
    }
}
