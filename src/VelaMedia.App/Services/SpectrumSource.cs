using NAudio.Wave;
using VelaMedia.Core.Audio;
using VelaMedia.Core.Logging;

// WasapiLoopbackCapture still targets the default render device and keeps its simple WaveInEventArgs
// callback; NAudio's replacement recorder exists for span-based and per-process capture, neither of which is needed here.
#pragma warning disable CS0618

namespace VelaMedia.App.Services;

/// <summary>
/// Taps the default output device with WASAPI loopback and publishes FFT bands for the visualizer.
/// Loopback hears everything the machine plays, so the bands match the app's own audio exactly and
/// need no cooperation from libvlc's audio callbacks.
/// </summary>
public sealed class SpectrumSource : IDisposable
{
    public const int BandCount = 28;
    private const int FftSize = 2048;
    private const int HistorySize = 8192;
    private static readonly long MinAnalysisTicks = TimeSpan.FromMilliseconds(20).Ticks;

    private readonly SpectrumAnalyzer _analyzer = new(BandCount);
    private readonly float[] _history = new float[HistorySize];
    private readonly float[] _linear = new float[FftSize];
    private readonly float[] _bands = new float[BandCount];
    private readonly object _sync = new();

    private WasapiLoopbackCapture? _capture;
    private WaveFormat? _format;
    private int _writeIndex;
    private int _historyLength;
    private long _lastAnalysisTicks;
    private volatile bool _running;

    /// <summary>Raised on the capture thread whenever new bands have been published.</summary>
    public event Action? BandsReady;

    public bool IsRunning => _running;

    /// <summary>Copies the latest bands so the UI can read them without racing the capture thread.</summary>
    public float[] Snapshot()
    {
        lock (_sync) return (float[])_bands.Clone();
    }

    public void Start()
    {
        if (_running) return;

        try
        {
            var capture = new WasapiLoopbackCapture();
            capture.DataAvailable += OnDataAvailable;
            capture.RecordingStopped += OnRecordingStopped;
            capture.StartRecording();
            _capture = capture;
            _format = capture.WaveFormat;
            _running = true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            AppLog.Default.Warning($"Visualizer capture unavailable: {ex.Message}");
            _capture = null;
            _running = false;
        }
    }

    public void Stop()
    {
        var capture = _capture;
        _capture = null;
        _format = null;
        _running = false;
        if (capture is null) return;

        capture.DataAvailable -= OnDataAvailable;
        capture.RecordingStopped -= OnRecordingStopped;
        try
        {
            capture.StopRecording();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            AppLog.Default.Warning($"Visualizer capture stop failed: {ex.Message}");
        }

        capture.Dispose();

        lock (_sync)
        {
            Array.Clear(_bands);
            Array.Clear(_history);
            _writeIndex = 0;
            _historyLength = 0;
        }

        BandsReady?.Invoke();
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (!_running) return;

        var format = _format;
        if (format is null) return;
        var channels = Math.Max(1, format.Channels);
        var frameBytes = format.BitsPerSample / 8 * channels;
        if (frameBytes <= 0 || e.BytesRecorded <= 0) return;

        var frames = e.BytesRecorded / frameBytes;
        if (frames <= 0) return;

        if (!Monitor.TryEnter(_sync)) return;
        try
        {
            if (format.Encoding == WaveFormatEncoding.IeeeFloat && format.BitsPerSample == 32)
            {
                for (var frame = 0; frame < frames; frame++)
                {
                    var sum = 0f;
                    for (var channel = 0; channel < channels; channel++)
                    {
                        var offset = (frame * channels + channel) * 4;
                        sum += BitConverter.ToSingle(e.Buffer, offset);
                    }

                    Push(sum / channels);
                }
            }
            else if (format.BitsPerSample == 16)
            {
                for (var frame = 0; frame < frames; frame++)
                {
                    var sum = 0f;
                    for (var channel = 0; channel < channels; channel++)
                    {
                        var offset = (frame * channels + channel) * 2;
                        sum += BitConverter.ToInt16(e.Buffer, offset) / 32768f;
                    }

                    Push(sum / channels);
                }
            }
            else if (format.BitsPerSample == 24)
            {
                for (var frame = 0; frame < frames; frame++)
                {
                    var sum = 0f;
                    for (var channel = 0; channel < channels; channel++)
                    {
                        var offset = (frame * channels + channel) * 3;
                        var sample = e.Buffer[offset] | (e.Buffer[offset + 1] << 8) | (e.Buffer[offset + 2] << 16);
                        if ((sample & 0x800000) != 0) sample |= unchecked((int)0xFF000000);
                        sum += sample / 8388608f;
                    }

                    Push(sum / channels);
                }
            }
            else if (format.Encoding == WaveFormatEncoding.Pcm && format.BitsPerSample == 32)
            {
                for (var frame = 0; frame < frames; frame++)
                {
                    var sum = 0f;
                    for (var channel = 0; channel < channels; channel++)
                    {
                        var offset = (frame * channels + channel) * 4;
                        sum += BitConverter.ToInt32(e.Buffer, offset) / 2147483648f;
                    }

                    Push(sum / channels);
                }
            }
            else
            {
                return;
            }

            Analyze(DateTime.UtcNow.Ticks, format.SampleRate);
        }
        finally
        {
            Monitor.Exit(_sync);
        }

        BandsReady?.Invoke();
    }

    private void Push(float sample)
    {
        _history[_writeIndex] = sample;
        _writeIndex = (_writeIndex + 1) % HistorySize;
        if (_historyLength < HistorySize) _historyLength++;
    }

    private void Analyze(long nowTicks, int sampleRate)
    {
        if (nowTicks - _lastAnalysisTicks < MinAnalysisTicks) return;
        if (_historyLength < FftSize) return;

        _lastAnalysisTicks = nowTicks;

        var start = (_writeIndex - FftSize + HistorySize) % HistorySize;
        var first = Math.Min(FftSize, HistorySize - start);
        Array.Copy(_history, start, _linear, 0, first);
        if (first < FftSize) Array.Copy(_history, 0, _linear, first, FftSize - first);

        var bands = _analyzer.Analyze(_linear, sampleRate);
        for (var i = 0; i < BandCount; i++) _bands[i] = (float)bands[i];
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        if (e.Exception is not null)
        {
            AppLog.Default.Warning($"Visualizer capture stopped: {e.Exception.Message}");
        }

        _running = false;
    }

    public void Dispose() => Stop();
}
