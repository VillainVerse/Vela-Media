using VelaMedia.Core.Media;

namespace VelaMedia.Core.Tests;

public sealed class MediaSourcesTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "VelaMediaTests", Guid.NewGuid().ToString("N"));

    [Fact]
    public void NaturalOrder_SortsNumbersByValue()
    {
        string[] names = ["Episode 10.mkv", "episode 2.mkv", "Episode 1.mkv", "Episode 02b.mkv", "Bonus.mkv"];

        Assert.Equal(
            ["Bonus.mkv", "Episode 1.mkv", "episode 2.mkv", "Episode 02b.mkv", "Episode 10.mkv"],
            names.Order(NaturalStringComparer.Instance));
    }

    [Fact]
    public void Normalize_LeavesUrlsAndResolvesFileUris()
    {
        Assert.Equal("https://example.com/a.mp3", MediaSources.Normalize("https://example.com/a.mp3"));
        Assert.Equal(@"C:\Videos\a b.mp4", MediaSources.Normalize("file:///C:/Videos/a%20b.mp4"));
        Assert.Equal(Path.GetFullPath("clip.mp4"), MediaSources.Normalize("clip.mp4"));
    }

    [Fact]
    public void Expand_FolderYieldsSupportedFilesRecursivelyInNaturalOrder()
    {
        Touch("10.mp3", "2.mp3", "cover.jpg", Path.Combine("disc 2", "1.flac"));

        var result = MediaSources.Expand([_directory], supportedFilesOnly: true);

        Assert.Equal(["2.mp3", "10.mp3", Path.Combine("disc 2", "1.flac")], result.Select(p => Path.GetRelativePath(_directory, p)));
    }

    [Fact]
    public void Expand_FiltersTopLevelFilesOnlyWhenAsked()
    {
        Touch("notes.txt", "song.mp3");
        string[] input = [Path.Combine(_directory, "notes.txt"), Path.Combine(_directory, "song.mp3")];

        Assert.Single(MediaSources.Expand(input, supportedFilesOnly: true));
        Assert.Equal(2, MediaSources.Expand(input, supportedFilesOnly: false).Count);
    }

    [Fact]
    public async Task ExpandAsync_MatchesExpandAndKeepsOrder()
    {
        Touch("10.mp3", "2.mp3", "cover.jpg", Path.Combine("disc 2", "1.flac"));

        var result = await MediaSources.ExpandAsync([_directory], supportedFilesOnly: true);

        Assert.Equal(["2.mp3", "10.mp3", Path.Combine("disc 2", "1.flac")],
            result.Select(p => Path.GetRelativePath(_directory, p)));
    }

    [Fact]
    public async Task ExpandAsync_MissingFolder_ReturnsTopLevelFilesOnly()
    {
        Touch("song.mp3");
        string[] input = [Path.Combine(_directory, "does-not-exist"), Path.Combine(_directory, "song.mp3")];

        var result = await MediaSources.ExpandAsync(input, supportedFilesOnly: true);

        Assert.Equal([Path.Combine(_directory, "song.mp3")], result);
    }

    private void Touch(params string[] relativePaths)
    {
        foreach (var relative in relativePaths)
        {
            var path = Path.Combine(_directory, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, []);
        }
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
    }
}
