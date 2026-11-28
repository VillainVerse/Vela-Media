using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Threading;

namespace VelaMedia.App.Services;

public sealed class HudBridge : IDisposable
{
    public readonly record struct Snapshot(
        string Title, string Artist, string Album, string State, double Pos, double Dur,
        bool Shuffle, string Repeat, int QueueCount, bool Playlist);

    public readonly record struct Command(string Action, string Path);

    private readonly Func<Snapshot?> _read;
    private readonly Action<Command> _execute;
    private readonly DispatcherTimer _timer;
    private readonly DispatcherTimer _commandTimer;
    private readonly string _dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HackerHUD");
    private string _last = "";
    private long _lastCommand;
    private bool _disposed;

    public HudBridge(Dispatcher dispatcher, Func<Snapshot?> read, Action<Command> execute)
    {
        _read = read;
        _execute = execute;
        _timer = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Publish();
        _commandTimer = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = TimeSpan.FromMilliseconds(200) };
        _commandTimer.Tick += (_, _) => PollCommand();
        _timer.Start();
        _commandTimer.Start();
    }

    public void Publish()
    {
        try
        {
            Snapshot? snap = _read();
            string text = snap is { } s
                ? "[VELA]\r\n"
                  + "Title=" + Clean(s.Title) + "\r\n"
                  + "Artist=" + Clean(s.Artist) + "\r\n"
                  + "Album=" + Clean(s.Album) + "\r\n"
                  + "State=" + s.State + "\r\n"
                  + "Pos=" + Number(s.Pos) + "\r\n"
                  + "Dur=" + Number(s.Dur) + "\r\n"
                  + "Shuffle=" + (s.Shuffle ? "1" : "0") + "\r\n"
                  + "Repeat=" + Clean(s.Repeat) + "\r\n"
                  + "Queue=" + s.QueueCount.ToString(CultureInfo.InvariantCulture) + "\r\n"
                  + "Playlist=" + (s.Playlist ? "1" : "0") + "\r\n"
                  + "Cmd=" + _lastCommand.ToString(CultureInfo.InvariantCulture) + "\r\n"
                  + "T=" + DateTimeOffset.UtcNow.ToUnixTimeSeconds() + "\r\n"
                : "[VELA]\r\nState=none\r\nPlaylist=0\r\nCmd="
                  + _lastCommand.ToString(CultureInfo.InvariantCulture)
                  + "\r\nT=" + DateTimeOffset.UtcNow.ToUnixTimeSeconds() + "\r\n";
            if (text == _last) return;
            Write(text);
            _last = text;
        }
        catch
        {
            // The bridge must never disturb playback.
        }
    }

    private void PollCommand()
    {
        if (_disposed) return;
        try
        {
            string path = Path.Combine(_dir, "vela-cmd.txt");
            if (!File.Exists(path)) return;
            Dictionary<string, string> data = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in File.ReadAllLines(path))
            {
                int eq = line.IndexOf('=');
                if (eq > 0) data[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }
            if (!data.TryGetValue("Id", out string? rawId) ||
                !long.TryParse(rawId, NumberStyles.Integer, CultureInfo.InvariantCulture, out long id) ||
                id <= _lastCommand) return;
            string action = data.TryGetValue("Action", out string? a) ? a.ToLowerInvariant() : "";
            string value = data.TryGetValue("Path", out string? p) ? p : "";
            if (action.Length == 0) return;
            _execute(new Command(action, value));
            _lastCommand = id;
            Publish();
        }
        catch { }
    }

    public void PublishIdle()
    {
        try
        {
            Write("[VELA]\r\nState=none\r\nPlaylist=0\r\nCmd="
                + _lastCommand.ToString(CultureInfo.InvariantCulture)
                + "\r\nT=" + DateTimeOffset.UtcNow.ToUnixTimeSeconds() + "\r\n");
        }
        catch { }
    }

    private void Write(string text)
    {
        Directory.CreateDirectory(_dir);
        string path = Path.Combine(_dir, "vela.ini");
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, text, new UTF8Encoding(false));
        File.Move(tmp, path, true);
    }

    private static string Number(double value) => value > 0
        ? value.ToString("F1", CultureInfo.InvariantCulture)
        : "0";

    private static string Clean(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        return value.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ').Trim();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
        _commandTimer.Stop();
        PublishIdle();
    }
}
