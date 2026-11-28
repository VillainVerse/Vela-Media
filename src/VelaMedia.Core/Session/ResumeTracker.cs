namespace VelaMedia.Core.Session;

public sealed record ResumePoint(string Source, double Seconds);

/// <summary>Remembers where long media was left off, most recent first.</summary>
public sealed class ResumeTracker
{
    public const int Capacity = 200;
    public static readonly TimeSpan MinimumDuration = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan MinimumPosition = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan MinimumRemaining = TimeSpan.FromSeconds(15);
    private const double FinishedFraction = 0.95;

    private readonly List<ResumePoint> _points;

    public ResumeTracker(IEnumerable<ResumePoint>? points = null)
    {
        _points = (points ?? [])
            .Where(p => !string.IsNullOrEmpty(p.Source) && p.Seconds > 0)
            .DistinctBy(p => p.Source, StringComparer.OrdinalIgnoreCase)
            .Take(Capacity)
            .ToList();
    }

    public IReadOnlyList<ResumePoint> Points => _points;

    public TimeSpan? Get(string source) =>
        _points.Find(p => Matches(p, source)) is { } point ? TimeSpan.FromSeconds(point.Seconds) : null;

    public void Update(string source, TimeSpan position, TimeSpan duration)
    {
        Forget(source);
        if (!ShouldRemember(position, duration)) return;

        _points.Insert(0, new ResumePoint(source, Math.Round(position.TotalSeconds, 1)));
        if (_points.Count > Capacity) _points.RemoveRange(Capacity, _points.Count - Capacity);
    }

    public void Forget(string source) => _points.RemoveAll(p => Matches(p, source));

    /// <summary>Short clips and most songs start over; long media resumes unless it was barely started or essentially finished.</summary>
    public static bool ShouldRemember(TimeSpan position, TimeSpan duration) =>
        duration >= MinimumDuration
        && position >= MinimumPosition
        && position <= duration - MinimumRemaining
        && position.TotalSeconds <= duration.TotalSeconds * FinishedFraction;

    private static bool Matches(ResumePoint point, string source) =>
        string.Equals(point.Source, source, StringComparison.OrdinalIgnoreCase);
}
