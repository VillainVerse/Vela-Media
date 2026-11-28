using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VelaMedia.App.Input;
using VelaMedia.App.Metadata;
using VelaMedia.App.Services;
using VelaMedia.Core.Formatting;
using VelaMedia.Core.Input;
using VelaMedia.Core.Library;
using VelaMedia.Core.Logging;
using VelaMedia.Core.Media;
using VelaMedia.Core.Playback;
using VelaMedia.Core.Playlist;
using VelaMedia.Core.Session;
using VelaMedia.Core.Settings;

namespace VelaMedia.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private const string AppName = "VELA-Media";
    private const int VolumeStep = 5;
    private const int WelcomeRecentCount = 5;
    private const long ShellBatchWindowMs = 1500;
    private static readonly TimeSpan SmallSeek = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan LargeSeek = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan PreviousRestartThreshold = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan ToastDuration = TimeSpan.FromSeconds(2.5);
    private static readonly TimeSpan ToastActionDuration = TimeSpan.FromSeconds(6);
    private static readonly TimeSpan DelayStep = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan ShuffleVisualizerPeriod = TimeSpan.FromSeconds(15);
    private static readonly VisualizerEffect[] ShuffleVisualizers =
        [VisualizerEffect.Bars, VisualizerEffect.Ring, VisualizerEffect.Wave, VisualizerEffect.Orbits];
    private static readonly VisualizerEffect[] VisualizerCycle =
        [VisualizerEffect.Off, .. ShuffleVisualizers, VisualizerEffect.ShuffleMix];

    private readonly IPlaybackEngine _engine;
    private readonly ISettingsStore _settingsStore;
    private readonly IFileDialogService _fileDialog;
    private readonly ThemeManager _themeManager;
    private readonly MediaMetadataReader _metadataReader;
    private readonly LibraryService _library;
    private readonly SpectrumSource _spectrumSource;
    private readonly HudBridge _hudBridge;
    private readonly LibraryWatcher _watcher = new();
    private readonly Dispatcher _dispatcher;
    private readonly PlayQueue _queue = new();
    private readonly ResumeTracker _resume;
    private readonly RecentFiles _recent;
    private readonly DispatcherTimer _toastTimer;
    private readonly DispatcherTimer _visualizerShuffleTimer;
    private VisualizerEffect _shuffleVisualizer = VisualizerEffect.Bars;
    private int _shuffleIndex;
    private int _spectrumUpdateQueued;
    private string? _lastOpenFolder;
    private bool _isApplyingEnginePosition;
    private int _consecutiveErrors;
    private long _lastShellOpenTicks = -ShellBatchWindowMs;
    private int _isTracksRefreshQueued;
    private bool _scanQueued;
    private int _metadataVersion;
    private Action? _onToastAction;

    // Seek-bar previews: one still per 10s bucket, decoded on a hidden window so playback is untouched.
    private const int PreviewBucketSeconds = 10;
    private const int PreviewWidth = 320;
    private readonly Dictionary<(string Source, int Bucket), BitmapSource> _previewCache = [];
    private HwndSource? _thumbnailHost;

    // Added subtitles and per-file choices that should come back when the same file replays.
    private readonly List<string> _addedSubtitles = [];
    private string? _preferredAudioLanguage;
    private string? _preferredSubtitleLanguage;
    private SceneState? _pendingScene;
    private bool _pendingLanguagePrefs;
    private int _sceneRestoreAttempts;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WindowTitle), nameof(HasMedia), nameof(IsAudioOnly), nameof(IsVideoVisible),
        nameof(AudioTitle), nameof(CanToggleAudioOnly), nameof(IsAudioOnlyToggleActive), nameof(IsVisualizerActive))]
    private MediaItem? _currentMedia;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPlaying), nameof(IsVideoVisible), nameof(PlayIcon), nameof(IsVisualizerActive))]
    private PlaybackState _state;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PositionText))]
    private double _positionSeconds;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DurationText), nameof(SeekMaximum))]
    private double _durationSeconds;

    [ObservableProperty]
    private int _volume;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MuteIcon))]
    private bool _isMuted;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FullscreenIcon))]
    private bool _isFullscreen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAudioOnly), nameof(IsVideoVisible), nameof(IsVisualizerActive))]
    private bool _isMiniPlayer;

    // Added for videos: watches them with the now-playing panel instead of the picture.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAudioOnly), nameof(IsVideoVisible), nameof(IsAudioOnlyToggleActive),
        nameof(IsVisualizerActive))]
    private bool _isAudioOnlyView;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EffectiveVisualizer), nameof(VisualizerLabel), nameof(IsVisualizerActive))]
    private VisualizerEffect _visualizer = VisualizerEffect.Bars;

    [ObservableProperty]
    private float[]? _spectrum;

    [ObservableProperty]
    private bool _borderless;

    [ObservableProperty]
    private AppTheme _theme;

    [ObservableProperty]
    private AccentColor _accent;

    [ObservableProperty]
    private string? _customAccent;

    [ObservableProperty]
    private AppearanceStyle _style;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AudioTitle))]
    private MediaMetadata? _metadata;

    [ObservableProperty]
    private BitmapSource? _coverArt;

    [ObservableProperty]
    private string? _toastAction;

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    private string? _toastMessage;

    [ObservableProperty]
    private bool _isShuffled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RepeatIcon), nameof(IsRepeatOn))]
    private RepeatMode _repeat;

    [ObservableProperty]
    private bool _isQueueVisible;

    [ObservableProperty]
    private IReadOnlyList<RecentEntry> _welcomeRecentEntries = [];

    [ObservableProperty]
    private IReadOnlyList<MediaTrack> _audioTracks = [];

    [ObservableProperty]
    private IReadOnlyList<MediaTrack> _subtitleTracks = [];

    [ObservableProperty]
    private int _audioTrack = MediaTrack.None;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSubtitleOn))]
    private int _subtitleTrack = MediaTrack.None;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RateText), nameof(IsNormalRate), nameof(IsRateCustom))]
    private double _rate = PlaybackRates.Normal;

    [ObservableProperty]
    private TimeSpan _audioDelay;

    [ObservableProperty]
    private TimeSpan _subtitleDelay;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AspectRatioLabel))]
    private string? _aspectRatio;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ZoomLabel))]
    private double _zoom;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RotationLabel))]
    private int _rotation;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DeinterlaceLabel))]
    private VideoDeinterlace _deinterlace;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHardwareDecodingOn))]
    private HardwareDecodingMode _hardwareDecoding = HardwareDecodingMode.Auto;

    [ObservableProperty]
    private bool _isLibraryVisible;

    [ObservableProperty]
    private bool _isLibraryScanning;

    [ObservableProperty]
    private string _librarySearch = "";

    [ObservableProperty]
    private LibraryGroupMode _libraryGroup = LibraryGroupMode.Songs;

    [ObservableProperty]
    private LibraryFilter _libraryFilter = LibraryFilter.All;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LibrarySortLabel))]
    private LibrarySort _librarySort = LibrarySort.Title;

    [ObservableProperty]
    private string _librarySummary = "No folders yet";

    public MainViewModel(
        IPlaybackEngine engine,
        ISettingsStore settingsStore,
        IFileDialogService fileDialog,
        ThemeManager themeManager,
        MediaMetadataReader metadataReader,
        LibraryService library,
        SpectrumSource spectrumSource)
    {
        _engine = engine;
        _settingsStore = settingsStore;
        _fileDialog = fileDialog;
        _themeManager = themeManager;
        _metadataReader = metadataReader;
        _library = library;
        _spectrumSource = spectrumSource;
        _dispatcher = Dispatcher.CurrentDispatcher;

        _toastTimer = new DispatcherTimer { Interval = ToastDuration };
        _toastTimer.Tick += (_, _) => ClearToast();
        _visualizerShuffleTimer = new DispatcherTimer { Interval = ShuffleVisualizerPeriod };
        _visualizerShuffleTimer.Tick += (_, _) => AdvanceShuffleVisualizer();

        var settings = settingsStore.Load();
        Volume = settings.Volume;
        IsMuted = settings.IsMuted;
        Rate = settings.PlaybackSpeed;
        HardwareDecoding = settings.HardwareDecoding;
        _preferredAudioLanguage = settings.PreferredAudioLanguage;
        _preferredSubtitleLanguage = settings.PreferredSubtitleLanguage;
        MiniPlayerPlacement = settings.MiniPlayer;
        WindowPlacement = settings.WindowPlacement;
        Borderless = settings.Borderless;
        _visualizer = settings.Visualizer;
        // Seed the accent and style before the theme so the first Apply() has all three.
        _accent = settings.Accent;
        _customAccent = settings.CustomAccent;
        _style = settings.Style;
        Theme = settings.Theme;
        Shortcuts = new ShortcutService(settings.Shortcuts);
        Shortcuts.Changed += (_, _) => OnPropertyChanged(nameof(OpenHint));
        _lastOpenFolder = settings.LastOpenFolder;
        ScreenshotFolder = settings.ScreenshotFolder;
        _queue.SetShuffle(settings.Shuffle);
        _queue.Repeat = settings.Repeat;
        IsShuffled = settings.Shuffle;
        Repeat = settings.Repeat;
        _resume = new ResumeTracker(settings.ResumePoints);
        _recent = new RecentFiles(settings.RecentFiles);
        RefreshRecent();
        RestoreQueue(settings.Queue, settings.QueueIndex);

        foreach (var folder in settings.LibraryFolders) LibraryFolders.Add(folder);
        LibraryView = CollectionViewSource.GetDefaultView(LibraryEntries);
        LibraryView.Filter = item => item is LibraryEntryViewModel row && MatchesLibraryView(row);
        _watcher.Changed += () => _dispatcher.InvokeAsync(() => _ = ScanLibraryAsync(quiet: true));
        _ = InitializeLibraryAsync();

        engine.StateChanged += (_, state) => _dispatcher.InvokeAsync(() => OnEngineStateChanged(state));
        engine.PositionChanged += (_, position) => _dispatcher.InvokeAsync(() => OnEnginePositionChanged(position));
        engine.DurationChanged += (_, duration) => _dispatcher.InvokeAsync(() => DurationSeconds = duration.TotalSeconds);
        engine.TracksChanged += (_, _) =>
        {
            // Opening a file raises one event per stream; refresh once per burst.
            if (Interlocked.Exchange(ref _isTracksRefreshQueued, 1) == 0) _dispatcher.InvokeAsync(RefreshTracks);
        };
        engine.HardwareDecodingFailed += (_, _) => _dispatcher.InvokeAsync(() =>
            ShowToast("Hardware decoding failed, switched to software"));
        _spectrumSource.BandsReady += OnSpectrumBandsReady;
        UpdateVisualizerShuffle();
        _hudBridge = new HudBridge(_dispatcher, ReadHudSnapshot, HandleHudCommand);
    }

    private HudBridge.Snapshot? ReadHudSnapshot()
    {
        if (!HasMedia || State is not (PlaybackState.Playing or PlaybackState.Paused)) return null;
        string playlist = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "MY Playlist");
        string? source = CurrentMedia!.Source;
        bool inPlaylist = !string.IsNullOrEmpty(source) &&
            source.StartsWith(playlist + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        return new HudBridge.Snapshot(
            Metadata?.Title ?? CurrentMedia.Title ?? "",
            Metadata?.Artist ?? "",
            Metadata?.Album ?? "",
            State == PlaybackState.Playing ? "play" : "pause",
            PositionSeconds,
            DurationSeconds,
            IsShuffled,
            Repeat.ToString(),
            _queue.Items.Count,
            inPlaylist);
    }

    private void HandleHudCommand(HudBridge.Command command)
    {
        switch (command.Action)
        {
            case "playlist":
                _ = OpenHudPlaylistAsync(command.Path);
                break;
            case "toggle-play":
                if (HasMedia || _queue.Current is not null) TogglePlayPause();
                break;
            case "repeat":
                CycleRepeat();
                break;
            case "shuffle":
                ToggleShuffle();
                break;
        }
        _hudBridge.Publish();
    }

    private async Task OpenHudPlaylistAsync(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return;
        IReadOnlyList<string> sources = await MediaSources.ExpandAsync([folder], supportedFilesOnly: true);
        List<string> audio = sources
            .Where(source => MediaFileTypes.GetKind(source) == MediaKind.Audio)
            .ToList();
        if (audio.Count == 0)
        {
            ShowToast("MY Playlist is empty - add some music first");
            return;
        }
        _queue.SetShuffle(true);
        IsShuffled = true;
        _queue.Repeat = RepeatMode.All;
        Repeat = RepeatMode.All;
        RefreshQueueState();
        OpenSources(audio);
    }

    public void StopHudBridge() => _hudBridge.Dispose();

    public ObservableCollection<QueueEntryViewModel> QueueEntries { get; } = [];
    public ObservableCollection<RecentEntry> RecentEntries { get; } = [];
    public ObservableCollection<LibraryEntryViewModel> LibraryEntries { get; } = [];
    public ObservableCollection<string> LibraryFolders { get; } = [];
    public ObservableCollection<string> LibraryJumpLetters { get; } = [];
    public ICollectionView LibraryView { get; }
    public ShortcutService Shortcuts { get; }

    /// <summary>Where the compact window last sat; the window writes this when mini mode ends.</summary>
    public MiniPlayerBounds? MiniPlayerPlacement { get; set; }

    /// <summary>Where the main window last sat; the window writes this when it closes.</summary>
    public WindowPlacement? WindowPlacement { get; set; }

    /// <summary>Null saves screenshots beside the media.</summary>
    public string? ScreenshotFolder { get; private set; }

    public bool IsUserSeeking { get; private set; }
    public bool IsPlaying => State == PlaybackState.Playing;
    public bool HasMedia => CurrentMedia is not null;
    public bool IsAudioOnly => HasMedia && !IsMiniPlayer && (CurrentMedia!.Kind == MediaKind.Audio || IsAudioOnlyView);
    public bool IsVideoVisible => HasMedia && !IsAudioOnly && State is PlaybackState.Playing or PlaybackState.Paused;
    public bool CanToggleAudioOnly => CurrentMedia?.Kind == MediaKind.Video;
    public bool IsAudioOnlyToggleActive => IsAudioOnlyView && CanToggleAudioOnly;
    public bool IsVisualizerActive => IsAudioOnly && !IsMiniPlayer && Visualizer != VisualizerEffect.Off;
    public VisualizerEffect EffectiveVisualizer => Visualizer == VisualizerEffect.ShuffleMix ? _shuffleVisualizer : Visualizer;
    public string VisualizerLabel => Visualizer == VisualizerEffect.ShuffleMix
        ? $"Shuffle mix · {EffectName(_shuffleVisualizer)}"
        : EffectName(Visualizer);
    public bool HasNext => _queue.HasNext;
    public bool HasRecent => RecentEntries.Count > 0;
    public string QueueSummary => QueueEntries.Count == 1 ? "1 item" : $"{QueueEntries.Count} items";
    public bool IsSubtitleOn => SubtitleTrack != MediaTrack.None;
    public bool IsNormalRate => PlaybackRates.IsNormal(Rate);
    public bool IsRateCustom => !IsNormalRate;
    public string RateText => PlaybackRates.Format(Rate);
    public string AspectRatioLabel => VideoModes.AspectLabel(AspectRatio);
    public string ZoomLabel => VideoModes.ZoomLabel(Zoom);
    public string RotationLabel => VideoModes.RotationLabel(Rotation);
    public string DeinterlaceLabel => VideoModes.DeinterlaceLabel(Deinterlace);
    public bool IsHardwareDecodingOn => HardwareDecoding == HardwareDecodingMode.Auto;
    public bool IsRepeatOn => Repeat != RepeatMode.Off;
    public string PlayIcon => IsPlaying ? "Pause" : "Play";
    public string RepeatIcon => Repeat == RepeatMode.One ? "RepeatOne" : "Repeat";
    public string MuteIcon => IsMuted ? "VolumeMuted" : "VolumeHigh";
    public string FullscreenIcon => IsFullscreen ? "FullscreenExit" : "Fullscreen";
    public double SeekMaximum => DurationSeconds > 0 ? DurationSeconds : 1;
    public string WindowTitle => CurrentMedia is null ? AppName : $"{CurrentMedia.Title} - {AppName}";
    public string PositionText => TimeFormatter.Format(TimeSpan.FromSeconds(PositionSeconds));
    public string DurationText => TimeFormatter.Format(TimeSpan.FromSeconds(DurationSeconds));
    public string AudioTitle => Metadata?.Title ?? CurrentMedia?.Title ?? "";
    public string OpenHint => Shortcuts.GestureFor(PlayerCommand.OpenFile) is { } shortcut
        ? $"or press {KeyNames.Describe(shortcut)} to browse"
        : "or use the Open button to browse";

    /// <summary>Opens sources handed over by the shell (command line or a forwarded second launch).</summary>
    public void OpenFromShell(IReadOnlyList<string> args) => _ = OpenFromShellAsync(args);

    private async Task OpenFromShellAsync(IReadOnlyList<string> args)
    {
        var sources = await MediaSources.ExpandAsync(args, supportedFilesOnly: false);
        if (sources.Count == 0) return;

        // Explorer starts one process per file for a multi-file "Open", so launches arriving together form one queue.
        var now = Environment.TickCount64;
        var append = now - _lastShellOpenTicks < ShellBatchWindowMs;
        _lastShellOpenTicks = now;
        OpenSources(sources, append);
    }

    /// <summary>Replaces the queue and starts playing, or with <paramref name="append"/> adds to the end of it.</summary>
    public void OpenSources(IReadOnlyList<string> sources, bool append = false)
    {
        var items = sources.Select(s => new MediaItem(s)).ToList();
        if (items.Count == 0) return;

        if (append && _queue.Current is not null)
        {
            _queue.Append(items);
            RebuildQueueEntries();
            ShowToast(items.Count == 1 ? $"Added \"{items[0].Title}\" to the queue" : $"Added {items.Count} items to the queue");
            return;
        }

        _queue.Replace(items, IsShuffled ? Random.Shared.Next(items.Count) : 0);
        RebuildQueueEntries();
        PlayCurrent();
    }

    /// <summary>Opens a network stream from the Open URL dialog.</summary>
    public void OpenStream(string url)
    {
        var text = url.Trim();
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.IsFile || !IsStreamScheme(uri.Scheme))
        {
            ShowToast("Enter a stream URL like https:// or rtsp://");
            return;
        }
        OpenSources([text]);
    }

    private static bool IsStreamScheme(string scheme) =>
        scheme is "http" or "https" or "rtsp" or "rtsps" or "rtmp" or "rtmps" or "rtp" or "udp" or "tcp" or "mms" or "mmsh";

    public void Execute(PlayerCommand command)
    {
        switch (command)
        {
            case PlayerCommand.OpenFile: OpenFile(); break;
            case PlayerCommand.TogglePlayPause: TogglePlayPause(); break;
            case PlayerCommand.Stop: Stop(); break;
            case PlayerCommand.SeekForward: SeekRelative(SmallSeek); break;
            case PlayerCommand.SeekBackward: SeekRelative(-SmallSeek); break;
            case PlayerCommand.SeekForwardLarge: SeekRelative(LargeSeek); break;
            case PlayerCommand.SeekBackwardLarge: SeekRelative(-LargeSeek); break;
            case PlayerCommand.VolumeUp: ChangeVolume(VolumeStep); break;
            case PlayerCommand.VolumeDown: ChangeVolume(-VolumeStep); break;
            case PlayerCommand.ToggleMute: ToggleMute(); break;
            case PlayerCommand.ToggleFullscreen: ToggleFullscreen(); break;
            case PlayerCommand.ExitFullscreen: IsFullscreen = false; break;
            case PlayerCommand.Next: Next(); break;
            case PlayerCommand.Previous: Previous(); break;
            case PlayerCommand.ToggleShuffle: ToggleShuffle(); break;
            case PlayerCommand.CycleRepeat: CycleRepeat(); break;
            case PlayerCommand.ToggleQueue: ToggleQueue(); break;
            case PlayerCommand.CycleAudioTrack: CycleAudioTrack(); break;
            case PlayerCommand.CycleSubtitleTrack: CycleSubtitleTrack(); break;
            case PlayerCommand.SpeedUp: SetRate(PlaybackRates.Faster(Rate)); break;
            case PlayerCommand.SpeedDown: SetRate(PlaybackRates.Slower(Rate)); break;
            case PlayerCommand.ResetSpeed: SetRate(PlaybackRates.Normal); break;
            case PlayerCommand.AudioDelayUp: ShiftAudioDelay(DelayStep); break;
            case PlayerCommand.AudioDelayDown: ShiftAudioDelay(-DelayStep); break;
            case PlayerCommand.SubtitleDelayUp: ShiftSubtitleDelay(DelayStep); break;
            case PlayerCommand.SubtitleDelayDown: ShiftSubtitleDelay(-DelayStep); break;
            case PlayerCommand.TakeScreenshot: _ = TakeScreenshot(); break;
            case PlayerCommand.ToggleMiniPlayer: ToggleMiniPlayer(); break;
            case PlayerCommand.ToggleLibrary: ToggleLibrary(); break;
            case PlayerCommand.CycleVisualizer: CycleVisualizer(); break;
            case PlayerCommand.ToggleAudioOnly: ToggleAudioOnly(); break;
        }
    }

    public void BeginUserSeek() => IsUserSeeking = true;

    public void EndUserSeek()
    {
        IsUserSeeking = false;
        _engine.Seek(TimeSpan.FromSeconds(PositionSeconds));
    }

    public void ChangeVolume(int delta) => Volume = Math.Clamp(Volume + delta, 0, 100);

    public void SaveSettings()
    {
        RememberPosition();
        try
        {
            _settingsStore.Save(new AppSettings
            {
                Volume = Volume,
                IsMuted = IsMuted,
                LastOpenFolder = _lastOpenFolder,
                Shuffle = IsShuffled,
                Repeat = Repeat,
                RecentFiles = [.. _recent.Items],
                ResumePoints = [.. _resume.Points],
                Theme = Theme,
                Accent = Accent,
                CustomAccent = CustomAccent,
                Style = Style,
                PlaybackSpeed = Rate,
                MiniPlayer = MiniPlayerPlacement,
                WindowPlacement = WindowPlacement,
                Queue = [.. _queue.Items.Select(item => item.Source)],
                QueueIndex = _queue.CurrentIndex,
                ScreenshotFolder = ScreenshotFolder,
                LibraryFolders = [.. LibraryFolders],
                Borderless = Borderless,
                Visualizer = Visualizer,
                HardwareDecoding = HardwareDecoding,
                PreferredAudioLanguage = _preferredAudioLanguage,
                PreferredSubtitleLanguage = _preferredSubtitleLanguage,
                Shortcuts = [.. Shortcuts.Overrides],
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Losing preferences is preferable to failing on exit.
        }
    }

    public void Dispose()
    {
        _previewCache.Clear();
        _thumbnailHost?.Dispose();
        _hudBridge.Dispose();
        _spectrumSource.BandsReady -= OnSpectrumBandsReady;
        _spectrumSource.Dispose();
        _visualizerShuffleTimer.Stop();
        _watcher.Dispose();
    }

    [RelayCommand]
    private void OpenFile()
    {
        var files = _fileDialog.PickMediaFiles(_lastOpenFolder);
        if (files.Count > 0) OpenSources(files);
    }

    [RelayCommand]
    private void TogglePlayPause()
    {
        if (!HasMedia)
        {
            // A queue restored from the last session has a current item but nothing loaded yet.
            if (_queue.Current is not null) PlayCurrent();
            else OpenFile();
            return;
        }
        _engine.TogglePlayPause();
    }

    [RelayCommand]
    private void Stop() => _engine.Stop();

    [RelayCommand]
    private void SeekForward() => SeekRelative(SmallSeek);

    [RelayCommand]
    private void SeekBackward() => SeekRelative(-SmallSeek);

    [RelayCommand]
    private void ToggleMute() => IsMuted = !IsMuted;

    [RelayCommand]
    private void ToggleFullscreen() => IsFullscreen = !IsFullscreen;

    [RelayCommand]
    private void Next()
    {
        if (_queue.MoveNext() is not null) PlayCurrent();
    }

    [RelayCommand]
    private void Previous()
    {
        if (!HasMedia) return;

        if (PositionSeconds <= PreviousRestartThreshold.TotalSeconds && _queue.MovePrevious() is not null)
        {
            PlayCurrent();
            return;
        }
        SetPositionFromEngine(0);
        _engine.Seek(TimeSpan.Zero);
    }

    [RelayCommand]
    private void ToggleShuffle()
    {
        _queue.SetShuffle(!_queue.IsShuffled);
        IsShuffled = _queue.IsShuffled;
        RefreshQueueState();
        ShowToast(IsShuffled ? "Shuffle on" : "Shuffle off");
    }

    [RelayCommand]
    private void CycleRepeat()
    {
        _queue.Repeat = Repeat switch
        {
            RepeatMode.Off => RepeatMode.All,
            RepeatMode.All => RepeatMode.One,
            _ => RepeatMode.Off,
        };
        Repeat = _queue.Repeat;
        RefreshQueueState();
        ShowToast(Repeat switch
        {
            RepeatMode.All => "Repeat all",
            RepeatMode.One => "Repeat one",
            _ => "Repeat off",
        });
    }

    [RelayCommand]
    private void ToggleQueue()
    {
        IsQueueVisible = !IsQueueVisible;
        if (IsQueueVisible) IsLibraryVisible = false;
    }

    [RelayCommand]
    private void ToggleLibrary()
    {
        IsLibraryVisible = !IsLibraryVisible;
        if (IsLibraryVisible) IsQueueVisible = false;
    }

    [RelayCommand]
    private void PlayLibraryEntry(LibraryEntryViewModel? entry)
    {
        if (entry is null) return;

        var visible = LibraryView.Cast<LibraryEntryViewModel>().ToList();
        var index = visible.IndexOf(entry);
        if (index < 0) return;

        // The clicked row starts playback; the rest of the filtered view follows it.
        OpenSources([.. visible.Skip(index).Concat(visible.Take(index)).Select(row => row.Source)]);
    }

    [RelayCommand]
    private void AddLibraryFolder()
    {
        if (_fileDialog.PickFolder(_lastOpenFolder) is not { } folder) return;
        if (LibraryFolders.Any(existing => string.Equals(existing, folder, StringComparison.OrdinalIgnoreCase)))
        {
            ShowToast("That folder is already in the library");
            IsLibraryVisible = true;
            return;
        }

        LibraryFolders.Add(folder);
        SaveSettings();
        IsLibraryVisible = true;
        IsQueueVisible = false;
        UpdateLibrarySummary();
        _watcher.Watch([.. LibraryFolders]);
        _ = ScanLibraryAsync(quiet: false);
    }

    [RelayCommand]
    private async Task RescanLibrary()
    {
        if (LibraryFolders.Count == 0)
        {
            ShowToast("Add a folder to build your library");
            return;
        }
        await ScanLibraryAsync(quiet: false);
    }

    [RelayCommand]
    private async Task RemoveLibraryFolder(string folder)
    {
        if (!LibraryFolders.Remove(folder)) return;

        SaveSettings();
        _watcher.Watch([.. LibraryFolders]);
        await Task.Run(() => _library.RemoveFolder(folder));
        ApplyLibraryEntries(await Task.Run(_library.Load));
        ShowToast($"Removed {Path.GetFileName(folder)} from the library");
    }

    [RelayCommand]
    private void PlayQueueEntry(QueueEntryViewModel entry)
    {
        var index = QueueEntries.IndexOf(entry);
        if (index < 0) return;

        if (index == _queue.CurrentIndex && State is PlaybackState.Playing or PlaybackState.Paused)
        {
            _engine.Play();
            return;
        }
        _queue.MoveTo(index);
        PlayCurrent();
    }

    [RelayCommand]
    private void RemoveQueueEntry(QueueEntryViewModel entry)
    {
        var index = QueueEntries.IndexOf(entry);
        if (index < 0) return;

        var wasCurrent = _queue.RemoveAt(index);
        QueueEntries.RemoveAt(index);
        OnPropertyChanged(nameof(QueueSummary));

        if (!wasCurrent) RefreshQueueState();
        else if (_queue.Current is null) CloseMedia();
        else PlayCurrent();
    }

    [RelayCommand]
    private void ClearQueue()
    {
        _queue.RemoveAllExceptCurrent();
        RebuildQueueEntries();
    }

    [RelayCommand]
    private void OpenRecent(string source) => OpenSources([source]);

    [RelayCommand]
    private void ClearRecent()
    {
        _recent.Clear();
        RefreshRecent();
    }

    [RelayCommand]
    private void SelectAudioTrack(MediaTrack track)
    {
        _engine.SelectAudioTrack(track.Id);
        AudioTrack = track.Id;
        // The choice doubles as the preference for this language on later files.
        if (track.Language is { Length: > 0 } language) _preferredAudioLanguage = language;
        ShowToast($"Audio: {track.Name}");
    }

    /// <summary>A null track turns subtitles off.</summary>
    [RelayCommand]
    private void SelectSubtitleTrack(MediaTrack? track)
    {
        var id = track?.Id ?? MediaTrack.None;
        _engine.SelectSubtitleTrack(id);
        SubtitleTrack = id;
        if (track?.Language is { Length: > 0 } language) _preferredSubtitleLanguage = language;
        ShowToast(track is null ? "Subtitles off" : $"Subtitles: {track.Name}");
    }

    [RelayCommand]
    private void AddSubtitleFile()
    {
        if (CurrentMedia is not { } media) return;

        var folder = media.IsStream ? _lastOpenFolder : Path.GetDirectoryName(media.Source);
        if (_fileDialog.PickSubtitleFile(folder) is { } path) LoadSubtitleFile(path);
    }

    public void LoadSubtitleFile(string path)
    {
        if (!HasMedia) return;

        var name = Path.GetFileName(path);
        if (_engine.AddSubtitleFile(path))
        {
            _addedSubtitles.Add(path);
            ShowToast($"Loaded subtitles \"{name}\"");
        }
        else
        {
            ShowToast($"Couldn't load subtitles \"{name}\"");
        }
    }

    [RelayCommand]
    private void SetRate(double rate)
    {
        Rate = rate;
        ShowToast(IsNormalRate ? "Normal speed" : $"Speed {RateText}");
    }

    [RelayCommand]
    private void SetAspectRatio(string? ratio)
    {
        AspectRatio = ratio;
        ShowToast($"Aspect ratio: {AspectRatioLabel}");
    }

    [RelayCommand]
    private void SetZoom(double zoom)
    {
        Zoom = zoom;
        ShowToast($"Zoom: {ZoomLabel}");
    }

    [RelayCommand]
    private void SetRotation(int degrees)
    {
        Rotation = degrees;
        ShowToast($"Rotation: {RotationLabel}");
    }

    [RelayCommand]
    private void SetDeinterlace(VideoDeinterlace mode)
    {
        Deinterlace = mode;
        ShowToast($"Deinterlace: {DeinterlaceLabel}");
    }

    [RelayCommand]
    private void ResetVideoModes()
    {
        AspectRatio = null;
        Zoom = 0;
        Rotation = 0;
        Deinterlace = VideoDeinterlace.Off;
        ShowToast("Video modes reset");
    }

    [RelayCommand]
    private void ToggleHardwareDecoding()
    {
        HardwareDecoding = IsHardwareDecodingOn ? HardwareDecodingMode.Off : HardwareDecodingMode.Auto;
        ShowToast(IsHardwareDecodingOn ? "Hardware decoding on for new files" : "Software decoding for new files");
        SaveSettings();
    }

    [RelayCommand]
    private void ResetAudioDelay()
    {
        AudioDelay = TimeSpan.Zero;
        ShowToast("Audio delay reset");
    }

    [RelayCommand]
    private void ResetSubtitleDelay()
    {
        SubtitleDelay = TimeSpan.Zero;
        ShowToast("Subtitle delay reset");
    }

    [RelayCommand]
    private async Task TakeScreenshot()
    {
        if (CurrentMedia is not { } media)
        {
            ShowToast("Nothing to capture");
            return;
        }
        if (IsAudioOnly)
        {
            ShowToast("Screenshots need a video");
            return;
        }

        var path = NextSnapshotPath(media);
        if (!_engine.TakeSnapshot(path))
        {
            ShowToast("Couldn't take a screenshot");
            return;
        }

        // libvlc writes the file shortly after the call returns.
        var saved = await Task.Run(() =>
        {
            for (var attempt = 0; attempt < 40; attempt++)
            {
                if (File.Exists(path)) return true;
                Thread.Sleep(50);
            }
            return false;
        });

        if (!saved)
        {
            ShowToast("Couldn't save the screenshot");
            return;
        }

        ShowToast($"Saved {Path.GetFileName(path)}", "Open folder", () => Process.Start("explorer.exe", $"/select,\"{path}\""));
    }

    [RelayCommand]
    private void ChooseScreenshotFolder()
    {
        var initial = ScreenshotFolder
            ?? (CurrentMedia is { IsStream: false } media ? Path.GetDirectoryName(media.Source) : null);
        if (_fileDialog.PickFolder(initial) is not { } folder) return;

        ScreenshotFolder = folder;
        ShowToast($"Screenshots save to {folder}");
        SaveSettings();
    }

    [RelayCommand]
    private void UseMediaFolderForScreenshots()
    {
        ScreenshotFolder = null;
        ShowToast("Screenshots save beside the media");
        SaveSettings();
    }

    [RelayCommand]
    private void ToggleMiniPlayer() => IsMiniPlayer = !IsMiniPlayer;

    [RelayCommand]
    private void ToggleAudioOnly()
    {
        if (!CanToggleAudioOnly)
        {
            ShowToast("Audio-only view is for videos");
            return;
        }

        IsAudioOnlyView = !IsAudioOnlyView;
        ShowToast(IsAudioOnlyView ? "Audio-only view" : "Video back on");
    }

    [RelayCommand]
    private void CycleVisualizer()
    {
        var index = Array.IndexOf(VisualizerCycle, Visualizer);
        Visualizer = VisualizerCycle[(index + 1) % VisualizerCycle.Length];
        ShowToast(Visualizer == VisualizerEffect.Off ? "Visual effects off" : $"Visual effects: {VisualizerLabel}");
    }

    [RelayCommand]
    private void SelectVisualizer(VisualizerEffect effect)
    {
        if (Visualizer == effect) return;
        Visualizer = effect;
        if (IsAudioOnly) ShowToast(Visualizer == VisualizerEffect.Off ? "Visual effects off" : $"Visual effects: {VisualizerLabel}");
    }

    [RelayCommand]
    private void ToggleBorderless() => Borderless = !Borderless;

    [RelayCommand]
    private void RunToastAction()
    {
        var action = _onToastAction;
        ClearToast();
        action?.Invoke();
    }

    private void CycleAudioTrack()
    {
        if (!HasMedia) return;
        if (AudioTracks.Count == 0)
        {
            ShowToast("No audio tracks");
            return;
        }

        var next = (IndexOfTrack(AudioTracks, AudioTrack) + 1) % AudioTracks.Count;
        SelectAudioTrack(AudioTracks[next]);
    }

    /// <summary>Steps through every subtitle track, then off.</summary>
    private void CycleSubtitleTrack()
    {
        if (!HasMedia) return;
        if (SubtitleTracks.Count == 0)
        {
            ShowToast("No subtitles");
            return;
        }

        var next = IndexOfTrack(SubtitleTracks, SubtitleTrack) + 1;
        SelectSubtitleTrack(next < SubtitleTracks.Count ? SubtitleTracks[next] : null);
    }

    private static int IndexOfTrack(IReadOnlyList<MediaTrack> tracks, int id)
    {
        for (var i = 0; i < tracks.Count; i++)
            if (tracks[i].Id == id) return i;
        return -1;
    }

    private void ShiftAudioDelay(TimeSpan delta)
    {
        if (!HasMedia) return;
        AudioDelay += delta;
        ShowToast($"Audio delay {TimeFormatter.FormatDelay(AudioDelay)}");
    }

    private void ShiftSubtitleDelay(TimeSpan delta)
    {
        if (!HasMedia) return;
        SubtitleDelay += delta;
        ShowToast($"Subtitle delay {TimeFormatter.FormatDelay(SubtitleDelay)}");
    }

    partial void OnThemeChanged(AppTheme value) => _themeManager.Apply(value, Accent, Style, _customAccent, animate: true);

    partial void OnAccentChanged(AccentColor value) => _themeManager.Apply(Theme, value, Style, _customAccent);

    partial void OnStyleChanged(AppearanceStyle value) => _themeManager.Apply(Theme, Accent, value, _customAccent);

    partial void OnCustomAccentChanged(string? value)
    {
        // Only the custom accent depends on this colour; pickers update it while Accent is Custom.
        if (Accent == AccentColor.Custom) _themeManager.Apply(Theme, Accent, Style, value);
    }

    partial void OnIsMiniPlayerChanged(bool value)
    {
        // Fullscreen and the mini player are separate chrome states; leaving fullscreen lets the window apply mini.
        if (value)
        {
            if (IsFullscreen) IsFullscreen = false;
            IsQueueVisible = false;
            IsLibraryVisible = false;
        }
        UpdateSpectrumCapture();
    }

    partial void OnIsAudioOnlyViewChanged(bool value) => UpdateSpectrumCapture();

    partial void OnVisualizerChanged(VisualizerEffect value) => UpdateVisualizerShuffle();

    partial void OnStateChanged(PlaybackState value) => UpdateSpectrumCapture();

    partial void OnCurrentMediaChanged(MediaItem? value)
    {
        _previewCache.Clear();
        UpdateSpectrumCapture();
    }

    partial void OnIsLibraryScanningChanged(bool value) => UpdateLibrarySummary();

    partial void OnLibrarySearchChanged(string value)
    {
        LibraryView.Refresh();
        UpdateLibraryJumpLetters();
        UpdateLibrarySummary();
    }

    partial void OnLibraryGroupChanged(LibraryGroupMode value) => ApplyLibraryGrouping();

    partial void OnLibraryFilterChanged(LibraryFilter value)
    {
        LibraryView.Refresh();
        UpdateLibraryJumpLetters();
        UpdateLibrarySummary();
    }

    partial void OnLibrarySortChanged(LibrarySort value)
    {
        ApplyLibraryOrder();
        UpdateLibraryJumpLetters();
    }

    partial void OnRateChanged(double value) => _engine.Rate = value;

    partial void OnAspectRatioChanged(string? value) => _engine.AspectRatio = value;

    partial void OnZoomChanged(double value) => _engine.Zoom = value;

    partial void OnRotationChanged(int value) => _engine.Rotation = value;

    partial void OnDeinterlaceChanged(VideoDeinterlace value) => _engine.Deinterlace = value;

    partial void OnHardwareDecodingChanged(HardwareDecodingMode value) => _engine.HardwareDecoding = value;

    partial void OnAudioDelayChanged(TimeSpan value) => _engine.AudioDelay = value;

    partial void OnSubtitleDelayChanged(TimeSpan value) => _engine.SubtitleDelay = value;

    partial void OnVolumeChanged(int value)
    {
        _engine.Volume = value;
        if (IsMuted && value > 0) IsMuted = false;
    }

    partial void OnIsMutedChanged(bool value) => _engine.IsMuted = value;

    partial void OnPositionSecondsChanged(double value)
    {
        if (_isApplyingEnginePosition || IsUserSeeking) return;
        _engine.Seek(TimeSpan.FromSeconds(value));
    }

    private void PlayCurrent()
    {
        if (_queue.Current is not { } item) return;
        RememberPosition();

        if (!item.IsStream) _lastOpenFolder = Path.GetDirectoryName(item.Source);
        _recent.Add(item.Source);
        RefreshRecent();

        var resumeAt = _resume.Get(item.Source);
        // Repeat-one and replays reopen the same file; bring back its subtitles, tracks and delays.
        var scene = CurrentMedia is { } previous &&
            string.Equals(previous.Source, item.Source, StringComparison.OrdinalIgnoreCase)
                ? CaptureScene()
                : null;

        ErrorMessage = null;
        DurationSeconds = 0;
        SetPositionFromEngine(resumeAt?.TotalSeconds ?? 0);
        ClearTrackState();
        CurrentMedia = item;
        LoadMetadata(item);
        _engine.Open(item, resumeAt ?? TimeSpan.Zero);
        _pendingScene = scene;
        _pendingLanguagePrefs = scene is null;
        _sceneRestoreAttempts = 0;
        if (scene is not null)
        {
            // Open resets the engine's delays, so hand the remembered ones back.
            AudioDelay = scene.AudioDelay;
            SubtitleDelay = scene.SubtitleDelay;
        }
        RefreshQueueState();

        if (resumeAt is { } at) ShowToast($"Resuming from {TimeFormatter.Format(at)}", "Start over", RestartCurrent);
        // Persist as we go so a crash doesn't lose resume points and recent files.
        SaveSettings();
    }

    private void CloseMedia()
    {
        RememberPosition();
        _engine.Stop();
        CurrentMedia = null;
        ErrorMessage = null;
        DurationSeconds = 0;
        SetPositionFromEngine(0);
        ClearTrackState();
        ClearMetadata();
        _pendingScene = null;
        _pendingLanguagePrefs = false;
    }

    /// <summary>Reads tags and cover art off the UI thread; results are dropped if the user has moved on.</summary>
    private void LoadMetadata(MediaItem item)
    {
        var version = ++_metadataVersion;
        Metadata = null;
        CoverArt = null;
        if (item.IsStream || !File.Exists(item.Source)) return;

        var path = item.Source;
        _ = Task.Run(() =>
        {
            var tags = _metadataReader.Read(path);
            var art = tags.HasArtwork ? _metadataReader.LoadArtwork(path) : null;
            try
            {
                _dispatcher.Invoke(() =>
                {
                    if (version != _metadataVersion) return;
                    Metadata = tags;
                    CoverArt = art;
                });
            }
            catch (TaskCanceledException)
            {
                // The app is shutting down.
            }
        });
    }

    private void ClearMetadata()
    {
        _metadataVersion++;
        Metadata = null;
        CoverArt = null;
    }

    private string NextSnapshotPath(MediaItem media)
    {
        var folder = ScreenshotFolder
            ?? (media.IsStream
                ? Environment.GetFolderPath(Environment.SpecialFolder.MyVideos)
                : Path.GetDirectoryName(media.Source)!);
        var name = media.IsStream ? "Snapshot" : Path.GetFileNameWithoutExtension(media.Source);
        Directory.CreateDirectory(folder);

        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var path = Path.Combine(folder, $"{name}-{stamp}.png");
        for (var copy = 2; File.Exists(path); copy++)
            path = Path.Combine(folder, $"{name}-{stamp}-{copy}.png");
        return path;
    }

    /// <summary>The still shown above the seek bar while hovering; null while one isn't available.</summary>
    public async Task<BitmapSource?> LoadSeekPreviewAsync(TimeSpan position, CancellationToken cancellationToken)
    {
        if (CurrentMedia is not { IsStream: false } media ||
            State is not (PlaybackState.Playing or PlaybackState.Paused))
        {
            return null;
        }

        // Bucket the time so scrubbing a small range reuses one decoded frame; short clips
        // use finer buckets so hovering near the end doesn't show the opening frame.
        var bucketSeconds = DurationSeconds is > 0 and <= 60 ? 5 : PreviewBucketSeconds;
        var bucket = Math.Max(0, (int)position.TotalSeconds) / bucketSeconds * bucketSeconds;
        var key = (media.Source, bucket);
        if (_previewCache.TryGetValue(key, out var cached)) return cached;

        EnsureThumbnailWindow();
        var folder = Path.Combine(Path.GetTempPath(), "VELA-Media", "previews");
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, $"{SourceKey(media.Source)}-{bucket}.png");

        try
        {
            if (!File.Exists(file) &&
                !await _engine.CaptureThumbnailAsync(media, TimeSpan.FromSeconds(bucket), file, cancellationToken))
            {
                return null;
            }

            var bitmap = await Task.Run(() => LoadFrozenBitmap(file), cancellationToken);
            if (bitmap is null) return null;

            // The decoder may have finished after the user moved on to another file.
            if (CurrentMedia is not { } current ||
                !string.Equals(current.Source, media.Source, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            if (_previewCache.Count >= 240) _previewCache.Clear();
            _previewCache[key] = bitmap;
            return bitmap;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    private void EnsureThumbnailWindow()
    {
        if (_thumbnailHost is not null) return;

        // A hidden popup parked off-screen: libvlc renders frames into it for snapshots.
        var parameters = new HwndSourceParameters("VELA-Media previews")
        {
            Width = PreviewWidth,
            Height = PreviewWidth * 9 / 16,
            PositionX = -32000,
            PositionY = -32000,
            WindowStyle = unchecked((int)0x80000000), // WS_POPUP
            ExtendedWindowStyle = 0x00000080 | 0x08000000, // WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE
        };
        _thumbnailHost = new HwndSource(parameters);
        _engine.AttachThumbnailWindow(_thumbnailHost.Handle);
    }

    private static string SourceKey(string source) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source.ToLowerInvariant())))[..16];

    private static BitmapSource? LoadFrozenBitmap(string path)
    {
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.UriSource = new Uri(path);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is IOException or FileFormatException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>Delays are per file; the speed deliberately carries over to the next one.</summary>
    private void ClearTrackState()
    {
        AudioTracks = [];
        SubtitleTracks = [];
        AudioTrack = MediaTrack.None;
        SubtitleTrack = MediaTrack.None;
        AudioDelay = TimeSpan.Zero;
        SubtitleDelay = TimeSpan.Zero;
        _addedSubtitles.Clear();
    }

    private SceneState? CaptureScene()
    {
        if (AudioTracks.Count == 0 && SubtitleTracks.Count == 0 &&
            AudioDelay == TimeSpan.Zero && SubtitleDelay == TimeSpan.Zero && _addedSubtitles.Count == 0)
        {
            return null;
        }

        var audio = AudioTracks.FirstOrDefault(track => track.Id == AudioTrack);
        var subtitle = SubtitleTracks.FirstOrDefault(track => track.Id == SubtitleTrack);
        return new SceneState(
            AudioTrack, audio?.Language,
            SubtitleTrack, subtitle?.Language, subtitle?.Name,
            AudioDelay, SubtitleDelay,
            [.. _addedSubtitles]);
    }

    private void RefreshTracks()
    {
        Volatile.Write(ref _isTracksRefreshQueued, 0);
        AudioTracks = _engine.AudioTracks;
        SubtitleTracks = _engine.SubtitleTracks;
        AudioTrack = _engine.AudioTrack;
        SubtitleTrack = _engine.SubtitleTrack;

        // Streams arrive one event at a time; wait until the audio list exists before restoring.
        if (AudioTracks.Count == 0) return;

        if (_pendingScene is { } scene) RestoreScene(scene);
        else if (_pendingLanguagePrefs) ApplyLanguagePreferences();
    }

    private void RestoreScene(SceneState scene)
    {
        foreach (var path in scene.SubtitlePaths)
        {
            if (_addedSubtitles.Contains(path, StringComparer.OrdinalIgnoreCase) || !File.Exists(path)) continue;
            if (_engine.AddSubtitleFile(path)) _addedSubtitles.Add(path);
        }

        var audio = scene.AudioId != MediaTrack.None
            ? AudioTracks.FirstOrDefault(track => track.Id == scene.AudioId)
            : null;
        audio ??= FindByLanguage(AudioTracks, scene.AudioLanguage);
        if (audio is not null && _engine.AudioTrack != audio.Id) _engine.SelectAudioTrack(audio.Id);

        var wantsSubtitlesOff = scene.SubtitleId == MediaTrack.None && scene.SubtitlePaths.Count == 0;
        var subtitle = wantsSubtitlesOff
            ? null
            : FindByLanguage(SubtitleTracks, scene.SubtitleLanguage)
              ?? (scene.SubtitleId != MediaTrack.None
                    ? SubtitleTracks.FirstOrDefault(track => track.Id == scene.SubtitleId)
                    : null)
              ?? (scene.SubtitleName is { } name
                    ? SubtitleTracks.FirstOrDefault(track => string.Equals(track.Name, name, StringComparison.OrdinalIgnoreCase))
                    : null);

        if (wantsSubtitlesOff)
        {
            if (_engine.SubtitleTrack != MediaTrack.None) _engine.SelectSubtitleTrack(MediaTrack.None);
        }
        else if (subtitle is not null)
        {
            if (_engine.SubtitleTrack != subtitle.Id) _engine.SelectSubtitleTrack(subtitle.Id);
        }
        else if (scene.SubtitlePaths.Count == 0 && ++_sceneRestoreAttempts < 8)
        {
            // Embedded subtitle streams can trail the audio description; keep the scene for a few more refreshes.
            return;
        }

        AudioTrack = _engine.AudioTrack;
        SubtitleTrack = _engine.SubtitleTrack;
        _pendingScene = null;
        _sceneRestoreAttempts = 0;
    }

    private void ApplyLanguagePreferences()
    {
        if (_preferredAudioLanguage is { } audioCode &&
            FindByLanguage(AudioTracks, audioCode) is { } audio && _engine.AudioTrack != audio.Id)
        {
            _engine.SelectAudioTrack(audio.Id);
        }
        AudioTrack = _engine.AudioTrack;

        if (_preferredSubtitleLanguage is { } subtitleCode)
        {
            if (FindByLanguage(SubtitleTracks, subtitleCode) is { } subtitle)
            {
                if (_engine.SubtitleTrack != subtitle.Id) _engine.SelectSubtitleTrack(subtitle.Id);
                SubtitleTrack = _engine.SubtitleTrack;
                _pendingLanguagePrefs = false;
            }
            // No such subtitle stream (yet): leave the flag set so a later refresh can still apply it.
            return;
        }

        _pendingLanguagePrefs = false;
    }

    private static MediaTrack? FindByLanguage(IReadOnlyList<MediaTrack> tracks, string? language)
    {
        if (string.IsNullOrWhiteSpace(language)) return null;
        return tracks.FirstOrDefault(track => string.Equals(track.Language, language, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Records the current position for resume. Skipped until the engine reports a duration for the current item.</summary>
    private void RememberPosition()
    {
        if (CurrentMedia is null || DurationSeconds <= 0 || State is not (PlaybackState.Playing or PlaybackState.Paused)) return;
        _resume.Update(CurrentMedia.Source, TimeSpan.FromSeconds(PositionSeconds), TimeSpan.FromSeconds(DurationSeconds));
    }

    private void SeekRelative(TimeSpan delta)
    {
        if (!HasMedia || DurationSeconds <= 0) return;
        PositionSeconds = Math.Clamp(PositionSeconds + delta.TotalSeconds, 0, DurationSeconds);
    }

    private void OnEngineStateChanged(PlaybackState state)
    {
        // Read the position while State still says Playing; Stopped resets it below.
        if (state == PlaybackState.Stopped) RememberPosition();
        State = state;
        _hudBridge.Publish();

        switch (state)
        {
            case PlaybackState.Playing:
                ErrorMessage = null;
                _consecutiveErrors = 0;
                break;
            case PlaybackState.Stopped:
                SetPositionFromEngine(0);
                break;
            case PlaybackState.Ended:
                SetPositionFromEngine(DurationSeconds);
                if (CurrentMedia is { } finished) _resume.Forget(finished.Source);
                if (_queue.Advance() is not null) PlayCurrent();
                break;
            case PlaybackState.Error:
                OnPlaybackError();
                break;
        }
    }

    private void OnPlaybackError()
    {
        if (CurrentMedia is not { } failed) return;

        var isMissing = !failed.IsStream && !File.Exists(failed.Source);
        if (isMissing)
        {
            _recent.Remove(failed.Source);
            RefreshRecent();
        }

        // Skip broken items, but stop once every item in the queue has failed in a row.
        _consecutiveErrors++;
        if (_consecutiveErrors < _queue.Items.Count && _queue.MoveNext() is not null)
        {
            ShowToast($"Skipped \"{failed.Title}\" because it couldn't be played");
            PlayCurrent();
            return;
        }

        ErrorMessage = isMissing
            ? $"Couldn't find \"{failed.Title}\". It may have been moved or deleted."
            : $"Couldn't play \"{failed.Title}\". The file may be damaged or in an unsupported format.";
    }

    private void OnEnginePositionChanged(TimeSpan position)
    {
        if (!IsUserSeeking) SetPositionFromEngine(position.TotalSeconds);
    }

    private void SetPositionFromEngine(double seconds)
    {
        _isApplyingEnginePosition = true;
        try
        {
            PositionSeconds = seconds;
        }
        finally
        {
            _isApplyingEnginePosition = false;
        }
    }

    /// <summary>Brings back the last session's queue without starting playback; files that no longer exist drop out.</summary>
    private void RestoreQueue(IReadOnlyList<string> sources, int index)
    {
        var items = new List<MediaItem>();
        var current = -1;
        for (var i = 0; i < sources.Count; i++)
        {
            var item = new MediaItem(sources[i]);
            if (!item.IsStream && !File.Exists(item.Source)) continue;
            if (i == index) current = items.Count;
            items.Add(item);
        }
        if (items.Count == 0) return;

        _queue.Replace(items, current < 0 ? 0 : current);
        RebuildQueueEntries();
    }

    /// <summary>Reorders the queue while a drag is in progress; whatever is playing stays current.</summary>
    public void MoveQueueEntry(int from, int to)
    {
        if (from == to || from < 0 || to < 0 || from >= QueueEntries.Count || to >= QueueEntries.Count) return;
        _queue.Move(from, to);
        QueueEntries.Move(from, to);
        RefreshQueueState();
    }

    private void RebuildQueueEntries()
    {
        QueueEntries.Clear();
        foreach (var item in _queue.Items) QueueEntries.Add(new QueueEntryViewModel(item));
        OnPropertyChanged(nameof(QueueSummary));
        RefreshQueueState();
    }

    private void RefreshQueueState()
    {
        for (var i = 0; i < QueueEntries.Count; i++) QueueEntries[i].IsCurrent = i == _queue.CurrentIndex;
        OnPropertyChanged(nameof(HasNext));
    }

    private void RefreshRecent()
    {
        RecentEntries.Clear();
        foreach (var source in _recent.Items) RecentEntries.Add(new RecentEntry(source));
        WelcomeRecentEntries = [.. RecentEntries.Take(WelcomeRecentCount)];
        OnPropertyChanged(nameof(HasRecent));
    }

    private static string EffectName(VisualizerEffect effect) => effect switch
    {
        VisualizerEffect.Off => "Off",
        VisualizerEffect.Bars => "Bars",
        VisualizerEffect.Ring => "Ring",
        VisualizerEffect.Wave => "Wave",
        VisualizerEffect.Orbits => "Orbits",
        _ => "Shuffle mix",
    };

    private void UpdateVisualizerShuffle()
    {
        if (Visualizer == VisualizerEffect.ShuffleMix)
        {
            _shuffleIndex = Random.Shared.Next(ShuffleVisualizers.Length);
            _shuffleVisualizer = ShuffleVisualizers[_shuffleIndex];
            _visualizerShuffleTimer.Start();
        }
        else
        {
            _visualizerShuffleTimer.Stop();
        }

        OnPropertyChanged(nameof(EffectiveVisualizer));
        OnPropertyChanged(nameof(VisualizerLabel));
        UpdateSpectrumCapture();
    }

    private void AdvanceShuffleVisualizer()
    {
        _shuffleIndex = (_shuffleIndex + 1) % ShuffleVisualizers.Length;
        _shuffleVisualizer = ShuffleVisualizers[_shuffleIndex];
        OnPropertyChanged(nameof(EffectiveVisualizer));
        OnPropertyChanged(nameof(VisualizerLabel));
    }

    /// <summary>Runs the WASAPI tap only while the visuals can actually be seen and heard.</summary>
    private void UpdateSpectrumCapture()
    {
        var wanted = IsVisualizerActive && State is PlaybackState.Playing or PlaybackState.Paused;
        if (wanted)
        {
            if (!_spectrumSource.IsRunning) _spectrumSource.Start();
        }
        else if (_spectrumSource.IsRunning)
        {
            _spectrumSource.Stop();
        }

        if (!wanted && Spectrum is not null) Spectrum = null;
    }

    private void OnSpectrumBandsReady()
    {
        if (Interlocked.Exchange(ref _spectrumUpdateQueued, 1) != 0) return;
        try
        {
            _dispatcher.InvokeAsync(() =>
            {
                Volatile.Write(ref _spectrumUpdateQueued, 0);
                Spectrum = _spectrumSource.Snapshot();
            });
        }
        catch (InvalidOperationException)
        {
            // The dispatcher is shutting down.
        }
    }

    private async Task InitializeLibraryAsync()
    {
        try
        {
            // The cached index shows up instantly; the scan only reads tags for new or changed files.
            ApplyLibraryEntries(await Task.Run(_library.Load));
            if (LibraryFolders.Count > 0) await ScanLibraryAsync(quiet: true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            AppLog.Default.Warning($"Loading the library failed: {ex.Message}");
            ShowToast("Couldn't load the library");
        }

        _watcher.Watch([.. LibraryFolders]);
    }

    private async Task ScanLibraryAsync(bool quiet)
    {
        if (IsLibraryScanning)
        {
            // Filesystem events that land mid-scan get one follow-up pass instead of being dropped.
            _scanQueued = true;
            return;
        }
        IsLibraryScanning = true;
        try
        {
            var result = new LibraryScanResult(LibraryEntries.Count, 0, 0);
            if (LibraryFolders.Count > 0) result = await _library.ScanAsync([.. LibraryFolders]);

            ApplyLibraryEntries(await Task.Run(_library.Load));
            if (quiet)
            {
                if (result.Added + result.Removed > 0)
                    ShowToast($"Library updated: {result.Added} added, {result.Removed} removed");
            }
            else
            {
                ShowToast($"Library scanned: {(result.Total == 1 ? "1 item" : $"{result.Total} items")}");
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            AppLog.Default.Warning($"Scanning the library failed: {ex.Message}");
            ShowToast("Couldn't scan the library");
        }
        finally
        {
            IsLibraryScanning = false;
            if (_scanQueued)
            {
                _scanQueued = false;
                _ = ScanLibraryAsync(quiet: true);
            }
        }
    }

    private void ApplyLibraryEntries(IReadOnlyList<LibraryEntry> entries)
    {
        LibraryEntries.Clear();
        foreach (var entry in entries) LibraryEntries.Add(new LibraryEntryViewModel(entry));
        ApplyLibraryGrouping();
    }

    private void ApplyLibraryGrouping()
    {
        foreach (var row in LibraryEntries) row.ApplyMode(LibraryGroup);

        ApplyLibraryOrder();
        LibraryView.GroupDescriptions.Clear();
        if (LibraryGroup != LibraryGroupMode.Songs)
            LibraryView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(LibraryEntryViewModel.GroupKey)));
        LibraryView.Refresh();
        UpdateLibraryJumpLetters();
        UpdateLibrarySummary();
    }

    /// <summary>Groups always sort by their heading; Songs mode follows the picked sort.</summary>
    private void ApplyLibraryOrder()
    {
        var ordered = OrderLibraryRows().ToList();
        for (var target = 0; target < ordered.Count; target++)
        {
            var current = LibraryEntries.IndexOf(ordered[target]);
            if (current != target) LibraryEntries.Move(current, target);
        }
    }

    private IEnumerable<LibraryEntryViewModel> OrderLibraryRows()
    {
        var byText = StringComparer.CurrentCultureIgnoreCase;
        return LibraryGroup switch
        {
            LibraryGroupMode.Artists => LibraryEntries
                .OrderBy(row => row.Entry.ArtistLabel, byText)
                .ThenBy(row => row.Entry.AlbumLabel, byText)
                .ThenBy(row => row.Title, byText),
            LibraryGroupMode.Albums => LibraryEntries
                .OrderBy(row => row.Entry.AlbumLabel, byText)
                .ThenBy(row => row.Entry.ArtistLabel, byText)
                .ThenBy(row => row.Title, byText),
            LibraryGroupMode.Folders => LibraryEntries
                .OrderBy(row => row.Entry.FolderName, byText)
                .ThenBy(row => row.Title, byText),
            _ => LibrarySort switch
            {
                LibrarySort.Artist => LibraryEntries
                    .OrderBy(row => row.Entry.ArtistLabel, byText)
                    .ThenBy(row => row.Title, byText),
                LibrarySort.Duration => LibraryEntries
                    .OrderByDescending(row => row.Entry.DurationSeconds)
                    .ThenBy(row => row.Title, byText),
                LibrarySort.Newest => LibraryEntries
                    .OrderByDescending(row => row.Entry.AddedTicks)
                    .ThenBy(row => row.Title, byText),
                _ => LibraryEntries
                    .OrderBy(row => row.Title, byText)
                    .ThenBy(row => row.Entry.ArtistLabel, byText),
            },
        };
    }

    private void UpdateLibraryJumpLetters()
    {
        LibraryJumpLetters.Clear();
        if (LibraryGroup == LibraryGroupMode.Songs && LibrarySort == LibrarySort.Title
            && LibraryEntries.Count >= LibraryJumpThreshold)
        {
            foreach (var letter in LibraryView.Cast<LibraryEntryViewModel>()
                         .Select(row => LibraryJump.LetterFor(row.Title))
                         .Distinct()
                         .OrderBy(letter => letter == '#' ? '\0' : letter))
            {
                LibraryJumpLetters.Add(letter.ToString());
            }
        }
        OnPropertyChanged(nameof(HasLibraryJump));
    }

    private bool MatchesLibraryView(LibraryEntryViewModel row)
    {
        var matchesKind = LibraryFilter switch
        {
            LibraryFilter.Music => row.Entry.Kind == MediaKind.Audio,
            LibraryFilter.Videos => row.Entry.Kind == MediaKind.Video,
            _ => true,
        };
        if (!matchesKind) return false;

        var query = LibrarySearch.Trim();
        if (query.Length == 0) return true;

        return row.Title.Contains(query, StringComparison.CurrentCultureIgnoreCase)
               || row.Entry.ArtistLabel.Contains(query, StringComparison.CurrentCultureIgnoreCase)
               || row.Entry.AlbumLabel.Contains(query, StringComparison.CurrentCultureIgnoreCase)
               || row.Entry.Folder.Contains(query, StringComparison.CurrentCultureIgnoreCase);
    }

    private void UpdateLibrarySummary()
    {
        var folders = LibraryFolders.Count;
        if (IsLibraryScanning)
        {
            LibrarySummary = "Scanning…";
        }
        else if (folders == 0)
        {
            LibrarySummary = "No folders yet";
        }
        else
        {
            var total = LibraryEntries.Count;
            var visible = LibraryEntries.Count(MatchesLibraryView);
            LibrarySummary = visible == total
                ? $"{Count(total, "item")} · {Count(folders, "folder")}"
                : $"{visible} of {total} items";
        }

        OnPropertyChanged(nameof(HasLibraryFolders));
        OnPropertyChanged(nameof(HasLibraryItems));
    }

    private static string Count(int count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";

    private const int LibraryJumpThreshold = 100;

    public bool HasLibraryFolders => LibraryFolders.Count > 0;
    public bool HasLibraryItems => LibraryEntries.Count > 0;
    public bool HasLibraryJump => LibraryJumpLetters.Count > 0;

    public string LibrarySortLabel => LibrarySort switch
    {
        LibrarySort.Artist => "Artist",
        LibrarySort.Duration => "Duration",
        LibrarySort.Newest => "Recently added",
        _ => "Title",
    };

    private void ShowToast(string message)
    {
        _onToastAction = null;
        ToastAction = null;
        ToastMessage = message;
        _toastTimer.Stop();
        _toastTimer.Interval = ToastDuration;
        _toastTimer.Start();
    }

    private void ShowToast(string message, string action, Action onAction)
    {
        ShowToast(message);
        _onToastAction = onAction;
        ToastAction = action;
        _toastTimer.Interval = ToastActionDuration;
    }

    private void RestartCurrent()
    {
        if (CurrentMedia is not { } media) return;

        _resume.Forget(media.Source);
        PositionSeconds = 0;
        ShowToast("Started over");
        SaveSettings();
    }

    private void ClearToast()
    {
        _toastTimer.Stop();
        _toastTimer.Interval = ToastDuration;
        ToastMessage = null;
        ToastAction = null;
        _onToastAction = null;
    }

    /// <summary>Track and delay choices captured when the same file reopens (repeat-one, replay).</summary>
    private sealed record SceneState(
        int AudioId, string? AudioLanguage,
        int SubtitleId, string? SubtitleLanguage, string? SubtitleName,
        TimeSpan AudioDelay, TimeSpan SubtitleDelay,
        IReadOnlyList<string> SubtitlePaths);
}
