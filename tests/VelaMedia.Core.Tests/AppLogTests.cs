using VelaMedia.Core.Logging;

namespace VelaMedia.Core.Tests;

public sealed class AppLogTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "VelaMediaTests", Guid.NewGuid().ToString("N"));

    [Fact]
    public void Write_AppendsLevelMessageAndException()
    {
        var log = new AppLog(_folder);

        log.Info("hello");
        log.Warning("careful");
        log.Error("boom", new InvalidOperationException("bad"));

        var text = File.ReadAllText(log.CurrentFile);
        Assert.Contains("[Info   ] hello", text);
        Assert.Contains("[Warning] careful", text);
        Assert.Contains("[Error  ] boom", text);
        Assert.Contains("InvalidOperationException: bad", text);
    }

    [Fact]
    public void Write_CreatesFolderOnFirstWrite()
    {
        var log = new AppLog(Path.Combine(_folder, "nested", "logs"));

        log.Info("x");

        Assert.True(File.Exists(log.CurrentFile));
    }

    [Fact]
    public void Write_WhenFolderIsAFile_DoesNotThrow()
    {
        Directory.CreateDirectory(_folder);
        var blocked = Path.Combine(_folder, "blocked");
        File.WriteAllText(blocked, "x");

        var exception = Record.Exception(() => new AppLog(blocked).Info("x"));

        Assert.Null(exception);
    }

    [Fact]
    public void Write_RemovesLogsOlderThanRetention()
    {
        Directory.CreateDirectory(_folder);
        var stale = Path.Combine(_folder, "vela-2001-01-01.log");
        var recent = Path.Combine(_folder, $"vela-{DateTime.Now.AddDays(-3):yyyy-MM-dd}.log");
        var foreign = Path.Combine(_folder, "notes.txt");
        File.WriteAllText(stale, "old");
        File.WriteAllText(recent, "recent");
        File.WriteAllText(foreign, "keep");

        new AppLog(_folder, retentionDays: 14).Info("x");

        Assert.False(File.Exists(stale));
        Assert.True(File.Exists(recent));
        Assert.True(File.Exists(foreign));
    }

    [Fact]
    public void Write_FromManyThreads_KeepsEveryLine()
    {
        var log = new AppLog(_folder);

        Parallel.For(0, 200, i => log.Info($"line {i}"));

        var lines = File.ReadAllLines(log.CurrentFile).Where(line => line.Contains("line ")).ToList();
        Assert.Equal(200, lines.Distinct().Count());
    }

    [Fact]
    public void Default_UsesApplicationDataFolder()
    {
        Assert.Equal(AppLog.DefaultDirectory, AppLog.Default.Folder);
        Assert.EndsWith(Path.Combine("VELA-Media", "logs"), AppLog.DefaultDirectory);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }
}
