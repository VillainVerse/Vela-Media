using VelaMedia.Core.Media;
using VelaMedia.Core.Settings;

namespace VelaMedia.Core.Playback;

/// <summary>
/// Events may be raised on a background thread; handlers must not block or call back into the engine synchronously.
/// </summary>
public interface IPlaybackEngine : IDisposable
{
    PlaybackState State { get; }
    MediaItem? CurrentMedia { get; }
    TimeSpan Position { get; }
    TimeSpan Duration { get; }
    bool IsSeekable { get; }

    /// <summary>0 to 100.</summary>
    int Volume { get; set; }
    bool IsMuted { get; set; }

    /// <summary>Playback speed multiplier; kept across media.</summary>
    double Rate { get; set; }

    /// <summary>Null follows the source aspect ratio; otherwise a ratio such as "16:9".</summary>
    string? AspectRatio { get; set; }

    /// <summary>0 fits the window; 1.5 zooms to 150%.</summary>
    double Zoom { get; set; }

    /// <summary>Quarter turns (0/90/180/270). Changing it restarts the current media at its position.</summary>
    int Rotation { get; set; }

    VideoDeinterlace Deinterlace { get; set; }

    /// <summary>Applies to media opened afterwards; Auto retries in software once if hardware decoding fails.</summary>
    HardwareDecodingMode HardwareDecoding { get; set; }

    /// <summary>Raised after Auto hardware decoding failed and playback moved to software decoding.</summary>
    event EventHandler? HardwareDecodingFailed;

    /// <summary>Positive values play audio later. Reset to zero by <see cref="Open"/>.</summary>
    TimeSpan AudioDelay { get; set; }

    /// <summary>Positive values show subtitles later. Reset to zero by <see cref="Open"/>.</summary>
    TimeSpan SubtitleDelay { get; set; }

    IReadOnlyList<MediaTrack> AudioTracks { get; }
    IReadOnlyList<MediaTrack> SubtitleTracks { get; }

    /// <summary>Selected track id, or <see cref="MediaTrack.None"/>.</summary>
    int AudioTrack { get; }
    int SubtitleTrack { get; }

    event EventHandler<PlaybackState>? StateChanged;
    event EventHandler<TimeSpan>? PositionChanged;
    event EventHandler<TimeSpan>? DurationChanged;

    /// <summary>Raised when tracks are added, removed or selected.</summary>
    event EventHandler? TracksChanged;

    void Open(MediaItem item, TimeSpan startAt = default);
    void Play();
    void Pause();
    void TogglePlayPause();
    void Stop();
    void Seek(TimeSpan position);
    void SelectAudioTrack(int id);

    /// <summary>Pass <see cref="MediaTrack.None"/> to turn subtitles off.</summary>
    void SelectSubtitleTrack(int id);

    /// <summary>Loads an external subtitle file into the current media and selects it.</summary>
    bool AddSubtitleFile(string path);

    /// <summary>Writes the current video frame to <paramref name="path"/> (PNG). False if the frame can't be taken.</summary>
    bool TakeSnapshot(string path);

    /// <summary>
    /// Gives the engine a window handle it can render hover thumbnails into. The window is never shown;
    /// libvlc needs one to produce frames for <see cref="CaptureThumbnailAsync"/>.
    /// </summary>
    void AttachThumbnailWindow(IntPtr hwnd);

    /// <summary>
    /// Decodes <paramref name="item"/> around <paramref name="position"/> and writes a still frame to
    /// <paramref name="path"/>. Runs on a hidden player, so it never disturbs playback.
    /// </summary>
    Task<bool> CaptureThumbnailAsync(MediaItem item, TimeSpan position, string path, CancellationToken cancellationToken = default);
}
