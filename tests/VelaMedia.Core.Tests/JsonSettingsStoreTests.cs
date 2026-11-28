using VelaMedia.Core.Input;
using VelaMedia.Core.Playlist;
using VelaMedia.Core.Session;
using VelaMedia.Core.Settings;

namespace VelaMedia.Core.Tests;

public sealed class JsonSettingsStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "VelaMediaTests", Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(_directory, "settings.json");

    [Fact]
    public void Load_WhenFileMissing_ReturnsDefaults()
    {
        Assert.Equivalent(new AppSettings(), new JsonSettingsStore(FilePath).Load(), strict: true);
    }

    [Fact]
    public void SaveThenLoad_RoundTrips()
    {
        var store = new JsonSettingsStore(FilePath);
        var settings = new AppSettings
        {
            Volume = 35,
            IsMuted = true,
            LastOpenFolder = @"D:\Movies",
            Shuffle = true,
            Repeat = RepeatMode.One,
            RecentFiles = [@"D:\Movies\a.mkv"],
            ResumePoints = [new ResumePoint(@"D:\Movies\a.mkv", 123.4)],
        };

        store.Save(settings);

        Assert.Equivalent(settings, store.Load(), strict: true);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsAppearanceAndShortcutOverrides()
    {
        var store = new JsonSettingsStore(FilePath);
        var settings = new AppSettings
        {
            Theme = AppTheme.Mocha,
            Accent = AccentColor.Rose,
            Style = AppearanceStyle.Neo,
            Shortcuts = [new Shortcut(PlayerCommand.ToggleMute, 0x4D, ShortcutModifiers.Control | ShortcutModifiers.Shift)],
        };

        store.Save(settings);

        Assert.Equivalent(settings, store.Load(), strict: true);
    }

    [Fact]
    public void Load_SchemaV4File_DefaultsToAuroraStyle()
    {
        WriteSettings("""{ "SchemaVersion": 4, "Theme": "Moss", "Accent": "Teal" }""");

        var settings = new JsonSettingsStore(FilePath).Load();

        Assert.Equal(AppTheme.Moss, settings.Theme);
        Assert.Equal(AccentColor.Teal, settings.Accent);
        Assert.Equal(AppearanceStyle.Aurora, settings.Style);
    }

    [Fact]
    public void Load_UnknownStyle_FallsBackToAurora()
    {
        WriteSettings("""{ "Style": 9 }""");

        Assert.Equal(AppearanceStyle.Aurora, new JsonSettingsStore(FilePath).Load().Style);
    }

    [Fact]
    public void Load_SchemaV3File_DefaultsToPinkAccent()
    {
        WriteSettings("""{ "SchemaVersion": 3, "Theme": "Light" }""");

        var settings = new JsonSettingsStore(FilePath).Load();

        Assert.Equal(AppTheme.Light, settings.Theme);
        Assert.Equal(AccentColor.Pink, settings.Accent);
    }

    [Fact]
    public void Load_SavedVioletAccent_IsKept()
    {
        WriteSettings("""{ "SchemaVersion": 10, "Accent": "Violet" }""");

        Assert.Equal(AccentColor.Violet, new JsonSettingsStore(FilePath).Load().Accent);
    }

    [Fact]
    public void Load_UnknownThemeAndAccent_FallBackToDefaults()
    {
        WriteSettings("""{ "Theme": "Solarized", "Accent": "Saffron" }""");

        var settings = new JsonSettingsStore(FilePath).Load();

        Assert.Equal(AppTheme.Dark, settings.Theme);
        Assert.Equal(AccentColor.Pink, settings.Accent);
    }

    [Fact]
    public void Load_SchemaV2File_DefaultsToDarkThemeAndNoOverrides()
    {
        WriteSettings("""{ "SchemaVersion": 2, "Volume": 30, "Repeat": "All" }""");

        var settings = new JsonSettingsStore(FilePath).Load();

        Assert.Equal(30, settings.Volume);
        Assert.Equal(RepeatMode.All, settings.Repeat);
        Assert.Equal(AppTheme.Dark, settings.Theme);
        Assert.Empty(settings.Shortcuts);
    }

    [Fact]
    public void Load_UnknownShortcutCommand_IsDropped()
    {
        WriteSettings("""
            { "Shortcuts": [ { "Command": 99, "Key": 77, "Modifiers": 0 },
                             { "Command": 10, "Key": 77, "Modifiers": 2 } ] }
            """);

        var shortcut = Assert.Single(new JsonSettingsStore(FilePath).Load().Shortcuts);
        Assert.Equal(PlayerCommand.ToggleFullscreen, shortcut.Command);
    }

    [Fact]
    public void Load_WhenFileCorrupt_ReturnsDefaults()
    {
        WriteSettings("{ not json");

        Assert.Equivalent(new AppSettings(), new JsonSettingsStore(FilePath).Load(), strict: true);
    }

    [Fact]
    public void Load_ClampsOutOfRangeVolume()
    {
        WriteSettings("""{ "Volume": 400 }""");

        Assert.Equal(100, new JsonSettingsStore(FilePath).Load().Volume);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsSpeedAndMiniPlayerBounds()
    {
        var store = new JsonSettingsStore(FilePath);
        var settings = new AppSettings
        {
            PlaybackSpeed = 1.5,
            MiniPlayer = new MiniPlayerBounds(120, 340, 480, 300),
        };

        store.Save(settings);
        var loaded = store.Load();

        Assert.Equal(1.5, loaded.PlaybackSpeed);
        Assert.Equal(new MiniPlayerBounds(120, 340, 480, 300), loaded.MiniPlayer);
    }

    [Fact]
    public void Load_SchemaV5File_DefaultsSpeedAndMiniBounds()
    {
        WriteSettings("""{ "SchemaVersion": 5, "Style": "Neo" }""");

        var settings = new JsonSettingsStore(FilePath).Load();

        Assert.Equal(1.0, settings.PlaybackSpeed);
        Assert.Null(settings.MiniPlayer);
    }

    [Fact]
    public void Load_ClampsOutOfRangePlaybackSpeed()
    {
        WriteSettings("""{ "PlaybackSpeed": 12 }""");
        Assert.Equal(3.0, new JsonSettingsStore(FilePath).Load().PlaybackSpeed);

        WriteSettings("""{ "PlaybackSpeed": 0.01 }""");
        Assert.Equal(0.25, new JsonSettingsStore(FilePath).Load().PlaybackSpeed);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsWindowPlacement()
    {
        var store = new JsonSettingsStore(FilePath);
        store.Save(new AppSettings { WindowPlacement = new WindowPlacement(120, 80, 1200, 760, IsMaximized: true) });

        Assert.Equal(new WindowPlacement(120, 80, 1200, 760, IsMaximized: true), store.Load().WindowPlacement);
    }

    [Fact]
    public void Load_SchemaV6File_DefaultsWindowPlacement()
    {
        WriteSettings("""{ "SchemaVersion": 6, "PlaybackSpeed": 1.25 }""");

        var settings = new JsonSettingsStore(FilePath).Load();

        Assert.Null(settings.WindowPlacement);
        Assert.Equal(1.25, settings.PlaybackSpeed);
    }

    [Fact]
    public void Load_InvalidWindowPlacement_IsDropped()
    {
        WriteSettings("""{ "WindowPlacement": { "Left": 0, "Top": 0, "Width": 10, "Height": 760 } }""");

        Assert.Null(new JsonSettingsStore(FilePath).Load().WindowPlacement);
    }

    [Fact]
    public void Load_InvalidMiniPlayerBounds_AreDropped()
    {
        WriteSettings("""{ "MiniPlayer": { "Left": 0, "Top": 0, "Width": 0, "Height": -4 } }""");

        Assert.Null(new JsonSettingsStore(FilePath).Load().MiniPlayer);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsQueueAndScreenshotFolder()
    {
        var store = new JsonSettingsStore(FilePath);
        var settings = new AppSettings
        {
            Queue = [@"D:\Movies\a.mkv", @"D:\Movies\b.mkv"],
            QueueIndex = 1,
            ScreenshotFolder = @"D:\Shots",
        };

        store.Save(settings);
        var loaded = store.Load();

        Assert.Equal([@"D:\Movies\a.mkv", @"D:\Movies\b.mkv"], loaded.Queue);
        Assert.Equal(1, loaded.QueueIndex);
        Assert.Equal(@"D:\Shots", loaded.ScreenshotFolder);
    }

    [Fact]
    public void Load_SchemaV7File_DefaultsQueueAndScreenshotFolder()
    {
        WriteSettings("""{ "SchemaVersion": 7, "Volume": 44 }""");

        var settings = new JsonSettingsStore(FilePath).Load();

        Assert.Empty(settings.Queue);
        Assert.Equal(-1, settings.QueueIndex);
        Assert.Null(settings.ScreenshotFolder);
    }

    [Fact]
    public void Load_QueueIndexOutOfRange_IsClamped()
    {
        WriteSettings("""{ "Queue": [ "a", "b" ], "QueueIndex": 9 }""");
        Assert.Equal(1, new JsonSettingsStore(FilePath).Load().QueueIndex);

        WriteSettings("""{ "Queue": [], "QueueIndex": 3 }""");
        Assert.Equal(-1, new JsonSettingsStore(FilePath).Load().QueueIndex);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsLibraryFolders()
    {
        var store = new JsonSettingsStore(FilePath);
        store.Save(new AppSettings { LibraryFolders = [@"D:\Music", @"D:\Movies"] });

        Assert.Equal([@"D:\Music", @"D:\Movies"], store.Load().LibraryFolders);
    }

    [Fact]
    public void Load_SchemaV8File_DefaultsLibraryFolders()
    {
        WriteSettings("""{ "SchemaVersion": 8, "ScreenshotFolder": "D:\\Shots" }""");

        var settings = new JsonSettingsStore(FilePath).Load();

        Assert.Empty(settings.LibraryFolders);
        Assert.Equal(@"D:\Shots", settings.ScreenshotFolder);
    }

    [Fact]
    public void Load_DuplicateOrBlankLibraryFolders_AreRepaired()
    {
        WriteSettings("""{ "LibraryFolders": [ "D:\\Music", "", "  ", "d:\\music", "D:\\Movies" ] }""");

        Assert.Equal([@"D:\Music", @"D:\Movies"], new JsonSettingsStore(FilePath).Load().LibraryFolders);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsBorderless()
    {
        var store = new JsonSettingsStore(FilePath);
        store.Save(new AppSettings { Borderless = true });

        Assert.True(store.Load().Borderless);
    }

    [Fact]
    public void Load_SchemaV9File_DefaultsBorderlessOff()
    {
        WriteSettings("""{ "SchemaVersion": 9, "LibraryFolders": [ "D:\\Music" ] }""");

        var settings = new JsonSettingsStore(FilePath).Load();

        Assert.False(settings.Borderless);
        Assert.Equal([@"D:\Music"], settings.LibraryFolders);
    }

    [Fact]
    public void Load_SchemaV10File_DefaultsVisualizerToBars()
    {
        WriteSettings("""{ "SchemaVersion": 10, "Borderless": true }""");

        var settings = new JsonSettingsStore(FilePath).Load();

        Assert.True(settings.Borderless);
        Assert.Equal(VisualizerEffect.Bars, settings.Visualizer);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsVisualizer()
    {
        var store = new JsonSettingsStore(FilePath);
        store.Save(new AppSettings { Visualizer = VisualizerEffect.ShuffleMix });

        Assert.Equal(VisualizerEffect.ShuffleMix, store.Load().Visualizer);
    }

    [Fact]
    public void Load_UnknownVisualizer_FallsBackToBars()
    {
        WriteSettings("""{ "Visualizer": "Plasma" }""");

        Assert.Equal(VisualizerEffect.Bars, new JsonSettingsStore(FilePath).Load().Visualizer);
    }

    [Fact]
    public void Load_SchemaV1File_KeepsValuesAndFillsNewDefaults()
    {
        WriteSettings("""{ "SchemaVersion": 1, "Volume": 44, "IsMuted": false, "LastOpenFolder": "C:\\Videos" }""");

        var settings = new JsonSettingsStore(FilePath).Load();

        Assert.Equal(44, settings.Volume);
        Assert.Equal(@"C:\Videos", settings.LastOpenFolder);
        Assert.Equal(RepeatMode.Off, settings.Repeat);
        Assert.Empty(settings.RecentFiles);
        Assert.Empty(settings.ResumePoints);
    }

    [Fact]
    public void Load_NullListsAndUnknownRepeat_AreRepaired()
    {
        WriteSettings("""{ "Repeat": 9, "RecentFiles": null, "ResumePoints": null }""");

        var settings = new JsonSettingsStore(FilePath).Load();

        Assert.Equal(RepeatMode.Off, settings.Repeat);
        Assert.Empty(settings.RecentFiles);
        Assert.Empty(settings.ResumePoints);
    }

    [Fact]
    public void Save_WritesCurrentSchemaVersionAndReadableEnums()
    {
        new JsonSettingsStore(FilePath).Save(new AppSettings { SchemaVersion = 1, Repeat = RepeatMode.All });

        var json = File.ReadAllText(FilePath);
        Assert.Contains($"\"SchemaVersion\": {AppSettings.CurrentSchemaVersion}", json);
        Assert.Contains("\"Repeat\": \"All\"", json);
    }

    [Fact]
    public void Load_SchemaV11File_DefaultsLanguageAndCustomAccent()
    {
        WriteSettings("""{ "SchemaVersion": 11, "Theme": "Moss", "Visualizer": "Ring" }""");

        var settings = new JsonSettingsStore(FilePath).Load();

        Assert.Equal(AppTheme.Moss, settings.Theme);
        Assert.Equal(VisualizerEffect.Ring, settings.Visualizer);
        Assert.Null(settings.PreferredAudioLanguage);
        Assert.Null(settings.PreferredSubtitleLanguage);
        Assert.Null(settings.CustomAccent);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsLanguagePreferencesAndCustomAccent()
    {
        var store = new JsonSettingsStore(FilePath);
        var settings = new AppSettings
        {
            Accent = AccentColor.Custom,
            CustomAccent = "#4F9D6B",
            PreferredAudioLanguage = "eng",
            PreferredSubtitleLanguage = "fre",
        };

        store.Save(settings);

        Assert.Equivalent(settings, store.Load(), strict: true);
    }

    [Fact]
    public void Load_CustomAccentWithoutValidColor_DropsBackToPink()
    {
        WriteSettings("""{ "Accent": "Custom", "CustomAccent": "not-a-colour" }""");

        var settings = new JsonSettingsStore(FilePath).Load();

        Assert.Equal(AccentColor.Pink, settings.Accent);
        Assert.Null(settings.CustomAccent);
    }

    [Fact]
    public void Load_LanguageCodes_AreNormalizedOrDropped()
    {
        WriteSettings("""{ "PreferredAudioLanguage": " ENG ", "PreferredSubtitleLanguage": "english" }""");

        var settings = new JsonSettingsStore(FilePath).Load();

        Assert.Equal("eng", settings.PreferredAudioLanguage);
        Assert.Null(settings.PreferredSubtitleLanguage);
    }

    [Fact]
    public void Load_SchemaV12File_DefaultsHardwareDecodingToAuto()
    {
        WriteSettings("""{ "SchemaVersion": 12, "PreferredAudioLanguage": "jpn" }""");

        var settings = new JsonSettingsStore(FilePath).Load();

        Assert.Equal(HardwareDecodingMode.Auto, settings.HardwareDecoding);
        Assert.Equal("jpn", settings.PreferredAudioLanguage);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsHardwareDecoding()
    {
        var store = new JsonSettingsStore(FilePath);
        store.Save(new AppSettings { HardwareDecoding = HardwareDecodingMode.Off });

        Assert.Equal(HardwareDecodingMode.Off, store.Load().HardwareDecoding);
    }

    [Fact]
    public void Load_UnknownHardwareDecoding_FallsBackToAuto()
    {
        WriteSettings("""{ "HardwareDecoding": "Magical" }""");

        Assert.Equal(HardwareDecodingMode.Auto, new JsonSettingsStore(FilePath).Load().HardwareDecoding);
    }

    private void WriteSettings(string json)
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(FilePath, json);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
    }
}
