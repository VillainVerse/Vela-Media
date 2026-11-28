using VelaMedia.Core.Media;

namespace VelaMedia.Core.Library;

/// <summary>
/// One indexed media file. <paramref name="ModifiedTicks"/> and <paramref name="FileSize"/> let rescans skip unchanged files;
/// <paramref name="AddedTicks"/> records when the file first entered the index and <paramref name="Artwork"/> holds a small cover thumbnail.
/// </summary>
public sealed record LibraryEntry(
    string Path,
    string Title,
    string? Artist,
    string? Album,
    double DurationSeconds,
    long FileSize,
    long ModifiedTicks,
    MediaKind Kind,
    long AddedTicks = 0,
    byte[]? Artwork = null)
{
    public string Folder => System.IO.Path.GetDirectoryName(Path) ?? "";

    public string FolderName => System.IO.Path.GetFileName(Folder) is { Length: > 0 } name ? name : Folder;

    public string ArtistLabel => string.IsNullOrWhiteSpace(Artist) ? "Unknown artist" : Artist;

    public string AlbumLabel => string.IsNullOrWhiteSpace(Album) ? "Unknown album" : Album;
}
