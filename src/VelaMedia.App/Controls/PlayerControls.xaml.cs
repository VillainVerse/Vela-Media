using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using VelaMedia.App.ViewModels;
using VelaMedia.Core.Formatting;

namespace VelaMedia.App.Controls;

/// <summary>
/// Transport bar shared by the docked bar and the fullscreen floating bar. The two live in
/// different windows (the video overlay is its own top-level window), so menus are raised
/// as events and anchored by the host window.
/// </summary>
public partial class PlayerControls : UserControl
{
    public static readonly DependencyProperty TabNavigationProperty = DependencyProperty.Register(
        nameof(TabNavigation), typeof(bool), typeof(PlayerControls), new PropertyMetadata(false));

    private const double PreviewPopupWidth = 204;
    private readonly DispatcherTimer _previewDebounce;
    private CancellationTokenSource? _previewRequest;
    private double _pendingPreviewSeconds;
    private double _pendingPreviewX;
    private bool _previewOpen;

    public PlayerControls()
    {
        InitializeComponent();
        Loaded += (_, _) => ApplyTabNavigation();
        IsVisibleChanged += (_, _) => ApplyTabNavigation();
        Unloaded += (_, _) => ClosePreview();

        _previewDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(90) };
        _previewDebounce.Tick += (_, _) => _ = RefreshPreviewAsync();
    }

    /// <summary>
    /// When true, the bar's buttons and sliders join the tab order and show a focus ring.
    /// Only the fullscreen pill turns this on; the docked bar stays mouse-first.
    /// </summary>
    public bool TabNavigation
    {
        get => (bool)GetValue(TabNavigationProperty);
        set => SetValue(TabNavigationProperty, value);
    }

    public event Action<Button>? RecentRequested;
    public event Action<Button>? SettingsRequested;
    public event Action<Button>? TracksRequested;
    public event Action<Button>? SpeedRequested;

    private void Recent_Click(object sender, RoutedEventArgs e) => RecentRequested?.Invoke((Button)sender);

    private void Settings_Click(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke((Button)sender);

    private void Tracks_Click(object sender, RoutedEventArgs e) => TracksRequested?.Invoke((Button)sender);

    private void Speed_Click(object sender, RoutedEventArgs e) => SpeedRequested?.Invoke((Button)sender);

    private void SeekSlider_DragStarted(object sender, DragStartedEventArgs e) =>
        (DataContext as MainViewModel)?.BeginUserSeek();

    private void SeekSlider_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        (DataContext as MainViewModel)?.EndUserSeek();
        if (!SeekSlider.IsMouseOver) ClosePreview();
    }

    private void SeekSlider_MouseMove(object sender, MouseEventArgs e)
    {
        if (DataContext is not MainViewModel vm || !vm.IsVideoVisible || vm.CurrentMedia is not { IsStream: false })
            return;
        if (vm.DurationSeconds <= 0 || SeekSlider.Template.FindName("PART_Track", SeekSlider) is not Track track
            || track.Thumb is not { } thumb)
        {
            return;
        }

        var point = e.GetPosition(track);
        var usable = track.ActualWidth - thumb.ActualWidth;
        var fraction = usable <= 0 ? 0 : Math.Clamp((point.X - thumb.ActualWidth / 2) / usable, 0, 1);

        _pendingPreviewSeconds = fraction * vm.DurationSeconds;
        _pendingPreviewX = point.X;
        PreviewTime.Text = TimeFormatter.Format(TimeSpan.FromSeconds(_pendingPreviewSeconds));
        PositionPreview();

        if (!_previewOpen)
        {
            // Empty until the still arrives so a previous file's frame never shows.
            PreviewImage.Source = null;
            SeekPreviewPopup.IsOpen = true;
            _previewOpen = true;
        }

        _previewDebounce.Stop();
        _previewDebounce.Start();
    }

    private void SeekSlider_MouseLeave(object sender, MouseEventArgs e)
    {
        // A thumb drag captures the mouse, so the popup stays up until the drag ends.
        if (SeekSlider.IsMouseCaptureWithin) return;
        ClosePreview();
    }

    private async Task RefreshPreviewAsync()
    {
        _previewDebounce.Stop();
        if (DataContext is not MainViewModel vm || !_previewOpen) return;

        _previewRequest?.Cancel();
        _previewRequest?.Dispose();
        var request = new CancellationTokenSource();
        _previewRequest = request;

        var bitmap = await vm.LoadSeekPreviewAsync(TimeSpan.FromSeconds(_pendingPreviewSeconds), request.Token);
        if (request.IsCancellationRequested || bitmap is null || !_previewOpen) return;

        PreviewImage.Source = bitmap;
        PreviewImage.LayoutTransform = vm.Rotation == 0 ? Transform.Identity : new RotateTransform(vm.Rotation);
    }

    private void PositionPreview()
    {
        if (SeekSlider.Template.FindName("PART_Track", SeekSlider) is not Track track) return;

        var offset = track.TranslatePoint(new Point(0, 0), SeekSlider).X;
        var x = _pendingPreviewX + offset;
        SeekPreviewPopup.HorizontalOffset = Math.Clamp(x - PreviewPopupWidth / 2, 0,
            Math.Max(0, SeekSlider.ActualWidth - PreviewPopupWidth));
    }

    private void ClosePreview()
    {
        _previewDebounce.Stop();
        _previewRequest?.Cancel();
        _previewRequest?.Dispose();
        _previewRequest = null;

        if (!_previewOpen) return;
        _previewOpen = false;
        SeekPreviewPopup.IsOpen = false;
        PreviewImage.Source = null;
    }

    private void ApplyTabNavigation()
    {
        if (!TabNavigation) return;

        // Keep tabbing inside the pill: it is the only visible chrome while fullscreen.
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Cycle);
        var ring = TryFindResource("KeyboardFocusRing") as Style;

        foreach (var control in FocusTargets(this))
        {
            control.Focusable = true;
            control.IsTabStop = true;
            if (ring is not null) control.FocusVisualStyle = ring;
        }
    }

    private static IEnumerable<Control> FocusTargets(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is ButtonBase or Slider)
            {
                yield return (Control)child;
                continue;
            }

            foreach (var nested in FocusTargets(child)) yield return nested;
        }
    }

    /// <summary>
    /// Moves keyboard focus into the bar. The pill lives in the video overlay window, so Tab
    /// from the main window cannot reach it without this handoff.
    /// </summary>
    public bool FocusFirst(bool backwards = false)
    {
        // Re-assert tab stops at handoff: the pill's Loaded pass can run before the overlay
        // window is ready, which leaves the controls non-focusable by the time Tab arrives.
        ApplyTabNavigation();

        var targets = FocusTargets(this).Where(c => c.IsVisible && c.IsEnabled).ToList();
        if (targets.Count == 0) return false;

        return (backwards ? targets[^1] : targets[0]).Focus();
    }
}
