using System.Text.Json;
using System.Text.Json.Serialization;
using VelaMedia.Core.Playback;
using VelaMedia.Core.Playlist;

namespace VelaMedia.Core.Settings;

public sealed class JsonSettingsStore(string filePath) : ISettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VELA-Media", "settings.json");

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(filePath)) return new AppSettings();

            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(filePath), JsonOptions);
            return settings is null ? new AppSettings() : Migrate(settings);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);

        var tempPath = filePath + ".tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(settings with { SchemaVersion = AppSettings.CurrentSchemaVersion }, JsonOptions));
        File.Move(tempPath, filePath, overwrite: true);
    }

    // Upgrade steps for older SchemaVersion values belong here as the settings shape evolves.
    // Schema 1 -> 10 only added fields, which deserialize to their defaults; the rest guards against hand-edited files.
    private static AppSettings Migrate(AppSettings settings)
    {
        var queue = (settings.Queue ?? []).Where(source => !string.IsNullOrWhiteSpace(source)).ToList();
        var customAccent = AccentColorMath.NormalizeHex(settings.CustomAccent);
        var accent = Enum.IsDefined(settings.Accent) ? settings.Accent : AccentColor.Pink;
        if (accent == AccentColor.Custom && customAccent is null) accent = AccentColor.Pink;

        return settings with
        {
            Volume = Math.Clamp(settings.Volume, 0, 100),
            Repeat = Enum.IsDefined(settings.Repeat) ? settings.Repeat : RepeatMode.Off,
            RecentFiles = settings.RecentFiles ?? [],
            ResumePoints = settings.ResumePoints ?? [],
            Theme = Enum.IsDefined(settings.Theme) ? settings.Theme : AppTheme.Dark,
            Accent = accent,
            Style = Enum.IsDefined(settings.Style) ? settings.Style : AppearanceStyle.Aurora,
            Shortcuts = [.. (settings.Shortcuts ?? []).Where(s => Enum.IsDefined(s.Command))],
            PlaybackSpeed = double.IsFinite(settings.PlaybackSpeed)
                ? Math.Clamp(settings.PlaybackSpeed, PlaybackRates.Steps[0], PlaybackRates.Steps[^1])
                : PlaybackRates.Normal,
            MiniPlayer = NormalizeMiniPlayer(settings.MiniPlayer),
            WindowPlacement = NormalizeWindowPlacement(settings.WindowPlacement),
            Queue = queue,
            QueueIndex = queue.Count == 0 ? -1 : Math.Clamp(settings.QueueIndex, -1, queue.Count - 1),
            ScreenshotFolder = string.IsNullOrWhiteSpace(settings.ScreenshotFolder) ? null : settings.ScreenshotFolder,
            LibraryFolders = [.. (settings.LibraryFolders ?? [])
                .Where(folder => !string.IsNullOrWhiteSpace(folder))
                .Distinct(StringComparer.OrdinalIgnoreCase)],
            Visualizer = Enum.IsDefined(settings.Visualizer) ? settings.Visualizer : VisualizerEffect.Bars,
            PreferredAudioLanguage = AccentColorMath.NormalizeLanguage(settings.PreferredAudioLanguage),
            PreferredSubtitleLanguage = AccentColorMath.NormalizeLanguage(settings.PreferredSubtitleLanguage),
            CustomAccent = customAccent,
            HardwareDecoding = Enum.IsDefined(settings.HardwareDecoding) ? settings.HardwareDecoding : HardwareDecodingMode.Auto,
        };
    }

    private static WindowPlacement? NormalizeWindowPlacement(WindowPlacement? placement)
    {
        if (placement is null) return null;
        if (!double.IsFinite(placement.Left) || !double.IsFinite(placement.Top) ||
            !double.IsFinite(placement.Width) || !double.IsFinite(placement.Height) ||
            placement.Width < 200 || placement.Height < 150)
        {
            return null;
        }

        return placement;
    }

    private static MiniPlayerBounds? NormalizeMiniPlayer(MiniPlayerBounds? bounds)
    {
        if (bounds is null) return null;
        if (!double.IsFinite(bounds.Left) || !double.IsFinite(bounds.Top) ||
            !double.IsFinite(bounds.Width) || !double.IsFinite(bounds.Height) ||
            bounds.Width <= 0 || bounds.Height <= 0)
        {
            return null;
        }

        return bounds;
    }
}
