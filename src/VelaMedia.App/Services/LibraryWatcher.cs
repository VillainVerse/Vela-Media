using System.IO;
using VelaMedia.Core.Logging;

namespace VelaMedia.App.Services;

/// <summary>
/// Watches library folders with <see cref="FileSystemWatcher"/> and raises <see cref="Changed"/> once a burst of
/// events settles. The handler runs a normal incremental scan, so renames and buffer overflows are covered too.
/// </summary>
public sealed class LibraryWatcher : IDisposable
{
    private static readonly TimeSpan DebounceDelay = TimeSpan.FromMilliseconds(800);

    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly Timer _debounce;
    private bool _disposed;

    public LibraryWatcher() => _debounce = new Timer(_ => Changed?.Invoke(), null, Timeout.Infinite, Timeout.Infinite);

    /// <summary>Raised on a worker thread after a quiet period following a filesystem change.</summary>
    public event Action? Changed;

    /// <summary>Replaces the watched set. Folders that are missing or refused are skipped.</summary>
    public void Watch(IReadOnlyList<string> folders)
    {
        StopWatching();
        if (_disposed) return;

        foreach (var folder in folders.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(folder)) continue;
            try
            {
                var watcher = new FileSystemWatcher(folder)
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName
                        | NotifyFilters.LastWrite | NotifyFilters.Size,
                    InternalBufferSize = 32 * 1024,
                };
                watcher.Created += ScheduleScan;
                watcher.Changed += ScheduleScan;
                watcher.Deleted += ScheduleScan;
                watcher.Renamed += ScheduleScan;
                // A renamed or removed root can raise Error; the scan it triggers resyncs whatever is reachable.
                watcher.Error += ScheduleScan;
                watcher.EnableRaisingEvents = true;
                _watchers.Add(watcher);
            }
            catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or PlatformNotSupportedException)
            {
                AppLog.Default.Warning($"Watching {folder} failed: {ex.Message}");
            }
        }
    }

    private void ScheduleScan(object sender, EventArgs e)
    {
        if (_disposed) return;
        try
        {
            _debounce.Change(DebounceDelay, Timeout.InfiniteTimeSpan);
        }
        catch (ObjectDisposedException)
        {
            // Shutdown raced the last filesystem event.
        }
    }

    private void StopWatching()
    {
        _debounce.Change(Timeout.Infinite, Timeout.Infinite);
        foreach (var watcher in _watchers)
        {
            watcher.EnableRaisingEvents = false;
            watcher.Dispose();
        }
        _watchers.Clear();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        StopWatching();
        _debounce.Dispose();
    }
}
