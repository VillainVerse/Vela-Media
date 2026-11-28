namespace VelaMedia.Core.Media;

/// <summary>A playable source: a local file path or a stream URL.</summary>
public sealed record MediaItem(string Source)
{
    public bool IsStream => Uri.TryCreate(Source, UriKind.Absolute, out var uri) && !uri.IsFile;

    public MediaKind Kind => MediaFileTypes.GetKind(Source);

    public string Title
    {
        get
        {
            if (!IsStream) return Path.GetFileNameWithoutExtension(Source);

            var uri = new Uri(Source);
            var lastSegment = Uri.UnescapeDataString(uri.Segments[^1].Trim('/'));
            return string.IsNullOrEmpty(lastSegment) ? uri.Host : Path.GetFileNameWithoutExtension(lastSegment);
        }
    }
}
