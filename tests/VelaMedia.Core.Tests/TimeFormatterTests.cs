using VelaMedia.Core.Formatting;

namespace VelaMedia.Core.Tests;

public class TimeFormatterTests
{
    [Theory]
    [InlineData(0, "0:00")]
    [InlineData(5.9, "0:05")]
    [InlineData(65, "1:05")]
    [InlineData(599, "9:59")]
    [InlineData(3600, "1:00:00")]
    [InlineData(3725, "1:02:05")]
    [InlineData(-10, "0:00")]
    public void Format_ProducesPlayerStyleTimestamps(double seconds, string expected) =>
        Assert.Equal(expected, TimeFormatter.Format(TimeSpan.FromSeconds(seconds)));

    [Theory]
    [InlineData(0, "0 ms")]
    [InlineData(150, "+150 ms")]
    [InlineData(-50, "-50 ms")]
    [InlineData(-1200, "-1200 ms")]
    [InlineData(0.4, "0 ms")]
    public void FormatDelay_ShowsSignedMilliseconds(double ms, string expected) =>
        Assert.Equal(expected, TimeFormatter.FormatDelay(TimeSpan.FromMilliseconds(ms)));
}
