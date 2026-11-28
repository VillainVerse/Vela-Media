using System.Globalization;
using LibVLCSharp.Shared;
using LibVLCSharp.Shared.Structures;
using VelaMedia.Core.Logging;
using VelaMedia.Core.Media;
using VelaMedia.Core.Playback;
using VelaMedia.Core.Settings;
using MediaTrack = VelaMedia.Core.Playback.MediaTrack;
using VlcMedia = LibVLCSharp.Shared.Media;
using VlcMediaPlayer = LibVLCSharp.Shared.MediaPlayer;

namespace VelaMedia.Engine.Vlc;

public sealed class VlcPlaybackEngine : IPlaybackEngine
{
    private LibVLC _libVlc;
    private LibVLC? _thumbnailLibVlc;
    private VlcMedia? _media;
    private volatile PlaybackState _state = PlaybackState.Idle;
    private int _volume = 80;
    private bool _isMuted;
    private long _pendingSeekMs = -1;
    private bool _hasStartTime;
    private float _rate = 1f;
    private long _audioDelayUs;
    private long _subtitleDelayUs;
    private string? _aspectRatio;
    private double _zoom;
    private volatile int _rotation;
    private int _libVlcRotation;
    private VideoDeinterlace _deinterlace = VideoDeinterlace.Off;
    private HardwareDecodingMode _hardwareDecoding = HardwareDecodingMode.Auto;
    private long _lastPositionMs;
    private bool _softwareRetry;
    private int _hwFallbackPending;
    private bool _pauseAfterOpen;
    private readonly SemaphoreSlim _thumbnailGate = new(1, 1);
    private VlcMediaPlayer? _thumbnailPlayer;
    private IntPtr _thumbnailWindow;
    private bool _disposed;

    public VlcPlaybackEngine()
    {
        try
        {
            LibVLCSharp.Shared.Core.Initialize();
        }
        catch (Exception ex)
        {
            AppLog.Default.Error("libvlc could not be loaded", ex);
            throw new InvalidOperationException(
                "The VLC engine could not be loaded. VELA-Media ships with libvlc, so reinstall the app and try again.", ex);
        }

        // Warnings carry libvlc's hardware-decoder diagnostics; without them a failed decoder is silent.
        _libVlc = CreateLibVlc(0);
        _libVlc.Log += OnLibVlcLog;

        Player = CreatePlayer(_libVlc);
        WirePlayer(Player);
    }

    private static LibVLC CreateLibVlc(int rotation)
    {
        // libvlc 3 only builds the video-filter chain from instance options; media options are ignored,
        // so a rotated player needs its own instance.
        var options = new List<string> { "--no-video-title-show", "--verbose=1" };
        if (rotation != 0)
        {
            options.Add("--video-filter=transform");
            options.Add("--transform-type=" + rotation.ToString(CultureInfo.InvariantCulture));
        }
        return new LibVLC([.. options]);
    }

    private static VlcMediaPlayer CreatePlayer(LibVLC libVlc) => new(libVlc)
    {
        EnableMouseInput = false,
        EnableKeyInput = false,
    };

    private void WirePlayer(VlcMediaPlayer player)
    {
        player.Opening += (_, _) => SetState(PlaybackState.Opening);
        player.Playing += OnPlaying;
        player.Paused += (_, _) => SetState(PlaybackState.Paused);
        player.Stopped += (_, _) => SetState(PlaybackState.Stopped);
        player.EndReached += (_, _) => SetState(PlaybackState.Ended);
        player.EncounteredError += OnEncounteredError;
        player.TimeChanged += (_, e) =>
        {
            Interlocked.Exchange(ref _lastPositionMs, e.Time);
            PositionChanged?.Invoke(this, TimeSpan.FromMilliseconds(e.Time));
        };
        player.LengthChanged += (_, e) => DurationChanged?.Invoke(this, TimeSpan.FromMilliseconds(e.Length));
        player.ESAdded += (_, _) => TracksChanged?.Invoke(this, EventArgs.Empty);
        player.ESDeleted += (_, _) => TracksChanged?.Invoke(this, EventArgs.Empty);
        player.ESSelected += (_, _) => TracksChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The native player, exposed so the UI layer can attach a video surface.</summary>
    public VlcMediaPlayer Player { get; private set; }

    /// <summary>Raised when rotation changes force a new native player; the video surface must rebind.</summary>
    public event EventHandler<VlcMediaPlayer>? PlayerRecreated;

    public PlaybackState State => _state;
    public MediaItem? CurrentMedia { get; private set; }
    public TimeSpan Position => TimeSpan.FromMilliseconds(Math.Max(0, Player.Time));
    public TimeSpan Duration => TimeSpan.FromMilliseconds(Math.Max(0, Player.Length));
    public bool IsSeekable => Player.IsSeekable;

    public int Volume
    {
        get => _volume;
        set
        {
            _volume = Math.Clamp(value, 0, 100);
            Player.Volume = _volume;
        }
    }

    public bool IsMuted
    {
        get => _isMuted;
        set
        {
            _isMuted = value;
            Player.Mute = value;
        }
    }

    public double Rate
    {
        get => _rate;
        set
        {
            _rate = (float)value;
            Player.SetRate(_rate);
        }
    }

    public TimeSpan AudioDelay
    {
        get => TimeSpan.FromMicroseconds(_audioDelayUs);
        set
        {
            _audioDelayUs = (long)value.TotalMicroseconds;
            Player.SetAudioDelay(_audioDelayUs);
        }
    }

    public TimeSpan SubtitleDelay
    {
        get => TimeSpan.FromMicroseconds(_subtitleDelayUs);
        set
        {
            _subtitleDelayUs = (long)value.TotalMicroseconds;
            Player.SetSpuDelay(_subtitleDelayUs);
        }
    }

    public string? AspectRatio
    {
        get => _aspectRatio;
        set
        {
            _aspectRatio = value;
            if (!_disposed) Player.AspectRatio = value;
        }
    }

    public double Zoom
    {
        get => _zoom;
        set
        {
            _zoom = Math.Max(0, value);
            if (!_disposed) Player.Scale = (float)_zoom;
        }
    }

    public int Rotation
    {
        get => _rotation;
        set
        {
            var normalized = ((value % 360) + 360) % 360;
            if (normalized == _rotation) return;

            _rotation = normalized;
            if (_disposed) return;

            if (CurrentMedia is null) SwapLibVlc(previousMedia: null, resumeMs: -1, wasPaused: false);
            else RebuildMedia(forceSoftwareDecode: false, replaceLibVlc: normalized != _libVlcRotation);
        }
    }

    public VideoDeinterlace Deinterlace
    {
        get => _deinterlace;
        set
        {
            _deinterlace = value;
            if (!_disposed) Player.SetDeinterlace(DeinterlaceOption(value));
        }
    }

    public HardwareDecodingMode HardwareDecoding
    {
        get => _hardwareDecoding;
        set => _hardwareDecoding = value;
    }

    public event EventHandler? HardwareDecodingFailed;

    public IReadOnlyList<MediaTrack> AudioTracks => ToTracks(Player.AudioTrackDescription, TrackType.Audio);
    public IReadOnlyList<MediaTrack> SubtitleTracks => ToTracks(Player.SpuDescription, TrackType.Text);
    public int AudioTrack => Player.AudioTrack;
    public int SubtitleTrack => Player.Spu;

    public event EventHandler<PlaybackState>? StateChanged;
    public event EventHandler<TimeSpan>? PositionChanged;
    public event EventHandler<TimeSpan>? DurationChanged;
    public event EventHandler? TracksChanged;

    public void Open(MediaItem item, TimeSpan startAt = default)
    {
        if (_rotation != _libVlcRotation)
        {
            // The new item's media replaces the old one below; there is nothing to resume.
            SwapLibVlc(previousMedia: _media, resumeMs: -1, wasPaused: false, recreateMedia: false);
            _media = null;
        }

        var previous = _media;
        _media = CreateMedia(item, startAt, forceSoftwareDecode: false);
        _hasStartTime = startAt > TimeSpan.Zero;
        CurrentMedia = item;
        Interlocked.Exchange(ref _pendingSeekMs, -1);
        Interlocked.Exchange(ref _lastPositionMs, 0);
        _audioDelayUs = 0;
        _subtitleDelayUs = 0;
        // A new item deserves a fresh hardware-decoding attempt even if the last one fell back.
        _softwareRetry = false;
        _pauseAfterOpen = false;

        Player.Play(_media);
        previous?.Dispose();
    }

    private VlcMedia CreateMedia(MediaItem item, TimeSpan startAt, bool forceSoftwareDecode)
    {
        var media = item.IsStream
            ? new VlcMedia(_libVlc, new Uri(item.Source))
            : new VlcMedia(_libVlc, item.Source, FromType.FromPath);

        if (startAt > TimeSpan.Zero)
            media.AddOption(":start-time=" + startAt.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture));

        var software = forceSoftwareDecode || _hardwareDecoding == HardwareDecodingMode.Off;

        // The transform filter only accepts CPU frames; hardware decoding surfaces bypass it.
        if (_rotation != 0) software = true;

        if (software)
            media.AddOption(":avcodec-hw=none");

        return media;
    }

    public void Play()
    {
        if (_media is null) return;

        var restarting = _state is PlaybackState.Ended or PlaybackState.Stopped or PlaybackState.Error;
        // libvlc follows EndReached with a Stopped event but keeps the finished input alive, and Play()
        // on that input is a no-op; Stop() tears it down (and is harmless after a real stop).
        if (restarting) Player.Stop();

        // The resume start time is baked into the media, so a restart would otherwise jump back to it.
        if (restarting && _hasStartTime) Interlocked.CompareExchange(ref _pendingSeekMs, 0, -1);

        Player.Play();
    }

    public void Pause() => Player.SetPause(true);

    public void TogglePlayPause()
    {
        if (_state == PlaybackState.Playing) Pause();
        else Play();
    }

    public void Stop() => Player.Stop();

    public void Seek(TimeSpan position)
    {
        if (_media is null) return;

        var ms = (long)Math.Max(0, position.TotalMilliseconds);
        if (_state is PlaybackState.Ended or PlaybackState.Stopped or PlaybackState.Error)
        {
            Interlocked.Exchange(ref _pendingSeekMs, ms);
            Play();
            return;
        }

        if (Player.IsSeekable) Player.Time = ms;
    }

    public void SelectAudioTrack(int id) => Player.SetAudioTrack(id);

    public void SelectSubtitleTrack(int id) => Player.SetSpu(id);

    public bool AddSubtitleFile(string path) =>
        _media is not null && Player.AddSlave(MediaSlaveType.Subtitle, new Uri(path).AbsoluteUri, select: true);

    public bool TakeSnapshot(string path)
    {
        if (_media is null || _state != PlaybackState.Playing) return false;

        // Encoding the frame runs on the calling thread, so keep it off the UI.
        ThreadPool.QueueUserWorkItem(_ => Player.TakeSnapshot(0, path, 0, 0));
        return true;
    }

    public void AttachThumbnailWindow(IntPtr hwnd)
    {
        _thumbnailWindow = hwnd;
        if (_thumbnailPlayer is not null) _thumbnailPlayer.Hwnd = hwnd;
    }

    public async Task<bool> CaptureThumbnailAsync(MediaItem item, TimeSpan position, string path, CancellationToken cancellationToken = default)
    {
        if (_disposed) return false;

        await _thumbnailGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_disposed) return false;

            var player = _thumbnailPlayer ??= CreateThumbnailPlayer();
            var thumbLibVlc = _thumbnailLibVlc!;
            using var media = item.IsStream
                ? new VlcMedia(thumbLibVlc, new Uri(item.Source))
                : new VlcMedia(thumbLibVlc, item.Source, FromType.FromPath);
            media.AddOption(":start-time=" + Math.Max(0, position.TotalSeconds).ToString("0.###", CultureInfo.InvariantCulture));
            media.AddOption(":no-audio");
            // Hover previews must never compete with playback for a hardware decoder.
            media.AddOption(":avcodec-hw=none");

            var playing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var voutReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnPlaying(object? s, EventArgs e) => playing.TrySetResult();
            void OnVout(object? s, MediaPlayerVoutEventArgs e) => voutReady.TrySetResult();

            player.Playing += OnPlaying;
            player.Vout += OnVout;
            try
            {
                try { File.Delete(path); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* a locked stale file is fine */ }

                if (!player.Play(media)) return false;
                if (!await CompletesWithinAsync(playing.Task, cancellationToken).ConfigureAwait(false)) return false;

                // Snapshots are refused until the vout exists; Playing alone can lead it by ~0.5s.
                await CompletesWithinAsync(voutReady.Task, cancellationToken).ConfigureAwait(false);

                // The vout shows its preroll frame first; wait until playback passes the
                // requested time so the snapshot is the frame the user is hovering over.
                var targetMs = (long)position.TotalMilliseconds + 200;
                for (var i = 0; i < 40 && player.Time < targetMs; i++)
                    await Task.Delay(100, cancellationToken).ConfigureAwait(false);

                var took = false;
                for (var attempt = 0; attempt < 5 && !took; attempt++)
                {
                    took = player.TakeSnapshot(0, path, 0, 0);
                    if (!took) await Task.Delay(250, cancellationToken).ConfigureAwait(false);
                }
                if (!took) return false;

                for (var i = 0; i < 40; i++)
                {
                    if (File.Exists(path) && new FileInfo(path).Length > 0) return true;
                    await Task.Delay(100, cancellationToken).ConfigureAwait(false);
                }
                return false;
            }
            finally
            {
                player.Playing -= OnPlaying;
                player.Vout -= OnVout;
                try { player.Stop(); }
                catch (Exception) { /* already released or disposed */ }
            }
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        finally
        {
            _thumbnailGate.Release();
        }
    }

    private static void ThumbTrace(string message)
    {
        if (Environment.GetEnvironmentVariable("VELA_MEDIA_TRACE") is not { Length: > 0 }) return;
        try
        {
            File.AppendAllText(Path.Combine(Path.GetTempPath(), "vela-thumb.log"),
                DateTime.Now.ToString("HH:mm:ss.fff") + " " + message + Environment.NewLine);
        }
        catch (Exception) { /* diagnostics only */ }
    }

    private VlcMediaPlayer CreateThumbnailPlayer()
    {
        // Thumbnails always want the plain instance: playback rotation must not leak into library art.
        _thumbnailLibVlc ??= new LibVLC("--no-video-title-show", "--verbose=1");
        return new(_thumbnailLibVlc)
        {
            EnableMouseInput = false,
            EnableKeyInput = false,
            Hwnd = _thumbnailWindow,
        };
    }

    private static async Task<bool> CompletesWithinAsync(Task task, CancellationToken cancellationToken, int timeoutMs = 4000)
    {
        var completed = await Task.WhenAny(task, Task.Delay(timeoutMs, cancellationToken)).ConfigureAwait(false);
        return completed == task;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        Player.Stop();
        Player.Dispose();
        _thumbnailPlayer?.Dispose();
        _thumbnailLibVlc?.Dispose();
        _media?.Dispose();
        _libVlc.Log -= OnLibVlcLog;
        _libVlc.Dispose();
    }

    private void OnLibVlcLog(object? sender, LogEventArgs e)
    {
        if (e.Level < LibVLCSharp.Shared.LogLevel.Warning || string.IsNullOrEmpty(e.Message)) return;
        if (_hardwareDecoding != HardwareDecodingMode.Auto || _softwareRetry) return;

        // e.g. "avcodec: Hardware acceleration for h264 is not available" or "... decoder failed".
        var message = e.Message;
        var mentionsDecoder = message.Contains("hardware", StringComparison.OrdinalIgnoreCase) &&
                              (message.Contains("decod", StringComparison.OrdinalIgnoreCase) ||
                               message.Contains("accel", StringComparison.OrdinalIgnoreCase));
        if (!mentionsDecoder) return;

        var failed = message.Contains("fail", StringComparison.OrdinalIgnoreCase) ||
                     message.Contains("cannot", StringComparison.OrdinalIgnoreCase) ||
                     message.Contains("unable", StringComparison.OrdinalIgnoreCase) ||
                     message.Contains("not available", StringComparison.OrdinalIgnoreCase);
        if (failed) QueueSoftwareFallback();
    }

    private void OnEncounteredError(object? sender, EventArgs e)
    {
        // A decoder error during startup usually means the hardware path failed; try software once.
        if (_hardwareDecoding == HardwareDecodingMode.Auto && !_softwareRetry && CurrentMedia is not null)
        {
            QueueSoftwareFallback();
            return;
        }

        SetState(PlaybackState.Error);
    }

    private void QueueSoftwareFallback()
    {
        if (_disposed || _softwareRetry || CurrentMedia is null) return;
        if (Interlocked.Exchange(ref _hwFallbackPending, 1) == 1) return;

        ThreadPool.QueueUserWorkItem(_ =>
        {
            try { FallBackToSoftwareDecoding(); }
            finally { Interlocked.Exchange(ref _hwFallbackPending, 0); }
        });
    }

    private void FallBackToSoftwareDecoding()
    {
        if (_disposed || _softwareRetry || _media is null || CurrentMedia is null) return;
        if (_hardwareDecoding != HardwareDecodingMode.Auto) return;

        _softwareRetry = true;
        AppLog.Default.Warning("Hardware decoding failed for the current media; retrying in software.");
        RebuildMedia(forceSoftwareDecode: true);
        HardwareDecodingFailed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Recreates the input with the current video options, resuming at the current position.</summary>
    private void RebuildMedia(bool forceSoftwareDecode, bool replaceLibVlc = false)
    {
        if (CurrentMedia is null) return;
        if (!replaceLibVlc && _media is null) return;

        var active = _state is PlaybackState.Playing or PlaybackState.Opening or PlaybackState.Paused;
        var resumeMs = active
            ? (Player.IsSeekable ? Player.Time : Interlocked.Read(ref _lastPositionMs))
            : -1;
        var wasPaused = _state == PlaybackState.Paused;

        if (replaceLibVlc)
        {
            SwapLibVlc(previousMedia: _media, resumeMs, wasPaused);
        }
        else
        {
            var previous = _media;
            _media = CreateMedia(CurrentMedia, TimeSpan.Zero, forceSoftwareDecode);
            _hasStartTime = false;
            Interlocked.Exchange(ref _pendingSeekMs, resumeMs > 0 ? resumeMs : -1);
            _pauseAfterOpen = wasPaused;

            if (active)
            {
                Player.Play(_media);
            }
            else if (_state is PlaybackState.Stopped or PlaybackState.Ended)
            {
                // Re-render the changed picture instead of leaving the video surface blank.
                _pauseAfterOpen = true;
                Player.Play(_media);
            }
            previous?.Dispose();
        }
    }

    /// <summary>
    /// Replaces libvlc and the native player, keeping the video surface and resuming the current input.
    /// </summary>
    private void SwapLibVlc(VlcMedia? previousMedia, long resumeMs, bool wasPaused, bool recreateMedia = true)
    {
        var hwnd = Player.Hwnd;
        try { Player.Stop(); }
        catch (Exception) { /* the player may already be released */ }
        Player.Dispose();
        previousMedia?.Dispose();
        _libVlc.Log -= OnLibVlcLog;
        _libVlc.Dispose();

        _libVlc = CreateLibVlc(_rotation);
        _libVlcRotation = _rotation;
        _libVlc.Log += OnLibVlcLog;

        Player = CreatePlayer(_libVlc);
        Player.Hwnd = hwnd;
        WirePlayer(Player);
        PlayerRecreated?.Invoke(this, Player);

        if (!recreateMedia || CurrentMedia is null) return;

        _media = CreateMedia(CurrentMedia, TimeSpan.Zero, forceSoftwareDecode: false);
        _hasStartTime = false;
        Interlocked.Exchange(ref _pendingSeekMs, resumeMs > 0 ? resumeMs : -1);
        _pauseAfterOpen = wasPaused;

        if (resumeMs >= 0 || wasPaused)
        {
            Player.Play(_media);
        }
        else if (_state is PlaybackState.Stopped or PlaybackState.Ended)
        {
            _pauseAfterOpen = true;
            Player.Play(_media);
        }
    }

    private static string? DeinterlaceOption(VideoDeinterlace mode) => mode switch
    {
        VideoDeinterlace.Off => null,
        VideoDeinterlace.Auto => "auto",
        VideoDeinterlace.Blend => "blend",
        VideoDeinterlace.Linear => "linear",
        VideoDeinterlace.Yadif => "yadif",
        _ => null,
    };

    private void OnPlaying(object? sender, EventArgs e)
    {
        SetState(PlaybackState.Playing);
        // libvlc must not be called from inside its own event callbacks, so defer to the thread pool.
        ThreadPool.QueueUserWorkItem(_ => ApplyDeferredPlaybackSettings());
    }

    private void ApplyDeferredPlaybackSettings()
    {
        if (_disposed) return;

        // Volume set before an audio output exists is ignored by libvlc, so reapply once playing.
        Player.Volume = _volume;
        Player.Mute = _isMuted;
        // Delays belong to the input, which libvlc recreates when replaying after the end or a stop.
        Player.SetRate(_rate);
        if (_audioDelayUs != 0) Player.SetAudioDelay(_audioDelayUs);
        if (_subtitleDelayUs != 0) Player.SetSpuDelay(_subtitleDelayUs);

        // Aspect, zoom and deinterlacing are runtime properties that a rebuilt input resets.
        Player.AspectRatio = _aspectRatio;
        Player.Scale = (float)_zoom;
        Player.SetDeinterlace(DeinterlaceOption(_deinterlace));

        var seekMs = Interlocked.Exchange(ref _pendingSeekMs, -1);
        if (seekMs >= 0 && Player.IsSeekable) Player.Time = seekMs;

        if (_pauseAfterOpen)
        {
            _pauseAfterOpen = false;
            // Pausing inside the Playing callback leaves the surface blank because no frame has been drawn yet.
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    Task.Delay(250).Wait();
                    if (!_disposed) Player.SetPause(true);
                }
                catch (Exception) { /* the engine or player may be gone already */ }
            });
        }
    }

    /// <summary>
    /// libvlc's descriptions carry little more than an id and a name, so language and codec come from the parsed media.
    /// </summary>
    private IReadOnlyList<MediaTrack> ToTracks(TrackDescription[] descriptions, TrackType type)
    {
        var details = TrackDetails(type);
        return [.. descriptions
            .Where(d => d.Id != MediaTrack.None)
            .Select(d =>
            {
                details.TryGetValue(d.Id, out var detail);
                var language = string.IsNullOrWhiteSpace(detail.Language) ? null : detail.Language;
                var codec = FourCcToString(detail.Codec);
                return new MediaTrack(d.Id, TrackLabels.Build(d.Name, language, codec, d.Id), language);
            })];
    }

    private Dictionary<int, LibVLCSharp.Shared.MediaTrack> TrackDetails(TrackType type)
    {
        var map = new Dictionary<int, LibVLCSharp.Shared.MediaTrack>();
        try
        {
            // Populated once libvlc has parsed or played the media; empty before that.
            foreach (var track in _media?.Tracks ?? [])
                if (track.TrackType == type) map.TryAdd(track.Id, track);
        }
        catch (Exception)
        {
            // The media can be released while a track refresh is in flight; ids and names still work without details.
        }
        return map;
    }

    /// <summary>The codec is a packed four-character code, e.g. 'aac ' or 'a52 '.</summary>
    private static string? FourCcToString(uint fourCc)
    {
        if (fourCc == 0) return null;
        Span<char> chars = stackalloc char[4];
        chars[0] = (char)(fourCc & 0xFF);
        chars[1] = (char)((fourCc >> 8) & 0xFF);
        chars[2] = (char)((fourCc >> 16) & 0xFF);
        chars[3] = (char)((fourCc >> 24) & 0xFF);
        var text = new string(chars).Trim('\0', ' ');
        return text.Length == 0 ? null : text;
    }

    private void SetState(PlaybackState state)
    {
        _state = state;
        StateChanged?.Invoke(this, state);
    }
}
