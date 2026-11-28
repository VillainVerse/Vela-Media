using VelaMedia.Core.Playback;
using VelaMedia.Core.Settings;

namespace VelaMedia.Core.Tests;

public sealed class TrackLabelsTests
{
    [Fact]
    public void Build_KeepsMeaningfulLibVlcName()
    {
        Assert.Equal("Director commentary", TrackLabels.Build("Director commentary", "eng", "a52", 2));
    }

    [Theory]
    [InlineData("Track 1")]
    [InlineData("Stream 2")]
    [InlineData("Piste 3")]
    [InlineData("Sous-titre 1")]
    public void Build_ReplacesGenericNamesWithLanguageAndCodec(string generic)
    {
        Assert.Equal("English · AAC", TrackLabels.Build(generic, "eng", "AAC", 2));
    }

    [Fact]
    public void Build_UsesLanguageAloneWhenCodecIsMissing()
    {
        Assert.Equal("French", TrackLabels.Build(null, "fra", null, 3));
    }

    [Fact]
    public void Build_FallsBackToTrackAndCodec()
    {
        Assert.Equal("Track 5 · AC3", TrackLabels.Build("Track 5", null, "ac3", 5));
    }

    [Fact]
    public void Build_FallsBackToTrackIdWhenNothingIsKnown()
    {
        Assert.Equal("Track 7", TrackLabels.Build("", null, "  ", 7));
    }

    [Fact]
    public void LanguageName_ResolvesTwoAndThreeLetterCodes()
    {
        Assert.Equal("English", TrackLabels.LanguageName("en"));
        Assert.Equal("English", TrackLabels.LanguageName("ENG"));
        Assert.Equal("French", TrackLabels.LanguageName("fre"));
        Assert.Null(TrackLabels.LanguageName(" "));
    }
}

public sealed class AccentColorMathTests
{
    [Theory]
    [InlineData("#4f9d6b", "#4F9D6B")]
    [InlineData("4F9D6B", "#4F9D6B")]
    [InlineData("#abc", "#AABBCC")]
    public void NormalizeHex_AcceptsShortAndLongForms(string input, string expected)
    {
        Assert.Equal(expected, AccentColorMath.NormalizeHex(input));
    }

    [Theory]
    [InlineData("")]
    [InlineData("#12345")]
    [InlineData("#GGGGGG")]
    [InlineData("rgb(1,2,3)")]
    public void NormalizeHex_RejectsInvalidValues(string input)
    {
        Assert.Null(AccentColorMath.NormalizeHex(input));
    }

    [Fact]
    public void OnAccent_ChoosesDarkTextForBrightColors()
    {
        Assert.Equal(new Rgb(0x14, 0x14, 0x16), AccentColorMath.OnAccent(AccentColorMath.Parse("#FFD23F")));
        Assert.Equal(new Rgb(255, 255, 255), AccentColorMath.OnAccent(AccentColorMath.Parse("#1C4E80")));
    }

    [Fact]
    public void LightenAndDarken_MoveTowardWhiteAndBlack()
    {
        var color = AccentColorMath.Parse("#806040");
        Assert.Equal(new Rgb(0xC0, 0xB0, 0xA0), AccentColorMath.Lighten(color, 0.5));
        Assert.Equal(new Rgb(0x40, 0x30, 0x20), AccentColorMath.Darken(color, 0.5));
    }
}
