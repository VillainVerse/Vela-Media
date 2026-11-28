using VelaMedia.Core.Media;

namespace VelaMedia.Core.Tests;

public class MediaTests
{
    [Theory]
    [InlineData(@"C:\Videos\movie.MKV", MediaKind.Video)]
    [InlineData(@"D:\Music\song.flac", MediaKind.Audio)]
    [InlineData(@"C:\docs\notes.txt", MediaKind.Unknown)]
    [InlineData("https://example.com/stream/track.mp3?token=abc", MediaKind.Audio)]
    [InlineData(@"C:\odd#name.mp4", MediaKind.Video)]
    public void GetKind_ClassifiesByExtension(string source, MediaKind expected) =>
        Assert.Equal(expected, MediaFileTypes.GetKind(source));

    [Fact]
    public void DialogFilter_HasPairedSegments()
    {
        var segments = MediaFileTypes.BuildDialogFilter().Split('|');

        Assert.Equal(8, segments.Length);
        Assert.Contains("*.mp4", segments[1]);
        Assert.Contains("*.mp3", segments[1]);
    }

    [Theory]
    [InlineData(@"C:\Videos\movie.en.SRT", true)]
    [InlineData(@"C:\Videos\movie.ass", true)]
    [InlineData(@"C:\Videos\movie.mkv", false)]
    [InlineData(@"C:\Videos\notes.txt", false)]
    public void IsSubtitle_ClassifiesByExtension(string path, bool expected) =>
        Assert.Equal(expected, MediaFileTypes.IsSubtitle(path));

    [Fact]
    public void Subtitles_AreNotPlayableMedia()
    {
        Assert.All(MediaFileTypes.SubtitleExtensions, e => Assert.False(MediaFileTypes.IsSupported("x" + e)));
    }

    [Fact]
    public void SubtitleDialogFilter_HasPairedSegments()
    {
        var segments = MediaFileTypes.BuildSubtitleDialogFilter().Split('|');

        Assert.Equal(4, segments.Length);
        Assert.Contains("*.srt", segments[1]);
    }

    [Fact]
    public void LocalFile_IsNotStream_AndUsesFileNameAsTitle()
    {
        var item = new MediaItem(@"C:\Videos\My Holiday.mp4");

        Assert.False(item.IsStream);
        Assert.Equal("My Holiday", item.Title);
        Assert.Equal(MediaKind.Video, item.Kind);
    }

    [Fact]
    public void Url_IsStream_AndUsesDecodedLastSegmentAsTitle()
    {
        var item = new MediaItem("https://example.com/media/My%20Song.mp3");

        Assert.True(item.IsStream);
        Assert.Equal("My Song", item.Title);
    }

    [Fact]
    public void UrlWithoutPath_FallsBackToHost()
    {
        Assert.Equal("radio.example.com", new MediaItem("http://radio.example.com/").Title);
    }
}
