using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace VelaMedia.App.Services;

/// <summary>
/// Keeps one window per user session. Later launches hand their arguments to the first instance over a named pipe
/// that only the same user can connect to.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private const int AllowAnyProcess = -1;
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(5);

    private readonly string _pipeName;
    private readonly Mutex _mutex;
    private readonly CancellationTokenSource _cts = new();

    public SingleInstance()
    {
        var id = $"VELA-Media.{Environment.UserName}.{Process.GetCurrentProcess().SessionId}";
        // Lets a dev build run side by side with an installed copy (used by the UI test scripts).
        if (Environment.GetEnvironmentVariable("VELA_MEDIA_TEST_INSTANCE") is { Length: > 0 } testId) id += "." + testId;
        _pipeName = id + ".open";
        _mutex = new Mutex(initiallyOwned: false, $@"Local\{id}", out var createdNew);
        IsPrimary = createdNew;
    }

    public bool IsPrimary { get; }

    /// <summary>Sends <paramref name="args"/> to the primary instance. Returns false if it couldn't be reached.</summary>
    public bool TryForward(IReadOnlyList<string> args)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", _pipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            client.Connect(ConnectTimeout);
            // This process was just launched by the user, so it may pass foreground rights to the running window.
            AllowSetForegroundWindow(AllowAnyProcess);
            JsonSerializer.Serialize(client, args);
            return true;
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Raises <paramref name="onArgs"/> on a background thread for every forwarded launch.</summary>
    public void Listen(Action<string[]> onArgs)
    {
        _ = Task.Run(async () =>
        {
            while (!_cts.IsCancellationRequested)
            {
                try
                {
                    await using var server = new NamedPipeServerStream(
                        _pipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                    await server.WaitForConnectionAsync(_cts.Token);
                    var args = await JsonSerializer.DeserializeAsync<string[]>(server, cancellationToken: _cts.Token);
                    onArgs(args ?? []);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex) when (ex is IOException or JsonException)
                {
                    // A client that disconnects early or sends garbage shouldn't stop the listener.
                }
            }
        });
    }

    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
        _mutex.Dispose();
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(int processId);
}
