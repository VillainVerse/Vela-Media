using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using VelaMedia.App.Input;
using VelaMedia.App.Interop;
using VelaMedia.App.Services;
using VelaMedia.App.Themes;
using VelaMedia.App.ViewModels;
using VelaMedia.Core.Formatting;
using VelaMedia.Core.Input;
using VelaMedia.Core.Media;
using VelaMedia.Core.Playback;
using VelaMedia.Core.Settings;
using VelaMedia.Engine.Vlc;

namespace VelaMedia.App;

public partial class MainWindow : Window
{
    private static readonly TimeSpan ControlsHideDelay = TimeSpan.FromSeconds(2.5);
    private const string QueueDragFormat = "VelaMedia.QueueItem";
    private static readonly Size MiniPlayerSize = new(420, 250);
    private const double NormalMinWidth = 840;
    private const double NormalMinHeight = 420;

    private readonly VlcPlaybackEngine _engine;
    private readonly ThemeManager _themeManager;
    private readonly DispatcherTimer _hideControlsTimer;
    private bool _isVideoReady;
    private readonly List<string> _pendingOpen = [];
    private Point _lastMouseScreenPosition;
    private WindowState _stateBeforeFullscreen;
    private WindowState _stateBeforeMini;
    private Size _sizeBeforeMini;
    private Point _positionBeforeMini;
    private bool _pendingMiniPlayer;
    private bool _isMiniApplied;
    private bool _chromeUiUpdateQueued;
    private Rect? _boundsBeforeMaximize;
    private Window? _overlayWindow;
    private Point _queueDragStart;
    private int _queueDragIndex = -1;
    private int _queueDragCurrent = -1;

    public MainWindow(MainViewModel viewModel, VlcPlaybackEngine engine, ThemeManager themeManager)
    {
        InitializeComponent();
        ViewModel = viewModel;
        DataContext = viewModel;
        _engine = engine;
        _themeManager = themeManager;
        ApplySavedPlacement();

        _hideControlsTimer = new DispatcherTimer { Interval = ControlsHideDelay };
        _hideControlsTimer.Tick += (_, _) => HideControlsIfIdle();

        // Both bars share the same menu handlers; each anchors to the button that was clicked.
        foreach (var controls in new[] { DockedControls, FullscreenControls })
        {
            controls.RecentRequested += ShowRecentMenu;
            controls.SettingsRequested += ShowSettingsMenu;
            controls.TracksRequested += ShowTracksMenu;
            controls.SpeedRequested += ShowSpeedMenu;
        }

        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        // Rotation rebuilds the native player, and the video surface has to follow it.
        _engine.PlayerRecreated += (_, player) => VideoView.MediaPlayer = player;
        PreviewKeyDown += OnPreviewKeyDown;
        MouseEnter += (_, _) => ScheduleWindowChromeUiUpdate();
        MouseLeave += (_, _) => ScheduleWindowChromeUiUpdate();
        StateChanged += (_, _) => UpdateWindowChromeUi();
        SourceInitialized += (_, _) => ApplyWindowChromeState();
        Closing += OnClosing;
    }

    public MainViewModel ViewModel { get; }

    /// <summary>Defers opening until the video surface exists, otherwise libvlc spawns its own window.</summary>
    public void OpenWhenReady(IReadOnlyList<string> args)
    {
        if (_isVideoReady) ViewModel.OpenFromShell(args);
        else _pendingOpen.AddRange(args);
    }

    public void BringToFront()
    {
        if (WindowState == WindowState.Minimized) SystemCommands.RestoreWindow(this);
        if (Activate()) return;

        // Windows may refuse to hand over focus; at least surface the window.
        Topmost = true;
        Topmost = false;
        if (ViewModel.IsMiniPlayer) ShowMiniPlayerBar();
    }

    private void ApplyTitleBarTheme()
    {
        foreach (Window window in Application.Current.Windows)
            TitleBarTheme.Apply(window, ThemeCatalog.IsDark(_themeManager.Current));
    }

    private void VideoView_Loaded(object sender, RoutedEventArgs e)
    {
        VideoView.MediaPlayer = _engine.Player;
        _isVideoReady = true;

        if (_pendingOpen.Count > 0)
        {
            ViewModel.OpenFromShell([.. _pendingOpen]);
            _pendingOpen.Clear();
        }
    }

    private void VideoOverlay_Loaded(object sender, RoutedEventArgs e)
    {
        // VideoView hosts its content in a separate owned window that can take keyboard focus.
        var overlayWindow = GetWindow(VideoOverlay);
        if (overlayWindow is null || overlayWindow == this || _overlayWindow == overlayWindow) return;

        _overlayWindow = overlayWindow;
        overlayWindow.PreviewKeyDown += OnPreviewKeyDown;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(MainViewModel.IsFullscreen):
                ApplyFullscreen(ViewModel.IsFullscreen);
                break;
            case nameof(MainViewModel.IsPlaying):
                ShowControls();
                break;
            case nameof(MainViewModel.Theme):
            case nameof(MainViewModel.Accent):
                ApplyTitleBarTheme();
                break;
            case nameof(MainViewModel.IsMiniPlayer):
                ApplyMiniPlayer(ViewModel.IsMiniPlayer);
                break;
            case nameof(MainViewModel.Borderless):
                ApplyWindowChromeState();
                break;
        }
    }

    /// <summary>
    /// Applies the title bar state for the current window mode: the system chrome normally, a
    /// resizable chrome-less frame when borderless, and nothing at all in mini and fullscreen.
    /// </summary>
    private void ApplyWindowChromeState()
    {
        var vm = ViewModel;
        var wasMaximized = WindowState == WindowState.Maximized;
        if (wasMaximized && !vm.IsFullscreen) WindowState = WindowState.Normal;

        WindowChrome.SetWindowChrome(this, vm.IsFullscreen
            ? null
            : new WindowChrome
            {
                CaptionHeight = 0,
                ResizeBorderThickness = vm.IsMiniPlayer ? new Thickness(0) : new Thickness(6),
                GlassFrameThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0),
                UseAeroCaptionButtons = false,
            });

        WindowStyle = WindowStyle.None;
        ResizeMode = vm.IsFullscreen || vm.IsMiniPlayer ? ResizeMode.NoResize : ResizeMode.CanResize;

        if (wasMaximized && !vm.IsFullscreen) WindowState = WindowState.Maximized;

        UpdateWindowChromeUi();
        ApplyTitleBarTheme();
    }

    private void UpdateWindowChromeUi()
    {
        var vm = ViewModel;
        TitleBar.Visibility = !vm.IsMiniPlayer && !vm.IsFullscreen && !vm.Borderless
            ? Visibility.Visible
            : Visibility.Collapsed;
        DragStrip.Visibility = vm.Borderless && !vm.IsMiniPlayer && !vm.IsFullscreen
            ? Visibility.Visible
            : Visibility.Collapsed;
        MaximizeButton.Visibility = vm.IsMiniPlayer ? Visibility.Collapsed : Visibility.Visible;
        var chromeLess = (vm.IsMiniPlayer || vm.Borderless) && !vm.IsFullscreen;
        var pointerOver = IsMouseOver || VideoOverlay.IsMouseOver;
        WindowButtons.Visibility = chromeLess && pointerOver ? Visibility.Visible : Visibility.Collapsed;
        var maximized = WindowState == WindowState.Maximized;
        UpdateMaximizeButton(MaximizeButton, maximized);
        UpdateMaximizeButton(CaptionMaximizeButton, maximized);
    }

    private static void UpdateMaximizeButton(Button button, bool maximized)
    {
        button.Tag = maximized ? "WindowRestore" : "WindowMax";
        button.ToolTip = maximized ? "Restore" : "Maximize";
        button.SetValue(System.Windows.Automation.AutomationProperties.NameProperty,
            maximized ? "Restore window" : "Maximize window");
    }

    private void ScheduleWindowChromeUiUpdate()
    {
        if (_chromeUiUpdateQueued) return;
        _chromeUiUpdateQueued = true;
        Dispatcher.BeginInvoke(() =>
        {
            _chromeUiUpdateQueued = false;
            UpdateWindowChromeUi();
        }, DispatcherPriority.Input);
    }

    private void VideoOverlay_MouseEnter(object sender, MouseEventArgs e) => ScheduleWindowChromeUiUpdate();

    private void VideoOverlay_MouseLeave(object sender, MouseEventArgs e) => ScheduleWindowChromeUiUpdate();

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (IsInsideButton(e.OriginalSource as DependencyObject)) return;
        MoveWindow(e);
    }

    private void DragStrip_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => MoveWindow(e);

    private void MoveWindow(MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            ToggleMaximize();
            e.Handled = true;
            return;
        }

        if (e.LeftButton != MouseButtonState.Pressed) return;
        if (WindowState == WindowState.Maximized)
        {
            // DragMove on a maximized chrome-less window restores it to the monitor rect, which would
            // overwrite the real normal bounds. Double-click (handled above) is the way back down.
            e.Handled = true;
            return;
        }

        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // The button was released before the drag started.
        }
        e.Handled = true;
    }

    private void ToggleMaximize()
    {
        if (WindowState == WindowState.Maximized)
        {
            WindowState = WindowState.Normal;
            if (_boundsBeforeMaximize is { } bounds)
            {
                Left = bounds.Left;
                Top = bounds.Top;
                Width = bounds.Width;
                Height = bounds.Height;
                _boundsBeforeMaximize = null;
            }
            return;
        }

        _boundsBeforeMaximize = new Rect(Left, Top, Width, Height);
        WindowState = WindowState.Maximized;
    }

    private static bool IsInsideButton(DependencyObject? source)
    {
        for (var node = source; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is ButtonBase) return true;
        }
        return false;
    }

    private void WindowMinimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void WindowMaximize_Click(object sender, RoutedEventArgs e) => ToggleMaximize();

    private void WindowClose_Click(object sender, RoutedEventArgs e) => Close();

    private void LibrarySort_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { ContextMenu: { } menu } button) return;
        menu.PlacementTarget = button;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void LibrarySortItem_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is string name && Enum.TryParse<LibrarySort>(name, out var sort))
            ViewModel.LibrarySort = sort;
    }

    private void LibraryJump_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not string letter) return;

        var target = ViewModel.LibraryView.Cast<LibraryEntryViewModel>()
            .FirstOrDefault(row => LibraryJump.LetterFor(row.Title).ToString() == letter);
        if (target is not null && LibraryItems.ItemContainerGenerator.ContainerFromItem(target) is FrameworkElement container)
        {
            var offset = container.TransformToAncestor(LibraryScroll).Transform(new Point(0, 0)).Y;
            LibraryScroll.ScrollToVerticalOffset(LibraryScroll.VerticalOffset + offset);
        }
    }

    private void ApplyFullscreen(bool fullscreen)
    {
        if (fullscreen)
        {
            _stateBeforeFullscreen = WindowState;
            ApplyWindowChromeState();
            // Re-maximizing after removing the border is what makes the window cover the taskbar.
            WindowState = WindowState.Normal;
            WindowState = WindowState.Maximized;
            ShowControls();
            return;
        }

        ApplyWindowChromeState();
        WindowState = _stateBeforeFullscreen;
        // The pill is about to collapse; do not leave keyboard focus on a hidden control.
        if (FullscreenBar.IsKeyboardFocusWithin) FocusManager.SetFocusedElement(this, null);
        if (_pendingMiniPlayer && ViewModel.IsMiniPlayer)
        {
            _pendingMiniPlayer = false;
            ApplyMiniPlayer(true);
            return;
        }
        ShowControls();
    }

    private void ApplyMiniPlayer(bool mini)
    {
        if (mini && ViewModel.IsFullscreen)
        {
            // The fullscreen handler reapplies this once the border is back.
            _pendingMiniPlayer = true;
            ViewModel.IsFullscreen = false;
            return;
        }
        if (!mini && _pendingMiniPlayer)
        {
            _pendingMiniPlayer = false;
            if (ViewModel.IsFullscreen) return;
        }

        if (mini)
        {
            _stateBeforeMini = WindowState;
            _sizeBeforeMini = WindowState == WindowState.Normal ? new Size(Width, Height) : RestoreBounds.Size;
            _positionBeforeMini = WindowState == WindowState.Normal ? new Point(Left, Top) : RestoreBounds.TopLeft;
            ShowMiniPlayerBar();
            ApplyWindowChromeState();
        }
        else
        {
            if (_isMiniApplied)
            {
                ViewModel.MiniPlayerPlacement = new MiniPlayerBounds(Left, Top, Width, Height);
                _isMiniApplied = false;
                ViewModel.SaveSettings();
            }

            MinWidth = NormalMinWidth;
            MinHeight = NormalMinHeight;
            WindowState = _stateBeforeMini;
            Width = _sizeBeforeMini.Width;
            Height = _sizeBeforeMini.Height;
            Left = _positionBeforeMini.X;
            Top = _positionBeforeMini.Y;
            ApplyWindowChromeState();
        }
        ShowControls();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_isMiniApplied)
        {
            ViewModel.MiniPlayerPlacement = new MiniPlayerBounds(Left, Top, Width, Height);
        }
        else
        {
            var bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
            ViewModel.WindowPlacement = new WindowPlacement(bounds.Left, bounds.Top, bounds.Width, bounds.Height,
                                                            WindowState == WindowState.Maximized);
        }
        // Application clears MainWindow before OnExit, so its SaveSettings backstop never runs on a normal close.
        ViewModel.SaveSettings();
    }

    private void ApplySavedPlacement()
    {
        if (ViewModel.WindowPlacement is not { } placement) return;

        var areaLeft = SystemParameters.VirtualScreenLeft;
        var areaTop = SystemParameters.VirtualScreenTop;
        var areaWidth = SystemParameters.VirtualScreenWidth;
        var areaHeight = SystemParameters.VirtualScreenHeight;

        // Clamp so a window saved on a monitor that is gone still lands on a visible one.
        var width = Math.Clamp(placement.Width, MinWidth, Math.Max(MinWidth, areaWidth));
        var height = Math.Clamp(placement.Height, MinHeight, Math.Max(MinHeight, areaHeight));
        WindowStartupLocation = WindowStartupLocation.Manual;
        Width = width;
        Height = height;
        Left = Math.Clamp(placement.Left, areaLeft, areaLeft + areaWidth - width);
        Top = Math.Clamp(placement.Top, areaTop, areaTop + areaHeight - height);
        if (placement.IsMaximized) WindowState = WindowState.Maximized;
    }

    private void ShowMiniPlayerBar()
    {
        if (WindowState == WindowState.Minimized) SystemCommands.RestoreWindow(this);
        if (WindowState != WindowState.Normal) WindowState = WindowState.Normal;
        if (ViewModel.IsFullscreen) return;

        // MinWidth/MinHeight from the normal layout would clamp the compact size.
        MinWidth = 0;
        MinHeight = 0;
        ViewModel.IsQueueVisible = false;

        // Reopen where the mini player was left, clamped to the current work area (monitors change).
        var area = SystemParameters.WorkArea;
        var saved = ViewModel.MiniPlayerPlacement;
        var width = Math.Clamp(saved?.Width ?? MiniPlayerSize.Width, 320, Math.Max(320, area.Width));
        var height = Math.Clamp(saved?.Height ?? MiniPlayerSize.Height, 180, Math.Max(180, area.Height));
        var left = saved?.Left ?? area.Right - width - 24;
        var top = saved?.Top ?? area.Bottom - height - 24;

        Width = width;
        Height = height;
        Left = Math.Clamp(left, area.Left, Math.Max(area.Left, area.Right - width));
        Top = Math.Clamp(top, area.Top, Math.Max(area.Top, area.Bottom - height));
        _isMiniApplied = true;
    }

    private void ShowControls()
    {
        // The mini player keeps its own bar visible at all times. The fullscreen bar lives inside
        // the video overlay; collapsing the docked bar lets the video (and overlay) span the window.
        var fullscreen = ViewModel.IsFullscreen && !ViewModel.IsMiniPlayer;
        ControlBar.Visibility = fullscreen || ViewModel.IsMiniPlayer ? Visibility.Collapsed : Visibility.Visible;
        FullscreenBar.Visibility = fullscreen ? Visibility.Visible : Visibility.Collapsed;
        VideoOverlay.Cursor = ViewModel.IsMiniPlayer ? Cursors.Arrow : null;

        _hideControlsTimer.Stop();
        if (fullscreen) _hideControlsTimer.Start();
    }

    private void HideControlsIfIdle()
    {
        _hideControlsTimer.Stop();
        if (!ViewModel.IsFullscreen || ViewModel.IsMiniPlayer || !ViewModel.IsPlaying) return;
        if (FullscreenBar.IsMouseOver || FullscreenBar.IsKeyboardFocusWithin || QueuePanel.IsMouseOver) return;

        FullscreenBar.Visibility = Visibility.Collapsed;
        VideoOverlay.Cursor = Cursors.None;
    }

    private void OnMouseActivity(object sender, MouseEventArgs e)
    {
        var element = (FrameworkElement)sender;
        var position = element.PointToScreen(e.GetPosition(element));
        // WPF raises spurious MouseMove events when layout changes; only react to real movement.
        if (position == _lastMouseScreenPosition) return;

        _lastMouseScreenPosition = position;
        ShowControls();
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Never steal keys from text entry (the shortcuts dialog sets its own handler).
        if (Keyboard.FocusedElement is DependencyObject focused && FindAncestor<TextBoxBase>(focused) is not null) return;

        var key = e.Key == Key.System ? e.SystemKey : e.Key;

        // Tabbing into the fullscreen pill brings it back and hands focus over. The pill lives
        // in the video overlay window, so Tab cannot reach it from the main window on its own.
        if (key == Key.Tab && ViewModel.IsFullscreen && !ViewModel.IsMiniPlayer
            && !FullscreenBar.IsKeyboardFocusWithin)
        {
            ShowControls();
            var backwards = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                _overlayWindow?.Activate();
                FullscreenControls.FocusFirst(backwards);
            }));
            e.Handled = true;
        }

        if (!ViewModel.Shortcuts.TryGetCommand(key, Keyboard.Modifiers, out var command)) return;

        ViewModel.Execute(command);
        e.Handled = true;
    }

    private static T? FindAncestor<T>(DependencyObject? element) where T : DependencyObject
    {
        for (var current = element; current is not null; current = VisualTreeHelper.GetParent(current))
            if (current is T match) return match;
        return null;
    }

    private void OnMouseWheel(object sender, MouseWheelEventArgs e)
    {
        ViewModel.Execute(e.Delta > 0 ? PlayerCommand.VolumeUp : PlayerCommand.VolumeDown);
        e.Handled = true;
    }

    private void VideoOverlay_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // The overlay lives in a separate window; pull focus back so keyboard shortcuts keep working.
        Activate();

        if (ViewModel.IsMiniPlayer && e.LeftButton == MouseButtonState.Pressed && !ViewModel.IsFullscreen)
        {
            try
            {
                DragMove();
            }
            catch (InvalidOperationException)
            {
                // The button was released before the drag started.
            }
            return;
        }

        if (e.ClickCount == 2) ViewModel.Execute(PlayerCommand.ToggleFullscreen);
    }

    private void ShowSettingsMenu(Button anchor)
    {
        var vm = ViewModel;
        var menu = NewMenu(anchor);

        var mini = CheckItem("Mini player", vm.IsMiniPlayer, vm.ToggleMiniPlayerCommand, null);
        mini.InputGestureText = GestureText(PlayerCommand.ToggleMiniPlayer);
        menu.Items.Add(mini);

        var borderless = CheckItem("Borderless window", vm.Borderless, vm.ToggleBorderlessCommand, null);
        borderless.ToolTip = "Hide the title bar; drag the top edge of the video to move the window";
        menu.Items.Add(borderless);

        var screenshot = CheckItem("Screenshot", false, vm.TakeScreenshotCommand, null);
        screenshot.IsCheckable = false;
        screenshot.InputGestureText = GestureText(PlayerCommand.TakeScreenshot);
        screenshot.IsEnabled = vm.HasMedia && !vm.IsAudioOnly;
        menu.Items.Add(screenshot);

        var screenshotFolder = new MenuItem
        {
            Header = "Screenshot folder…",
            Command = vm.ChooseScreenshotFolderCommand,
            ToolTip = vm.ScreenshotFolder is { } custom ? $"Saving to {custom}" : "Currently saving beside the media",
        };
        menu.Items.Add(screenshotFolder);
        if (vm.ScreenshotFolder is not null)
        {
            menu.Items.Add(new MenuItem
            {
                Header = "Use the media's folder for screenshots",
                Command = vm.UseMediaFolderForScreenshotsCommand,
            });
        }

        menu.Items.Add(new MenuItem { Header = new TextBlock { Text = "Open URL…" }, Command = new RelayAction(ShowOpenUrl) });

        menu.Items.Add(new Separator());

        var audioOnly = CheckItem("Audio-only view", vm.IsAudioOnlyView, vm.ToggleAudioOnlyCommand, null);
        audioOnly.IsEnabled = vm.CanToggleAudioOnly;
        audioOnly.InputGestureText = GestureText(PlayerCommand.ToggleAudioOnly);
        audioOnly.ToolTip = "Show the now-playing panel and visual effects instead of the picture";
        menu.Items.Add(audioOnly);

        var effects = new MenuItem
        {
            Header = new TextBlock { Text = "Visual effects" },
            InputGestureText = GestureText(PlayerCommand.CycleVisualizer),
            ToolTip = vm.VisualizerLabel,
        };
        foreach (var effect in new[]
                 {
                     VisualizerEffect.Off, VisualizerEffect.Bars, VisualizerEffect.Ring,
                     VisualizerEffect.Wave, VisualizerEffect.Orbits, VisualizerEffect.ShuffleMix,
                 })
        {
            effects.Items.Add(CheckItem(EffectName(effect), vm.Visualizer == effect, vm.SelectVisualizerCommand, effect));
        }
        menu.Items.Add(effects);

        var hardware = CheckItem("Hardware decoding", vm.IsHardwareDecodingOn, vm.ToggleHardwareDecodingCommand, null);
        hardware.ToolTip = "Off forces software decoding; Auto retries in software if the GPU decoder fails";
        menu.Items.Add(hardware);

        menu.Items.Add(new Separator());

        var library = CheckItem("Library", vm.IsLibraryVisible, vm.ToggleLibraryCommand, null);
        library.InputGestureText = GestureText(PlayerCommand.ToggleLibrary);
        menu.Items.Add(library);
        menu.Items.Add(new MenuItem { Header = new TextBlock { Text = "Add folder to library…" }, Command = vm.AddLibraryFolderCommand });
        menu.Items.Add(new MenuItem
        {
            Header = new TextBlock { Text = "Rescan library" },
            Command = vm.RescanLibraryCommand,
            IsEnabled = vm.HasLibraryFolders,
        });
        if (vm.LibraryFolders.Count > 0)
        {
            var remove = new MenuItem { Header = new TextBlock { Text = "Remove from library" } };
            foreach (var folder in vm.LibraryFolders)
            {
                var name = Path.GetFileName(folder) is { Length: > 0 } folderName ? folderName : folder;
                remove.Items.Add(new MenuItem
                {
                    Header = new TextBlock { Text = name, MaxWidth = 280, TextTrimming = TextTrimming.CharacterEllipsis },
                    ToolTip = folder,
                    Command = vm.RemoveLibraryFolderCommand,
                    CommandParameter = folder,
                });
            }
            menu.Items.Add(remove);
        }

        menu.Items.Add(new Separator());
        var appearance = new MenuItem { Header = new TextBlock { Text = "Appearance…" } };
        appearance.Click += (_, _) => ShowAppearance();
        menu.Items.Add(appearance);

        var shortcuts = new MenuItem { Header = new TextBlock { Text = "Keyboard shortcuts…" } };
        shortcuts.Click += (_, _) => ShowShortcuts();
        menu.Items.Add(shortcuts);
        menu.Items.Add(new MenuItem { Header = new TextBlock { Text = "About VELA-Media" }, Command = new RelayAction(ShowAbout) });

        menu.IsOpen = true;
    }

    private string GestureText(PlayerCommand command) =>
        ViewModel.Shortcuts.GestureFor(command) is { } shortcut ? KeyNames.Describe(shortcut) : "";

    private void ShowAppearance()
    {
        var window = new AppearanceWindow(ViewModel) { Owner = this };
        window.ShowDialog();
        Activate();
    }

    private void ShowShortcuts()
    {
        var window = new ShortcutsWindow(ViewModel.Shortcuts, ViewModel.SaveSettings,
                                         ThemeCatalog.IsDark(ViewModel.Theme)) { Owner = this };
        window.ShowDialog();
        Activate();
    }

    private void ShowAbout()
    {
        var window = new AboutWindow(ThemeCatalog.IsDark(ViewModel.Theme)) { Owner = this };
        window.ShowDialog();
        Activate();
    }

    private void ShowOpenUrl()
    {
        var window = new OpenUrlWindow(ThemeCatalog.IsDark(ViewModel.Theme)) { Owner = this };
        if (window.ShowDialog() == true && window.Url is { Length: > 0 } url) ViewModel.OpenStream(url);
        Activate();
    }

    private void ShowRecentMenu(Button anchor)
    {
        var menu = NewMenu(anchor);

        foreach (var entry in ViewModel.RecentEntries)
        {
            var header = new StackPanel { MaxWidth = 380 };
            header.Children.Add(new TextBlock { Text = entry.Title, Style = (Style)FindResource("BaseText"), TextTrimming = TextTrimming.CharacterEllipsis });
            header.Children.Add(new TextBlock { Text = entry.Location, Style = (Style)FindResource("MutedText"), FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis });
            menu.Items.Add(new MenuItem { Header = header, Command = ViewModel.OpenRecentCommand, CommandParameter = entry.Source, ToolTip = entry.Source });
        }

        if (menu.Items.Count == 0)
        {
            menu.Items.Add(new MenuItem { Header = "No recent files", IsEnabled = false });
        }
        else
        {
            menu.Items.Add(new Separator());
            menu.Items.Add(new MenuItem { Header = "Clear recent files", Command = ViewModel.ClearRecentCommand });
        }

        menu.IsOpen = true;
    }

    private void ShowTracksMenu(Button anchor)
    {
        var vm = ViewModel;
        var menu = NewMenu(anchor);

        menu.Items.Add(SectionHeader("Audio"));
        foreach (var track in vm.AudioTracks)
        {
            menu.Items.Add(CheckItem(track.Name, track.Id == vm.AudioTrack, vm.SelectAudioTrackCommand, track));
        }
        if (vm.AudioTracks.Count == 0) menu.Items.Add(new MenuItem { Header = Indented("No audio tracks"), IsEnabled = false });
        menu.Items.Add(DelayItem("Audio delay", vm.AudioDelay, "J / K", vm.ResetAudioDelayCommand));

        menu.Items.Add(new Separator());

        menu.Items.Add(SectionHeader("Subtitles"));
        menu.Items.Add(CheckItem("Off", !vm.IsSubtitleOn, vm.SelectSubtitleTrackCommand, null));
        foreach (var track in vm.SubtitleTracks)
        {
            menu.Items.Add(CheckItem(track.Name, track.Id == vm.SubtitleTrack, vm.SelectSubtitleTrackCommand, track));
        }
        menu.Items.Add(new MenuItem { Header = Indented("Add subtitle file…"), Command = vm.AddSubtitleFileCommand });
        menu.Items.Add(DelayItem("Subtitle delay", vm.SubtitleDelay, "G / H", vm.ResetSubtitleDelayCommand));

        menu.Items.Add(new Separator());
        menu.Items.Add(SectionHeader("Video"));

        var aspect = new MenuItem { Header = new TextBlock { Text = "Aspect ratio" }, ToolTip = $"Current: {vm.AspectRatioLabel}" };
        foreach (var ratio in VideoModes.AspectRatios)
            aspect.Items.Add(CheckItem(VideoModes.AspectLabel(ratio), string.Equals(vm.AspectRatio, ratio, StringComparison.OrdinalIgnoreCase), vm.SetAspectRatioCommand, ratio));
        menu.Items.Add(aspect);

        var zoom = new MenuItem { Header = new TextBlock { Text = "Zoom" }, ToolTip = $"Current: {vm.ZoomLabel}" };
        foreach (var step in VideoModes.ZoomSteps)
            zoom.Items.Add(CheckItem(VideoModes.ZoomLabel(step), Math.Abs(vm.Zoom - step) < 0.001, vm.SetZoomCommand, step));
        menu.Items.Add(zoom);

        var rotation = new MenuItem { Header = new TextBlock { Text = "Rotation" }, ToolTip = $"Current: {vm.RotationLabel}" };
        foreach (var degrees in VideoModes.RotationSteps)
            rotation.Items.Add(CheckItem(VideoModes.RotationLabel(degrees), vm.Rotation == degrees, vm.SetRotationCommand, degrees));
        menu.Items.Add(rotation);

        var deinterlace = new MenuItem { Header = new TextBlock { Text = "Deinterlace" }, ToolTip = $"Current: {vm.DeinterlaceLabel}" };
        foreach (var mode in VideoModes.DeinterlaceModes)
            deinterlace.Items.Add(CheckItem(VideoModes.DeinterlaceLabel(mode), vm.Deinterlace == mode, vm.SetDeinterlaceCommand, mode));
        menu.Items.Add(deinterlace);

        menu.Items.Add(new MenuItem
        {
            Header = Indented("Reset video modes"),
            Command = vm.ResetVideoModesCommand,
            IsEnabled = vm.AspectRatio is not null || vm.Zoom > 0 || vm.Rotation != 0 || vm.Deinterlace != VideoDeinterlace.Off,
        });

        menu.IsOpen = true;
    }

    private void ShowSpeedMenu(Button anchor)
    {
        var menu = NewMenu(anchor);
        menu.Items.Add(SectionHeader("Speed"));

        foreach (var rate in PlaybackRates.Steps)
        {
            var label = PlaybackRates.IsNormal(rate) ? "Normal" : PlaybackRates.Format(rate);
            menu.Items.Add(CheckItem(label, PlaybackRates.AreEqual(rate, ViewModel.Rate), ViewModel.SetRateCommand, rate));
        }

        menu.Items.Add(new Separator());
        menu.Items.Add(new MenuItem { Header = new TextBlock { Text = "[ and ] to change, = to reset", FontSize = 11 }, IsEnabled = false });

        menu.IsOpen = true;
    }

    private static ContextMenu NewMenu(UIElement placementTarget) =>
        new() { PlacementTarget = placementTarget, Placement = PlacementMode.Top };

    private static MenuItem SectionHeader(string text) =>
        new() { Header = new TextBlock { Text = text, FontSize = 11, FontWeight = FontWeights.SemiBold }, IsEnabled = false };

    private static MenuItem CheckItem(string header, bool isChecked, ICommand? command, object? parameter) => new()
    {
        Header = new TextBlock { Text = header, MaxWidth = 320, TextTrimming = TextTrimming.CharacterEllipsis },
        IsCheckable = true,
        IsChecked = isChecked,
        Command = command,
        CommandParameter = parameter,
    };

    private static string EffectName(VisualizerEffect effect) => effect switch
    {
        VisualizerEffect.Off => "Off",
        VisualizerEffect.Bars => "Bars",
        VisualizerEffect.Ring => "Ring",
        VisualizerEffect.Wave => "Wave",
        VisualizerEffect.Orbits => "Orbits",
        _ => "Shuffle mix",
    };

    private static TextBlock Indented(string text) => new() { Text = text, Margin = new Thickness(22, 0, 0, 0) };

    private MenuItem DelayItem(string label, TimeSpan delay, string keys, ICommand resetCommand)
    {
        var row = new DockPanel { Margin = new Thickness(22, 0, 0, 0), LastChildFill = false };
        var value = new TextBlock { Text = TimeFormatter.FormatDelay(delay), Foreground = (Brush)FindResource("TextMutedBrush"), Margin = new Thickness(24, 0, 0, 0) };
        DockPanel.SetDock(value, Dock.Right);
        row.Children.Add(value);
        row.Children.Add(new TextBlock { Text = label });

        var item = new MenuItem
        {
            Header = row,
            Command = resetCommand,
            IsEnabled = delay != TimeSpan.Zero,
            ToolTip = $"Adjust with {keys}. Click to reset.",
        };
        ToolTipService.SetShowOnDisabled(item, true);
        return item;
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = GetDroppedPaths(e).Any(p => Directory.Exists(p) || MediaFileTypes.IsSupported(p)
                                              || (ViewModel.HasMedia && MediaFileTypes.IsSubtitle(p)))
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e) => HandleDrop(e, append: false);

    private void QueuePanel_Drop(object sender, DragEventArgs e) => HandleDrop(e, append: true);

    private void QueueList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Only row buttons start a reorder; the hover remove button and empty space don't.
        var row = FindAncestor<Button>(e.OriginalSource as DependencyObject);
        _queueDragIndex = row is { Tag: null } ? IndexOfQueueRow(e.OriginalSource as DependencyObject) : -1;
        _queueDragStart = e.GetPosition(this);
    }

    private void QueueList_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_queueDragIndex < 0 || e.LeftButton != MouseButtonState.Pressed) return;

        var delta = e.GetPosition(this) - _queueDragStart;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        var index = _queueDragIndex;
        _queueDragIndex = -1;
        if (index >= ViewModel.QueueEntries.Count) return;

        _queueDragCurrent = index;
        DragDrop.DoDragDrop((DependencyObject)sender, new DataObject(QueueDragFormat, index), DragDropEffects.Move);
        _queueDragCurrent = -1;
    }

    private void QueueList_DragOver(object sender, DragEventArgs e)
    {
        // File drops aren't ours; they bubble to the panel handler and append.
        if (!e.Data.GetDataPresent(QueueDragFormat)) return;

        // Rows swap live under the pointer, which doubles as the insertion feedback.
        var target = IndexOfQueueRow(e.OriginalSource as DependencyObject);
        if (target >= 0 && _queueDragCurrent >= 0 && target != _queueDragCurrent)
        {
            ViewModel.MoveQueueEntry(_queueDragCurrent, target);
            _queueDragCurrent = target;
        }
        e.Effects = DragDropEffects.Move;
        e.Handled = true;
    }

    private void QueueList_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(QueueDragFormat)) return;
        e.Effects = DragDropEffects.Move;
        e.Handled = true;
        _queueDragCurrent = -1;
    }

    private int IndexOfQueueRow(DependencyObject? source)
    {
        for (var node = source; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is ContentPresenter presenter &&
                QueueList.ItemContainerGenerator.IndexFromContainer(presenter) is >= 0 and var index)
            {
                return index;
            }
        }
        return -1;
    }

    private async void HandleDrop(DragEventArgs e, bool append)
    {
        e.Handled = true;
        var paths = GetDroppedPaths(e);
        Activate();

        var sources = await MediaSources.ExpandAsync(paths, supportedFilesOnly: true);

        if (sources.Count > 0)
        {
            ViewModel.OpenSources(sources, append);
        }
        else
        {
            var subtitles = paths.Where(p => File.Exists(p) && MediaFileTypes.IsSubtitle(p)).ToList();
            if (!ViewModel.HasMedia || subtitles.Count == 0) return;
            foreach (var path in subtitles) ViewModel.LoadSubtitleFile(path);
        }
    }

    private static string[] GetDroppedPaths(DragEventArgs e) =>
        e.Data.GetData(DataFormats.FileDrop) as string[] ?? [];

    private sealed class RelayAction(Action action) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => action();
    }
}
