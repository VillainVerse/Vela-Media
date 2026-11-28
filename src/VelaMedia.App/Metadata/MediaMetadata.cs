namespace VelaMedia.App.Metadata;

/// <summary>Tags and embedded cover art read from a file, independent of the playback engine.</summary>
public sealed record MediaMetadata(string? Title, string? Artist, string? Album, bool HasArtwork, TimeSpan Duration);
