using System.Windows;
using System.Windows.Threading;
using VelaMedia.App.Metadata;
using VelaMedia.App.Services;
using VelaMedia.App.ViewModels;
using VelaMedia.Core.Library;
using VelaMedia.Core.Logging;
using VelaMedia.Core.Media;
using VelaMedia.Core.Playback;
using VelaMedia.Core.Settings;
using VelaMedia.Engine.Vlc;
using Microsoft.Extensions.DependencyInjection;

namespace VelaMedia.App;

public partial class App : Application
{
    private ServiceProvider? _services;
    private SingleInstance? _singleInstance;
    private MainViewModel? _viewModel;
    private bool _fatalDialogShown;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnAppDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        var version = typeof(App).Assembly.GetName().Version?.ToString(3) ?? "unknown";
        AppLog.Default.Info($"VELA-Media {version} starting ({e.Args.Length} argument(s))");

        // Resolve relative paths here, since the running instance has a different working directory.
        var args = e.Args.Select(MediaSources.Normalize).ToArray();

        _singleInstance = new SingleInstance();
        if (!_singleInstance.IsPrimary && _singleInstance.TryForward(args))
        {
            AppLog.Default.Info("Forwarded to the running instance");
            Shutdown();
            return;
        }

        _services = ConfigureServices();

        // Before the window is parsed, so its DynamicResource brushes resolve against the saved appearance.
        var settings = _services.GetRequiredService<ISettingsStore>().Load();
        _services.GetRequiredService<ThemeManager>().Apply(settings.Theme, settings.Accent, settings.Style, settings.CustomAccent);

        _viewModel = _services.GetRequiredService<MainViewModel>();
        var window = _services.GetRequiredService<MainWindow>();
        MainWindow = window;
        window.Show();
        AppLog.Default.Info("Main window shown");

        if (args.Length > 0) window.OpenWhenReady(args);

        if (_singleInstance.IsPrimary)
        {
            _singleInstance.Listen(forwarded => Dispatcher.InvokeAsync(() =>
            {
                window.BringToFront();
                if (forwarded.Length > 0) window.OpenWhenReady(forwarded);
            }));
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        AppLog.Default.Info($"Exiting with code {e.ApplicationExitCode}");
        try
        {
            // Closing the window already saves; this covers shutdown paths that skip Closing (fatal-error exit).
            _viewModel?.SaveSettings();
        }
        catch (Exception ex)
        {
            AppLog.Default.Error("Saving settings on exit failed", ex);
        }

        _viewModel?.StopHudBridge();

        _services?.Dispose();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        AppLog.Default.Error("Unhandled UI exception", e.Exception);

        // A second failure while recovering is not safe to contain; let the process end.
        if (_fatalDialogShown) return;

        _fatalDialogShown = true;
        e.Handled = true;
        ShowFatalError(e.Exception, exitAfter: MainWindow is null);
    }

    private void OnAppDomainUnhandledException(object sender, UnhandledExceptionEventArgs e) =>
        AppLog.Default.Error("Unhandled background exception", e.ExceptionObject as Exception);

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        AppLog.Default.Error("Unobserved task exception", e.Exception);
        e.SetObserved();
    }

    private void ShowFatalError(Exception exception, bool exitAfter)
    {
        try
        {
            var dialog = new FatalErrorWindow(AppLog.Default.CurrentFile, AppLog.Default.Folder, exception.Message);
            if (MainWindow is { IsVisible: true } owner) dialog.Owner = owner;
            dialog.ShowDialog();
        }
        catch (Exception dialogFailure)
        {
            AppLog.Default.Error("Showing the error dialog failed", dialogFailure);
            MessageBox.Show(
                $"VELA-Media ran into a problem.\n\n{exception.Message}\n\nDetails: {AppLog.Default.CurrentFile}",
                "VELA-Media", MessageBoxButton.OK, MessageBoxImage.Error);
        }

        if (exitAfter) Shutdown(1);
    }

    private static ServiceProvider ConfigureServices()
    {
        var services = new ServiceCollection();

        services.AddSingleton<ISettingsStore>(_ => new JsonSettingsStore(JsonSettingsStore.DefaultPath));
        services.AddSingleton<VlcPlaybackEngine>();
        services.AddSingleton<IPlaybackEngine>(sp => sp.GetRequiredService<VlcPlaybackEngine>());
        services.AddSingleton<IFileDialogService, FileDialogService>();
        services.AddSingleton(_ => new ThemeManager(Current));
        services.AddSingleton<MediaMetadataReader>();
        services.AddSingleton(_ => new LibraryStore(LibraryStore.DefaultPath));
        services.AddSingleton<LibraryService>();
        services.AddSingleton<SpectrumSource>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();

        return services.BuildServiceProvider();
    }
}
