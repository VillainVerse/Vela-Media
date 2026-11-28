namespace VelaMedia.Core.Session;

/// <summary>Most recently opened sources first, without duplicates.</summary>
public sealed class RecentFiles
{
    public const int Capacity = 10;

    private readonly List<string> _items;

    public RecentFiles(IEnumerable<string>? items = null)
    {
        _items = (items ?? [])
            .Where(s => !string.IsNullOrEmpty(s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(Capacity)
            .ToList();
    }

    public IReadOnlyList<string> Items => _items;

    public void Add(string source)
    {
        Remove(source);
        _items.Insert(0, source);
        if (_items.Count > Capacity) _items.RemoveRange(Capacity, _items.Count - Capacity);
    }

    public void Remove(string source) =>
        _items.RemoveAll(s => string.Equals(s, source, StringComparison.OrdinalIgnoreCase));

    public void Clear() => _items.Clear();
}
