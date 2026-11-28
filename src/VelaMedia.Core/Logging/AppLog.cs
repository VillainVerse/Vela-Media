using System.Globalization;

namespace VelaMedia.Core.Logging;

public enum LogLevel
{
    Info,
    Warning,
    Error,
}

/// <summary>Append-only daily log file. Never throws: a failing log must not take the app down.</summary>
public sealed class AppLog
{
    public const int DefaultRetentionDays = 14;

    private readonly object _gate = new();
    private readonly int _retentionDays;
    private bool _cleanupDone;

    public AppLog(string folder, int retentionDays = DefaultRetentionDays)
    {
        Folder = folder;
        _retentionDays = Math.Max(1, retentionDays);
    }

    public static string DefaultDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData) is { Length: > 0 } appData
            ? appData
            : Path.GetTempPath(),
        "VELA-Media", "logs");

    public static AppLog Default { get; } = new(DefaultDirectory);

    public string Folder { get; }

    public string CurrentFile => FileFor(DateTime.Now);

    public void Info(string message) => Write(LogLevel.Info, message);

    public void Warning(string message) => Write(LogLevel.Warning, message);

    public void Error(string message, Exception? exception = null) => Write(LogLevel.Error, message, exception);

    public void Write(LogLevel level, string message, Exception? exception = null)
    {
        var now = DateTime.Now;
        var line = string.Create(CultureInfo.InvariantCulture,
            $"{now:yyyy-MM-dd HH:mm:ss.fff} [{level,-7}] {message}{Environment.NewLine}");

        if (exception is not null)
            line += exception + Environment.NewLine;

        try
        {
            lock (_gate)
            {
                Directory.CreateDirectory(Folder);
                File.AppendAllText(FileFor(now), line);
                if (!_cleanupDone)
                {
                    _cleanupDone = true;
                    RemoveOldFiles(now);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
        }
    }

    public string FileFor(DateTime date) => Path.Combine(Folder, $"vela-{date:yyyy-MM-dd}.log");

    private void RemoveOldFiles(DateTime now)
    {
        var cutoff = now.Date.AddDays(-_retentionDays);
        foreach (var file in Directory.EnumerateFiles(Folder, "vela-*.log"))
        {
            var name = Path.GetFileNameWithoutExtension(file);
            if (!DateTime.TryParseExact(name["vela-".Length..], "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var date))
            {
                continue;
            }

            if (date < cutoff)
            {
                try
                {
                    File.Delete(file);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                }
            }
        }
    }
}
