using VelaMedia.Core.Media;

namespace VelaMedia.Core.Playlist;

/// <summary>
/// Ordered list of items plus a play order. <see cref="Items"/> keeps the order the user added them;
/// shuffle only changes which item <see cref="MoveNext"/> picks.
/// </summary>
public sealed class PlayQueue(Random? random = null)
{
    private readonly Random _random = random ?? Random.Shared;
    private readonly List<MediaItem> _items = [];
    private readonly List<int> _order = [];
    private int _position = -1;

    public IReadOnlyList<MediaItem> Items => _items;
    public int CurrentIndex => _position < 0 ? -1 : _order[_position];
    public MediaItem? Current => _position < 0 ? null : _items[_order[_position]];
    public bool IsShuffled { get; private set; }
    public RepeatMode Repeat { get; set; }

    public bool HasNext => _position >= 0 && (_position + 1 < _order.Count || Repeat != RepeatMode.Off);

    public void Replace(IEnumerable<MediaItem> items, int startIndex = 0)
    {
        _items.Clear();
        _items.AddRange(items);
        _order.Clear();
        _position = -1;
        if (_items.Count > 0) RebuildOrder(Math.Clamp(startIndex, 0, _items.Count - 1));
    }

    public void Append(IEnumerable<MediaItem> items)
    {
        var firstNew = _items.Count;
        _items.AddRange(items);

        var added = Enumerable.Range(firstNew, _items.Count - firstNew).ToList();
        if (IsShuffled) Shuffle(added);
        _order.AddRange(added);

        if (_position < 0 && _order.Count > 0) _position = 0;
    }

    /// <summary>Removes the item at <paramref name="index"/> in <see cref="Items"/>. Returns true if it was the current item.</summary>
    public bool RemoveAt(int index)
    {
        var wasCurrent = index == CurrentIndex;
        var orderPosition = _order.IndexOf(index);

        _items.RemoveAt(index);
        _order.RemoveAt(orderPosition);
        for (var i = 0; i < _order.Count; i++)
        {
            if (_order[i] > index) _order[i]--;
        }

        if (_order.Count == 0) _position = -1;
        else if (orderPosition < _position) _position--;
        else if (orderPosition == _position) _position = Math.Min(_position, _order.Count - 1);

        return wasCurrent;
    }

    public void RemoveAllExceptCurrent()
    {
        if (Current is not { } current)
        {
            Replace([]);
            return;
        }
        _items.Clear();
        _items.Add(current);
        _order.Clear();
        _order.Add(0);
        _position = 0;
    }

    public MediaItem? MoveTo(int index)
    {
        if (index < 0 || index >= _items.Count) return null;
        _position = _order.IndexOf(index);
        return Current;
    }

    /// <summary>Reorders the queue by moving the item at <paramref name="from"/> to list position <paramref name="to"/>. The current item keeps playing.</summary>
    public void Move(int from, int to)
    {
        if (from < 0 || from >= _items.Count) return;
        to = Math.Clamp(to, 0, _items.Count - 1);
        if (from == to) return;

        var current = Current;
        var item = _items[from];
        _items.RemoveAt(from);
        _items.Insert(to, item);

        if (!IsShuffled)
        {
            _order.Clear();
            _order.AddRange(Enumerable.Range(0, _items.Count));
            _position = current is null ? -1 : _items.IndexOf(current);
            return;
        }

        // Remap the play order; the current slot, and therefore the playing item, stays put.
        for (var i = 0; i < _order.Count; i++)
        {
            var index = _order[i];
            if (index == from) _order[i] = to;
            else if (from < to && index > from && index <= to) _order[i] = index - 1;
            else if (to < from && index >= to && index < from) _order[i] = index + 1;
        }
    }

    /// <summary>Picks the item to play after the current one finishes on its own.</summary>
    public MediaItem? Advance() => Repeat == RepeatMode.One ? Current : MoveNext();

    public MediaItem? MoveNext()
    {
        if (_position < 0) return null;

        if (_position + 1 < _order.Count) _position++;
        else if (Repeat != RepeatMode.Off) _position = 0;
        else return null;

        return Current;
    }

    public MediaItem? MovePrevious()
    {
        if (_position < 0) return null;

        if (_position > 0) _position--;
        else if (Repeat != RepeatMode.Off) _position = _order.Count - 1;
        else return null;

        return Current;
    }

    public void SetShuffle(bool shuffled)
    {
        IsShuffled = shuffled;
        if (_items.Count > 0) RebuildOrder(Math.Max(CurrentIndex, 0));
    }

    private void RebuildOrder(int currentIndex)
    {
        _order.Clear();
        _order.AddRange(Enumerable.Range(0, _items.Count));

        if (!IsShuffled)
        {
            _position = currentIndex;
            return;
        }

        // The current item stays first so shuffling never interrupts what's playing.
        _order.RemoveAt(currentIndex);
        Shuffle(_order);
        _order.Insert(0, currentIndex);
        _position = 0;
    }

    private void Shuffle(List<int> list)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = _random.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}
