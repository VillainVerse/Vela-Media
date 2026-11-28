using VelaMedia.Core.Session;

namespace VelaMedia.Core.Tests;

public class SessionTests
{
    private static readonly TimeSpan Movie = TimeSpan.FromMinutes(100);

    [Theory]
    [InlineData(3, 60, false)]      // short clip
    [InlineData(100, 5, false)]     // barely started
    [InlineData(100, 40 * 60, true)]
    [InlineData(100, 97 * 60, false)] // in the credits
    [InlineData(6, 5 * 60 + 50, false)] // last 15 seconds
    public void ShouldRemember_AppliesThresholds(int durationMinutes, int positionSeconds, bool expected) =>
        Assert.Equal(expected, ResumeTracker.ShouldRemember(TimeSpan.FromSeconds(positionSeconds), TimeSpan.FromMinutes(durationMinutes)));

    [Fact]
    public void Resume_UpdateThenGet_IsCaseInsensitive()
    {
        var tracker = new ResumeTracker();
        tracker.Update(@"C:\Movies\Film.mkv", TimeSpan.FromMinutes(42), Movie);

        Assert.Equal(TimeSpan.FromMinutes(42), tracker.Get(@"c:\movies\film.MKV"));
    }

    [Fact]
    public void Resume_FinishingRemovesPoint()
    {
        var tracker = new ResumeTracker([new ResumePoint(@"C:\a.mkv", 600)]);

        tracker.Update(@"C:\a.mkv", Movie, Movie);

        Assert.Null(tracker.Get(@"C:\a.mkv"));
    }

    [Fact]
    public void Resume_KeepsMostRecentFirstAndCapsSize()
    {
        var tracker = new ResumeTracker();
        for (var i = 0; i < ResumeTracker.Capacity + 5; i++)
            tracker.Update($@"C:\{i}.mkv", TimeSpan.FromMinutes(10), Movie);

        Assert.Equal(ResumeTracker.Capacity, tracker.Points.Count);
        Assert.Equal($@"C:\{ResumeTracker.Capacity + 4}.mkv", tracker.Points[0].Source);
        Assert.Null(tracker.Get(@"C:\0.mkv"));
    }

    [Fact]
    public void Resume_IgnoresInvalidStoredPoints()
    {
        var tracker = new ResumeTracker([new ResumePoint("", 30), new ResumePoint(@"C:\a.mkv", -1)]);

        Assert.Empty(tracker.Points);
    }

    [Fact]
    public void Recent_AddMovesExistingToFrontWithoutDuplicates()
    {
        var recent = new RecentFiles([@"C:\a.mp4", @"C:\b.mp4"]);

        recent.Add(@"C:\B.mp4");

        Assert.Equal([@"C:\B.mp4", @"C:\a.mp4"], recent.Items);
    }

    [Fact]
    public void Recent_CapsAtCapacity()
    {
        var recent = new RecentFiles();
        for (var i = 0; i < RecentFiles.Capacity + 3; i++) recent.Add($@"C:\{i}.mp4");

        Assert.Equal(RecentFiles.Capacity, recent.Items.Count);
        Assert.Equal($@"C:\{RecentFiles.Capacity + 2}.mp4", recent.Items[0]);
    }

    [Fact]
    public void Recent_RemoveAndClear()
    {
        var recent = new RecentFiles([@"C:\a.mp4", @"C:\b.mp4"]);

        recent.Remove(@"c:\A.MP4");
        Assert.Equal([@"C:\b.mp4"], recent.Items);

        recent.Clear();
        Assert.Empty(recent.Items);
    }
}
