namespace VelaMedia.Core.Playback;

/// <summary>An audio or subtitle stream of the current media. <see cref="Id"/> is engine-specific.</summary>
/// <param name="Language">ISO 639 code reported by the container, or null when unknown.</param>
public sealed record MediaTrack(int Id, string Name, string? Language = null)
{
    /// <summary>Track id meaning "no track selected", e.g. subtitles off.</summary>
    public const int None = -1;
}
