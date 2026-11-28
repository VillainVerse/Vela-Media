using System.Windows;
using System.Windows.Media;
using VelaMedia.App.Services;

namespace VelaMedia.App.Controls;

/// <summary>
/// Draws a named icon. The geometry lives in the active Icons.*.xaml dictionary, so switching
/// appearance swaps the whole icon set without touching the views.
/// </summary>
public sealed class IconShape : FrameworkElement
{
    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(
        nameof(Icon), typeof(string), typeof(IconShape),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnVisualChanged));

    public static readonly DependencyProperty ForegroundProperty = DependencyProperty.Register(
        nameof(Foreground), typeof(Brush), typeof(IconShape),
        new FrameworkPropertyMetadata(null,
            FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.Inherits,
            OnVisualChanged));

    private Geometry? _fill;
    private Geometry? _stroke;
    private bool _subscribed;

    public IconShape()
    {
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    public string? Icon
    {
        get => (string?)GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public Brush? Foreground
    {
        get => (Brush?)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    private static void OnVisualChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((IconShape)d).RefreshGeometry();

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (!_subscribed)
        {
            ThemeManager.AppearanceChanged += RefreshGeometry;
            _subscribed = true;
        }
        RefreshGeometry();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (!_subscribed) return;
        ThemeManager.AppearanceChanged -= RefreshGeometry;
        _subscribed = false;
    }

    private void RefreshGeometry()
    {
        var name = Icon;
        _fill = string.IsNullOrEmpty(name) ? null : TryFindResource($"Icon.{name}.Fill") as Geometry;
        _stroke = _fill is null && !string.IsNullOrEmpty(name)
            ? TryFindResource($"Icon.{name}.Stroke") as Geometry
            : null;
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        // Usages set an explicit size; the fallback keeps layout sane in the designer.
        return new Size(double.IsNaN(Width) ? 16 : Width, double.IsNaN(Height) ? 16 : Height);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var geometry = _fill ?? _stroke;
        if (geometry is null || ActualWidth <= 0 || ActualHeight <= 0) return;

        var brush = Foreground
                    ?? TryFindResource("TextBrush") as Brush
                    ?? Brushes.White;

        // Icons are authored on a 24x24 grid.
        var scale = Math.Min(ActualWidth / 24.0, ActualHeight / 24.0);
        dc.PushTransform(new TranslateTransform((ActualWidth - 24 * scale) / 2, (ActualHeight - 24 * scale) / 2));
        dc.PushTransform(new ScaleTransform(scale, scale));

        if (_fill is not null)
        {
            dc.DrawGeometry(brush, null, _fill);
        }
        else
        {
            var thickness = TryFindResource("IconStrokeThickness") is double weight ? weight : 1.8;
            var pen = new Pen(brush, thickness)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round,
            };
            dc.DrawGeometry(null, pen, geometry);
        }

        dc.Pop();
        dc.Pop();
    }
}
