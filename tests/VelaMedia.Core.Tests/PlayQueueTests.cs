using VelaMedia.Core.Media;
using VelaMedia.Core.Playlist;

namespace VelaMedia.Core.Tests;

public class PlayQueueTests
{
    private static MediaItem[] Items(params string[] names) => names.Select(n => new MediaItem($@"C:\m\{n}.mp3")).ToArray();

    private static string? Title(MediaItem? item) => item?.Title;

    [Fact]
    public void Empty_HasNoCurrentAndNoNext()
    {
        var queue = new PlayQueue();

        Assert.Null(queue.Current);
        Assert.Equal(-1, queue.CurrentIndex);
        Assert.False(queue.HasNext);
        Assert.Null(queue.MoveNext());
        Assert.Null(queue.MovePrevious());
    }

    [Fact]
    public void Replace_StartsAtRequestedIndex()
    {
        var queue = new PlayQueue();
        queue.Replace(Items("a", "b", "c"), startIndex: 1);

        Assert.Equal("b", Title(queue.Current));
    }

    [Fact]
    public void MoveNext_StopsAtEndWhenRepeatOff()
    {
        var queue = new PlayQueue();
        queue.Replace(Items("a", "b"));

        Assert.Equal("b", Title(queue.MoveNext()));
        Assert.False(queue.HasNext);
        Assert.Null(queue.MoveNext());
        Assert.Equal("b", Title(queue.Current));
    }

    [Fact]
    public void RepeatAll_WrapsBothDirections()
    {
        var queue = new PlayQueue { Repeat = RepeatMode.All };
        queue.Replace(Items("a", "b"));

        Assert.Equal("b", Title(queue.MovePrevious()));
        Assert.Equal("a", Title(queue.MoveNext()));
    }

    [Fact]
    public void RepeatOne_AdvanceReplaysButMoveNextMovesOn()
    {
        var queue = new PlayQueue { Repeat = RepeatMode.One };
        queue.Replace(Items("a", "b"));

        Assert.Equal("a", Title(queue.Advance()));
        Assert.Equal("b", Title(queue.MoveNext()));
    }

    [Fact]
    public void Shuffle_KeepsCurrentFirstAndVisitsEveryItemOnce()
    {
        var queue = new PlayQueue(new Random(1234));
        queue.Replace(Items("a", "b", "c", "d", "e"), startIndex: 2);

        queue.SetShuffle(true);

        var visited = new List<string?> { Title(queue.Current) };
        while (queue.MoveNext() is { } next) visited.Add(next.Title);

        Assert.Equal("c", visited[0]);
        Assert.Equal(["a", "b", "c", "d", "e"], visited.Order());
        Assert.Equal(["a", "b", "c", "d", "e"], queue.Items.Select(i => i.Title));
    }

    [Fact]
    public void Unshuffle_ContinuesFromCurrentItemInListOrder()
    {
        var queue = new PlayQueue(new Random(1));
        queue.Replace(Items("a", "b", "c", "d"));
        queue.SetShuffle(true);
        queue.MoveNext();
        var current = queue.CurrentIndex;

        queue.SetShuffle(false);

        Assert.Equal(current, queue.CurrentIndex);
        if (current < 3) Assert.Equal(queue.Items[current + 1], queue.MoveNext());
    }

    [Fact]
    public void Append_ToEmptyQueue_MakesFirstItemCurrent()
    {
        var queue = new PlayQueue();
        queue.Append(Items("a", "b"));

        Assert.Equal("a", Title(queue.Current));
        Assert.True(queue.HasNext);
    }

    [Fact]
    public void Append_KeepsCurrentAndQueuesAfterIt()
    {
        var queue = new PlayQueue();
        queue.Replace(Items("a"));
        queue.Append(Items("b"));

        Assert.Equal("a", Title(queue.Current));
        Assert.Equal("b", Title(queue.MoveNext()));
    }

    [Fact]
    public void RemoveAt_BeforeCurrent_KeepsCurrentItem()
    {
        var queue = new PlayQueue();
        queue.Replace(Items("a", "b", "c"), startIndex: 2);

        Assert.False(queue.RemoveAt(0));
        Assert.Equal("c", Title(queue.Current));
        Assert.Equal(1, queue.CurrentIndex);
    }

    [Fact]
    public void RemoveAt_Current_MovesToFollowingItem()
    {
        var queue = new PlayQueue();
        queue.Replace(Items("a", "b", "c"), startIndex: 1);

        Assert.True(queue.RemoveAt(1));
        Assert.Equal("c", Title(queue.Current));
    }

    [Fact]
    public void RemoveAt_LastRemaining_EmptiesQueue()
    {
        var queue = new PlayQueue();
        queue.Replace(Items("a"));

        Assert.True(queue.RemoveAt(0));
        Assert.Null(queue.Current);
        Assert.Empty(queue.Items);
    }

    [Fact]
    public void RemoveAllExceptCurrent_LeavesOnlyCurrent()
    {
        var queue = new PlayQueue();
        queue.Replace(Items("a", "b", "c"), startIndex: 1);

        queue.RemoveAllExceptCurrent();

        Assert.Equal(["b"], queue.Items.Select(i => i.Title));
        Assert.Equal(0, queue.CurrentIndex);
    }

    [Fact]
    public void MoveTo_SelectsItemByListIndex()
    {
        var queue = new PlayQueue(new Random(7));
        queue.Replace(Items("a", "b", "c"));
        queue.SetShuffle(true);

        Assert.Equal("c", Title(queue.MoveTo(2)));
        Assert.Equal(2, queue.CurrentIndex);
    }

    [Fact]
    public void Move_Down_ReordersListAndKeepsCurrent()
    {
        var queue = new PlayQueue();
        queue.Replace(Items("a", "b", "c", "d"), startIndex: 2);

        queue.Move(0, 2);

        Assert.Equal(["b", "c", "a", "d"], queue.Items.Select(i => i.Title));
        Assert.Equal("c", Title(queue.Current));
        Assert.Equal(1, queue.CurrentIndex);
        Assert.Equal("a", Title(queue.MoveNext()));
    }

    [Fact]
    public void Move_Up_ReordersListAndKeepsCurrent()
    {
        var queue = new PlayQueue();
        queue.Replace(Items("a", "b", "c"), startIndex: 0);

        queue.Move(2, 0);

        Assert.Equal(["c", "a", "b"], queue.Items.Select(i => i.Title));
        Assert.Equal("a", Title(queue.Current));
        Assert.Equal(1, queue.CurrentIndex);
        Assert.Equal("b", Title(queue.MoveNext()));
    }

    [Fact]
    public void Move_WhileShuffled_KeepsCurrentAndPlayOrder()
    {
        var queue = new PlayQueue(new Random(1234));
        queue.Replace(Items("a", "b", "c", "d", "e"), startIndex: 1);
        queue.SetShuffle(true);
        var current = queue.Current;

        queue.Move(4, 0);

        Assert.Same(current, queue.Current);
        Assert.Equal(["e", "a", "b", "c", "d"], queue.Items.Select(i => i.Title));

        var visited = new List<string?> { Title(queue.Current) };
        while (queue.MoveNext() is { } next) visited.Add(next.Title);
        Assert.Equal(5, visited.Distinct().Count());
    }

    [Fact]
    public void Move_WithInvalidIndices_DoesNothing()
    {
        var queue = new PlayQueue();
        queue.Replace(Items("a", "b"));

        queue.Move(-1, 1);
        queue.Move(5, 0);

        Assert.Equal(["a", "b"], queue.Items.Select(i => i.Title));
        Assert.Equal("a", Title(queue.Current));
    }
}
