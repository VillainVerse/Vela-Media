using VelaMedia.Core.Playback;

namespace VelaMedia.Core.Tests;

public sealed class VideoModesTests
{
    [Fact]
    public void AspectRatios_StartWithAuto()
    {
        Assert.Null(VideoModes.AspectRatios[0]);
        Assert.Contains("16:9", VideoModes.AspectRatios);
        Assert.Contains("4:3", VideoModes.AspectRatios);
    }

    [Fact]
    public void ZoomSteps_StartWithFit()
    {
        Assert.Equal(0, VideoModes.ZoomSteps[0]);
        Assert.All(VideoModes.ZoomSteps.Skip(1), zoom => Assert.True(zoom > 1));
    }

    [Fact]
    public void RotationSteps_CoverEveryQuarterTurn()
    {
        Assert.Equal([0, 90, 180, 270], VideoModes.RotationSteps);
    }

    [Fact]
    public void DeinterlaceModes_DefaultToOffFirst()
    {
        Assert.Equal(VideoDeinterlace.Off, VideoModes.DeinterlaceModes[0]);
        Assert.Contains(VideoDeinterlace.Yadif, VideoModes.DeinterlaceModes);
    }

    [Fact]
    public void Labels_AreHumanReadable()
    {
        Assert.Equal("Auto", VideoModes.AspectLabel(null));
        Assert.Equal("16:9", VideoModes.AspectLabel("16:9"));
        Assert.Equal("Fit", VideoModes.ZoomLabel(0));
        Assert.Equal("150%", VideoModes.ZoomLabel(1.5));
        Assert.Equal("None", VideoModes.RotationLabel(0));
        Assert.Equal("90°", VideoModes.RotationLabel(90));
        Assert.Equal("Yadif", VideoModes.DeinterlaceLabel(VideoDeinterlace.Yadif));
    }
}
