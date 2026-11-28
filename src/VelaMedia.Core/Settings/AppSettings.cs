using VelaMedia.Core.Input;
using VelaMedia.Core.Playback;
using VelaMedia.Core.Playlist;
using VelaMedia.Core.Session;

namespace VelaMedia.Core.Settings;

public sealed record AppSettings
{
    public const int CurrentSchemaVersion = 13;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    public int Volume { get; init; } = 80;
    public bool IsMuted { get; init; }
    public string? LastOpenFolder { get; init; }

    // Added in schema 2.
    public bool Shuffle { get; init; }
    public RepeatMode Repeat { get; init; }
    public IReadOnlyList<string> RecentFiles { get; init; } = [];
    public IReadOnlyList<ResumePoint> ResumePoints { get; init; } = [];

    // Added in schema 3. Empty shortcuts mean every command keeps its default key.
    public AppTheme Theme { get; init; } = AppTheme.Dark;
    public IReadOnlyList<Shortcut> Shortcuts { get; init; } = [];

    // Added in schema 4. The default follows the app icon's pink play blade.
    public AccentColor Accent { get; init; } = AccentColor.Pink;

    // Added in schema 5. Aurora is the look the app ships with now; Classic keeps the old one available.
    public AppearanceStyle Style { get; init; } = AppearanceStyle.Aurora;

    // Added in schema 6. The speed carries over between files and sessions; mini bounds are null until the mini player is used.
    public double PlaybackSpeed { get; init; } = PlaybackRates.Normal;
    public MiniPlayerBounds? MiniPlayer { get; init; }

    // Added in schema 7. Null until the window has been closed once.
    public WindowPlacement? WindowPlacement { get; init; }

    // Added in schema 8. The queue reopens on launch without playing; a null screenshot folder saves shots beside the media.
    public IReadOnlyList<string> Queue { get; init; } = [];
    public int QueueIndex { get; init; } = -1;
    public string? ScreenshotFolder { get; init; }

    // Added in schema 9. Folders scanned into the library index; empty until the user adds one.
    public IReadOnlyList<string> LibraryFolders { get; init; } = [];

    // Added in schema 10. Renders the main window without the system title bar; the mini player is always chrome-less.
    public bool Borderless { get; init; }

    // Added in schema 11. The effect drawn behind the audio view, including videos playing audio-only.
    public VisualizerEffect Visualizer { get; init; } = VisualizerEffect.Bars;

    // Added in schema 12. ISO language codes the player picks automatically on new files; null means no preference.
    // The custom accent is a #RRGGBB colour used when Accent is Custom.
    public string? PreferredAudioLanguage { get; init; }
    public string? PreferredSubtitleLanguage { get; init; }
    public string? CustomAccent { get; init; }

    // Added in schema 13. Auto uses libvlc's hardware decoding with a software retry; Off always decodes in software.
    public HardwareDecodingMode HardwareDecoding { get; init; } = HardwareDecodingMode.Auto;
}
