using VelaMedia.Core.Playback;

namespace VelaMedia.Core.Tests;

public class PlaybackRatesTests
{
    [Theory]
    [InlineData(1.0, 1.25)]
    [InlineData(0.25, 0.5)]
    [InlineData(1.1, 1.25)]
    [InlineData(3.0, 3.0)]
    [InlineData(10.0, 3.0)]
    public void Faster_MovesToNextStep_AndClampsAtTheTop(double rate, double expected) =>
        Assert.Equal(expected, PlaybackRates.Faster(rate));

    [Theory]
    [InlineData(1.0, 0.75)]
    [InlineData(3.0, 2.5)]
    [InlineData(1.1, 1.0)]
    [InlineData(0.25, 0.25)]
    [InlineData(0.1, 0.25)]
    public void Slower_MovesToPreviousStep_AndClampsAtTheBottom(double rate, double expected) =>
        Assert.Equal(expected, PlaybackRates.Slower(rate));

    [Fact]
    public void Faster_TreatsNearlyEqualRateAsOnTheStep()
    {
        Assert.Equal(1.5, PlaybackRates.Faster(1.2500001));
        Assert.Equal(1.0, PlaybackRates.Slower(1.2499999));
    }

    [Theory]
    [InlineData(1.0, "1×")]
    [InlineData(1.25, "1.25×")]
    [InlineData(0.5, "0.5×")]
    public void Format_UsesShortMultiplier(double rate, string expected) =>
        Assert.Equal(expected, PlaybackRates.Format(rate));

    [Fact]
    public void Steps_AreAscendingAndContainNormal()
    {
        Assert.Equal(PlaybackRates.Steps.Order(), PlaybackRates.Steps);
        Assert.Contains(PlaybackRates.Normal, PlaybackRates.Steps);
    }
}
