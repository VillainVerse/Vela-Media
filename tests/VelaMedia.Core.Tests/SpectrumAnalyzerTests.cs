using VelaMedia.Core.Audio;

namespace VelaMedia.Core.Tests;

public sealed class SpectrumAnalyzerTests
{
    private const int SampleRate = 48000;
    private const int Size = 2048;

    private static float[] Sine(double frequencyHz, double amplitude = 0.8, int size = Size)
    {
        var samples = new float[size];
        for (var i = 0; i < size; i++)
            samples[i] = (float)(amplitude * Math.Sin(2 * Math.PI * frequencyHz * i / SampleRate));
        return samples;
    }

    private static int LoudestBand(double[] bands)
    {
        var index = 0;
        for (var i = 1; i < bands.Length; i++)
            if (bands[i] > bands[index]) index = i;
        return index;
    }

    [Fact]
    public void Analyze_Silence_ReturnsAllZero()
    {
        var bands = new SpectrumAnalyzer().Analyze(new float[Size], SampleRate);
        Assert.All(bands, value => Assert.Equal(0, value));
    }

    [Fact]
    public void Analyze_OneKilobyteSine_PeaksInItsBand()
    {
        var analyzer = new SpectrumAnalyzer();
        var bands = analyzer.Analyze(Sine(1000), SampleRate);

        var loudest = LoudestBand(bands);
        var center = analyzer.BandCenterFrequency(loudest);
        Assert.InRange(center, 800, 1250);
        Assert.True(bands[loudest] > 0.8, $"peak was {bands[loudest]:F2}");
    }

    [Fact]
    public void Analyze_HighSine_PeaksInHighBand()
    {
        var analyzer = new SpectrumAnalyzer();
        var bands = analyzer.Analyze(Sine(8000), SampleRate);

        var loudest = LoudestBand(bands);
        Assert.InRange(analyzer.BandCenterFrequency(loudest), 6000, 11000);
    }

    [Fact]
    public void Analyze_LeavesTheRestOfTheSpectrumQuiet()
    {
        var analyzer = new SpectrumAnalyzer();
        var bands = analyzer.Analyze(Sine(440), SampleRate);

        var loudest = LoudestBand(bands);
        var farBands = bands.Where((_, index) => Math.Abs(index - loudest) > 6).ToArray();
        Assert.All(farBands, value => Assert.True(value < 0.5, $"far band was {value:F2}"));
    }

    [Fact]
    public void Analyze_ValuesStayInRange()
    {
        var bands = new SpectrumAnalyzer().Analyze(Sine(3000, amplitude: 4), SampleRate);
        Assert.All(bands, value => Assert.InRange(value, 0, 1));
    }

    [Fact]
    public void Analyze_ShortInput_ReturnsZeros()
    {
        var bands = new SpectrumAnalyzer().Analyze(new float[32], SampleRate);
        Assert.All(bands, value => Assert.Equal(0, value));
    }

    [Fact]
    public void BandEdges_AreAscending()
    {
        var analyzer = new SpectrumAnalyzer(bandCount: 28);
        var centers = Enumerable.Range(0, 28).Select(analyzer.BandCenterFrequency).ToArray();
        for (var i = 1; i < centers.Length; i++) Assert.True(centers[i] > centers[i - 1]);
    }
}
