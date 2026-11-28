using System.Windows;
using System.Windows.Media;
using VelaMedia.Core.Settings;

namespace VelaMedia.App.Controls;

/// <summary>
/// Draws the selected audio visualizer from FFT bands. It runs its own frame clock so smoothing is
/// time-based, and it only asks for frames while it is visible and switched on.
/// </summary>
public sealed class SpectrumView : FrameworkElement
{
    public const int BandCount = 28;
    private const double MaxFrameStep = 0.1;
    private const double Tau = Math.PI * 2;
    private static readonly Color FallbackAccent = Color.FromRgb(0xE9, 0x3D, 0x8E);

    private readonly float[] _shown = new float[BandCount];
    private readonly float[] _target = new float[BandCount];
    private DateTime _lastFrame;
    private double _time;
    private bool _clockRunning;

    public static readonly DependencyProperty SpectrumProperty = DependencyProperty.Register(
        nameof(Spectrum), typeof(float[]), typeof(SpectrumView), new FrameworkPropertyMetadata(null));

    public static readonly DependencyProperty VisualizerProperty = DependencyProperty.Register(
        nameof(Visualizer), typeof(VisualizerEffect), typeof(SpectrumView),
        new FrameworkPropertyMetadata(VisualizerEffect.Bars, OnVisualStateChanged));

    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.Register(
        nameof(IsActive), typeof(bool), typeof(SpectrumView),
        new FrameworkPropertyMetadata(false, OnVisualStateChanged));

    public static readonly DependencyProperty AccentBrushProperty = DependencyProperty.Register(
        nameof(AccentBrush), typeof(Brush), typeof(SpectrumView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Latest frame's bands, each 0..1; replaced wholesale by the view model.</summary>
    public float[]? Spectrum
    {
        get => (float[]?)GetValue(SpectrumProperty);
        set => SetValue(SpectrumProperty, value);
    }

    public VisualizerEffect Visualizer
    {
        get => (VisualizerEffect)GetValue(VisualizerProperty);
        set => SetValue(VisualizerProperty, value);
    }

    public bool IsActive
    {
        get => (bool)GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    public Brush? AccentBrush
    {
        get => (Brush?)GetValue(AccentBrushProperty);
        set => SetValue(AccentBrushProperty, value);
    }

    public SpectrumView()
    {
        IsHitTestVisible = false;
        Loaded += (_, _) => UpdateClock();
        Unloaded += (_, _) => UpdateClock();
    }

    private static void OnVisualStateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var view = (SpectrumView)d;
        view.UpdateClock();
        view.InvalidateVisual();
    }

    private void UpdateClock()
    {
        var shouldRun = IsLoaded && IsVisible && IsActive && Visualizer is not (VisualizerEffect.Off or VisualizerEffect.ShuffleMix);
        if (shouldRun == _clockRunning) return;

        _clockRunning = shouldRun;
        if (shouldRun)
        {
            _lastFrame = DateTime.UtcNow;
            CompositionTarget.Rendering += OnRendering;
        }
        else
        {
            CompositionTarget.Rendering -= OnRendering;
        }
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        var now = DateTime.UtcNow;
        var dt = Math.Clamp((now - _lastFrame).TotalSeconds, 0.001, MaxFrameStep);
        _lastFrame = now;
        _time += dt;

        ReadTarget();
        var attack = (float)(1 - Math.Exp(-dt * 30));
        var release = (float)(1 - Math.Exp(-dt * 7));
        for (var i = 0; i < BandCount; i++)
        {
            var target = _target[i];
            var factor = target > _shown[i] ? attack : release;
            _shown[i] += (target - _shown[i]) * factor;
        }

        InvalidateVisual();
    }

    private void ReadTarget()
    {
        var source = Spectrum;
        if (source is null || source.Length == 0)
        {
            Array.Clear(_target);
            return;
        }

        if (source.Length == BandCount)
        {
            source.CopyTo(_target, 0);
            return;
        }

        for (var i = 0; i < BandCount; i++)
        {
            var position = i * (source.Length - 1) / (double)(BandCount - 1);
            var lower = (int)position;
            var upper = Math.Min(source.Length - 1, lower + 1);
            var fraction = (float)(position - lower);
            _target[i] = source[lower] * (1 - fraction) + source[upper] * fraction;
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        if (width < 40 || height < 40) return;

        var accent = CurrentAccent();
        switch (Visualizer)
        {
            case VisualizerEffect.Bars:
                DrawBars(dc, width, height, accent);
                break;
            case VisualizerEffect.Ring:
                DrawRing(dc, width, height, accent);
                break;
            case VisualizerEffect.Wave:
                DrawWave(dc, width, height, accent);
                break;
            case VisualizerEffect.Orbits:
                DrawOrbits(dc, width, height, accent);
                break;
        }
    }

    private void DrawBars(DrawingContext dc, double width, double height, Color accent)
    {
        var slot = width / BandCount;
        var barWidth = Math.Min(slot * 0.55, 30);
        var baseline = height - 2;
        var maxHeight = height * 0.3;

        var glow = Frozen(Color.FromArgb(42, accent.R, accent.G, accent.B));
        var main = Frozen(Color.FromArgb(200, accent.R, accent.G, accent.B));

        for (var i = 0; i < BandCount; i++)
        {
            var barHeight = 3 + _shown[i] * maxHeight;
            var x = slot * i + (slot - barWidth) / 2;
            var rect = new Rect(x, baseline - barHeight, barWidth, barHeight);
            dc.DrawRoundedRectangle(glow, null, new Rect(x - 3, rect.Y, barWidth + 6, barHeight), 6, 6);
            dc.DrawRoundedRectangle(main, null, rect, barWidth / 2.4, barWidth / 2.4);
        }
    }

    private void DrawRing(DrawingContext dc, double width, double height, Color accent)
    {
        var cx = width / 2;
        var cy = height * 0.48;
        var radius = Math.Min(height * 0.34, width * 0.2);
        var reach = Math.Min(58, radius * 0.42);

        var guide = Frozen(Color.FromArgb(28, accent.R, accent.G, accent.B));
        dc.DrawEllipse(null, new Pen(guide, 1), new Point(cx, cy), radius + reach * 0.6, radius + reach * 0.6);

        var glow = MakePen(Frozen(Color.FromArgb(46, accent.R, accent.G, accent.B)), 10);
        var main = MakePen(Frozen(Color.FromArgb(215, accent.R, accent.G, accent.B)), 4.5);

        for (var i = 0; i < BandCount; i++)
        {
            var angle = i * Tau / BandCount - Math.PI / 2 + _time * 0.06;
            var inner = radius;
            var outer = radius + 3 + _shown[i] * reach;
            var start = new Point(cx + Math.Cos(angle) * inner, cy + Math.Sin(angle) * inner);
            var end = new Point(cx + Math.Cos(angle) * outer, cy + Math.Sin(angle) * outer);
            dc.DrawLine(glow, start, end);
            dc.DrawLine(main, start, end);
        }
    }

    private void DrawWave(DrawingContext dc, double width, double height, Color accent)
    {
        const int points = 96;
        var cy = height * 0.44;
        var amplitude = height * 0.16;

        var average = 0f;
        for (var i = 0; i < BandCount; i++) average += _shown[i];
        average /= BandCount;

        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            for (var i = 0; i < points; i++)
            {
                var position = i / (double)(points - 1) * (BandCount - 1);
                var lower = (int)position;
                var upper = Math.Min(BandCount - 1, lower + 1);
                var value = _shown[lower] * (1 - (position - lower)) + _shown[upper] * (position - lower);
                var x = i / (double)(points - 1) * width;
                var y = cy + (value - average) * 2 * amplitude;
                if (i == 0) context.BeginFigure(new Point(x, y), isFilled: false, isClosed: false);
                else context.LineTo(new Point(x, y), isStroked: true, isSmoothJoin: true);
            }
        }

        geometry.Freeze();
        dc.DrawGeometry(null, MakePen(Frozen(Color.FromArgb(40, accent.R, accent.G, accent.B)), 11), geometry);
        dc.DrawGeometry(null, MakePen(Frozen(Color.FromArgb(210, accent.R, accent.G, accent.B)), 2.5), geometry);
    }

    private void DrawOrbits(DrawingContext dc, double width, double height, Color accent)
    {
        var cx = width / 2;
        var cy = height * 0.48;
        var radius = Math.Min(height * 0.3, width * 0.16);

        var guide = MakePen(Frozen(Color.FromArgb(22, accent.R, accent.G, accent.B)), 1);
        dc.DrawEllipse(null, guide, new Point(cx, cy), radius + 18, radius + 18);
        dc.DrawEllipse(null, guide, new Point(cx, cy), radius + 42, radius + 42);

        var glow = Frozen(Color.FromArgb(36, accent.R, accent.G, accent.B));
        for (var i = 0; i < BandCount; i++)
        {
            var angle = i * Tau / BandCount + _time * (0.22 + 0.05 * (i % 4));
            var orbit = radius + 14 + _shown[i] * 54;
            var x = cx + Math.Cos(angle) * orbit;
            var y = cy + Math.Sin(angle) * orbit;
            var size = 2.2 + _shown[i] * 4.6;
            var alpha = (byte)(70 + _shown[i] * 185);
            var core = Frozen(Color.FromArgb(alpha, accent.R, accent.G, accent.B));

            dc.DrawEllipse(glow, null, new Point(x, y), size * 2.6, size * 2.6);
            dc.DrawEllipse(core, null, new Point(x, y), size, size);
        }
    }

    private Color CurrentAccent()
    {
        var brush = AccentBrush;
        if (brush is SolidColorBrush solid) return solid.Color;
        if (brush is GradientBrush gradient && gradient.GradientStops.Count > 0) return gradient.GradientStops[0].Color;
        return FallbackAccent;
    }

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Pen MakePen(Brush brush, double thickness)
    {
        var pen = new Pen(brush, thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
        };
        pen.Freeze();
        return pen;
    }
}
