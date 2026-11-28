namespace VelaMedia.Core.Audio;

/// <summary>
/// Turns a block of mono PCM into log-spaced spectrum bands scaled to 0..1 for visualizers.
/// Pure math so the mapping is unit-tested; the UI smooths between calls.
/// </summary>
public sealed class SpectrumAnalyzer
{
    public const double DefaultMinDb = -70;
    public const double DefaultMaxDb = -10;

    private readonly int _bandCount;
    private readonly double[] _bandEdges;
    private readonly double _minDb;
    private readonly double _maxDb;
    private float[] _re = [];
    private float[] _im = [];

    public SpectrumAnalyzer(int bandCount = 28, double minFrequency = 40, double maxFrequency = 16000,
        double minDb = DefaultMinDb, double maxDb = DefaultMaxDb)
    {
        if (bandCount < 1) throw new ArgumentOutOfRangeException(nameof(bandCount));
        if (minFrequency <= 0 || maxFrequency <= minFrequency) throw new ArgumentOutOfRangeException(nameof(maxFrequency));
        if (maxDb <= minDb) throw new ArgumentOutOfRangeException(nameof(maxDb));

        _bandCount = bandCount;
        _minDb = minDb;
        _maxDb = maxDb;
        _bandEdges = new double[bandCount + 1];
        var ratio = maxFrequency / minFrequency;
        for (var i = 0; i <= bandCount; i++) _bandEdges[i] = minFrequency * Math.Pow(ratio, i / (double)bandCount);
    }

    /// <summary>Center frequency of a band, useful for labels and tests.</summary>
    public double BandCenterFrequency(int index) =>
        Math.Sqrt(_bandEdges[index] * _bandEdges[index + 1]);

    /// <summary>Analyzes the samples (the most recent ones are used) and returns one value per band.</summary>
    public double[] Analyze(ReadOnlySpan<float> samples, int sampleRate)
    {
        var bands = new double[_bandCount];
        if (sampleRate <= 0 || samples.Length < 64) return bands;

        var size = 1;
        while (size * 2 <= samples.Length) size *= 2;
        if (size < 64) return bands;

        if (_re.Length != size)
        {
            _re = new float[size];
            _im = new float[size];
        }

        var windowSum = 0f;
        var offset = samples.Length - size;
        for (var i = 0; i < size; i++)
        {
            var window = 0.5f * (1 - MathF.Cos(2 * MathF.PI * i / (size - 1)));
            windowSum += window;
            _re[i] = samples[offset + i] * window;
            _im[i] = 0;
        }

        Fft(_re, _im);

        var binHz = (double)sampleRate / size;
        var light = 4.0 / windowSum; // Hann peaks read ~A*sum/2, so 2/sum keeps a full-scale sine at 0 dB
        for (var band = 0; band < _bandCount; band++)
        {
            var startBin = Math.Max(1, (int)Math.Ceiling(_bandEdges[band] / binHz));
            var endBin = Math.Min(size / 2, (int)Math.Ceiling(_bandEdges[band + 1] / binHz));
            if (endBin <= startBin) endBin = Math.Min(size / 2, startBin + 1);

            var peak = 0.0;
            for (var bin = startBin; bin < endBin; bin++)
            {
                var amplitude = Math.Sqrt((double)_re[bin] * _re[bin] + (double)_im[bin] * _im[bin]) * light;
                if (amplitude > peak) peak = amplitude;
            }

            var db = 20 * Math.Log10(peak + 1e-12);
            bands[band] = Math.Clamp((db - _minDb) / (_maxDb - _minDb), 0, 1);
        }

        return bands;
    }

    private static void Fft(float[] re, float[] im)
    {
        var n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            var bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j)
            {
                (re[i], re[j]) = (re[j], re[i]);
                (im[i], im[j]) = (im[j], im[i]);
            }
        }

        for (var length = 2; length <= n; length <<= 1)
        {
            var angle = -2 * Math.PI / length;
            var stepRe = (float)Math.Cos(angle);
            var stepIm = (float)Math.Sin(angle);
            for (var start = 0; start < n; start += length)
            {
                float curRe = 1, curIm = 0;
                var half = length / 2;
                for (var k = 0; k < half; k++)
                {
                    int a = start + k, b = start + k + half;
                    var tRe = curRe * re[b] - curIm * im[b];
                    var tIm = curRe * im[b] + curIm * re[b];
                    re[b] = re[a] - tRe;
                    im[b] = im[a] - tIm;
                    re[a] += tRe;
                    im[a] += tIm;
                    var nextRe = curRe * stepRe - curIm * stepIm;
                    curIm = curRe * stepIm + curIm * stepRe;
                    curRe = nextRe;
                }
            }
        }
    }
}
