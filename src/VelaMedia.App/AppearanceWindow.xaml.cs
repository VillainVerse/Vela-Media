using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using VelaMedia.App.Interop;
using VelaMedia.App.Themes;
using VelaMedia.App.ViewModels;
using VelaMedia.Core.Settings;

namespace VelaMedia.App;

public partial class AppearanceWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly AppearanceState _state;
    private bool _syncingSliders = true;

    public AppearanceWindow(MainViewModel viewModel)
    {
        _viewModel = viewModel;
        _state = new AppearanceState(viewModel.Theme, viewModel.Accent, viewModel.CustomAccent);
        InitializeComponent();
        DataContext = _state;
        ClassicCard.IsChecked = viewModel.Style == AppearanceStyle.Classic;
        AuroraCard.IsChecked = viewModel.Style == AppearanceStyle.Aurora;
        NeoCard.IsChecked = viewModel.Style == AppearanceStyle.Neo;
        // Sliders coerce their value once they are first laid out; seed them afterwards so that
        // coercion cannot overwrite the stored custom colour.
        Loaded += (_, _) =>
        {
            SeedSliders();
            _syncingSliders = false;
        };
        // WindowStartupLocation runs after Loaded, so clamp only once the window has been placed.
        ContentRendered += (_, _) => ClampToWorkArea();
        SourceInitialized += (_, _) => TitleBarTheme.Apply(this, ThemeCatalog.IsDark(viewModel.Theme));

        foreach (var slider in new[] { HueSlider, SatSlider, LightSlider })
        {
            slider.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler(Slider_DragCompleted));
            slider.AddHandler(PreviewMouseLeftButtonUpEvent, new MouseButtonEventHandler(Slider_MouseUp), handledEventsToo: true);
            slider.AddHandler(Keyboard.KeyUpEvent, new KeyEventHandler(Slider_KeyUp), handledEventsToo: true);
        }
    }

    protected override void OnDeactivated(EventArgs e)
    {
        // Covers programmatic changes (accessibility tools, automation) that never raise a drag or click.
        CommitCustomAccent();
        base.OnDeactivated(e);
    }

    private void ClampToWorkArea()
    {
        // CenterOwner can push the tall dialog past the taskbar on small or scaled screens.
        var area = SystemParameters.WorkArea;
        if (Top + ActualHeight > area.Bottom) Top = Math.Max(area.Top, area.Bottom - ActualHeight);
        if (Left + ActualWidth > area.Right) Left = Math.Max(area.Left, area.Right - ActualWidth);
    }

    private void Theme_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not AppTheme theme) return;

        _viewModel.Theme = theme;
        _viewModel.SaveSettings();
        _state.SelectTheme(theme);
        // The main window already re-themes every open window's title bar; keep this one in sync too.
        TitleBarTheme.Apply(this, ThemeCatalog.IsDark(theme));
    }

    private void Style_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not AppearanceStyle style || _viewModel.Style == style) return;

        _viewModel.Style = style;
        _viewModel.SaveSettings();
    }

    private void Accent_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not AccentColor accent) return;

        if (accent == AccentColor.Custom)
        {
            _viewModel.CustomAccent = _state.CustomAccentHex;
            _viewModel.Accent = AccentColor.Custom;
        }
        else
        {
            _viewModel.Accent = accent;
        }

        _viewModel.SaveSettings();
        _state.SelectAccent(accent, _state.CustomAccentHex);
    }

    private void SeedSliders()
    {
        var (hue, saturation, lightness) = ToHsl(_state.CustomAccentColor);
        HueSlider.Value = Math.Clamp(hue, HueSlider.Minimum, HueSlider.Maximum);
        SatSlider.Value = Math.Clamp(saturation, SatSlider.Minimum, SatSlider.Maximum);
        LightSlider.Value = Math.Clamp(lightness, LightSlider.Minimum, LightSlider.Maximum);
        UpdateTracks();
    }

    private void ColorSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_syncingSliders || _state is null) return;

        var color = HslToColor(HueSlider.Value, SatSlider.Value, LightSlider.Value);
        _state.SetCustomAccent($"#{color.R:X2}{color.G:X2}{color.B:X2}");
        UpdateTracks();
    }

    private void Slider_DragCompleted(object? sender, DragCompletedEventArgs e) => CommitCustomAccent();

    private void Slider_MouseUp(object sender, MouseButtonEventArgs e) => CommitCustomAccent();

    private void Slider_KeyUp(object sender, KeyEventArgs e) => CommitCustomAccent();

    private void CommitCustomAccent()
    {
        // Applying the whole palette per slider tick is expensive; commit once the user lets go.
        if (_viewModel.Accent != AccentColor.Custom) return;

        _viewModel.CustomAccent = _state.CustomAccentHex;
        _viewModel.SaveSettings();
    }

    private void UpdateTracks()
    {
        var hue = HueSlider.Value;
        var saturation = SatSlider.Value;
        var lightness = LightSlider.Value;
        SatSlider.Background = Gradient(
            HslToColor(hue, 0, lightness),
            HslToColor(hue, 100, lightness));
        LightSlider.Background = Gradient(
            HslToColor(hue, saturation, 6),
            HslToColor(hue, saturation, 50),
            HslToColor(hue, saturation, 94));
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private static LinearGradientBrush Gradient(params Color[] colors)
    {
        var brush = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
        for (var i = 0; i < colors.Length; i++)
            brush.GradientStops.Add(new GradientStop(colors[i], colors.Length == 1 ? 0 : (double)i / (colors.Length - 1)));
        brush.Freeze();
        return brush;
    }

    private static Color HslToColor(double hue, double saturation, double lightness)
    {
        hue = ((hue % 360) + 360) % 360;
        var s = Math.Clamp(saturation, 0, 100) / 100;
        var l = Math.Clamp(lightness, 0, 100) / 100;

        var c = (1 - Math.Abs(2 * l - 1)) * s;
        var x = c * (1 - Math.Abs(hue / 60 % 2 - 1));
        var m = l - c / 2;
        var (r, g, b) = hue switch
        {
            < 60 => (c, x, 0.0),
            < 120 => (x, c, 0.0),
            < 180 => (0.0, c, x),
            < 240 => (0.0, x, c),
            < 300 => (x, 0.0, c),
            _ => (c, 0.0, x),
        };

        return Color.FromRgb(ToByte(r + m), ToByte(g + m), ToByte(b + m));
    }

    private static (double Hue, double Saturation, double Lightness) ToHsl(Color color)
    {
        var r = color.R / 255.0;
        var g = color.G / 255.0;
        var b = color.B / 255.0;
        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var lightness = (max + min) / 2;

        if (max - min < 1e-6) return (0, 0, lightness * 100);

        var delta = max - min;
        var saturation = lightness > 0.5 ? delta / (2 - max - min) : delta / (max + min);
        var hue = max == r
            ? ((g - b) / delta + (g < b ? 6 : 0)) * 60
            : max == g
                ? ((b - r) / delta + 2) * 60
                : ((r - g) / delta + 4) * 60;

        return (hue, saturation * 100, lightness * 100);
    }

    private static byte ToByte(double value) => (byte)Math.Round(Math.Clamp(value, 0, 1) * 255);
}

/// <summary>Live selection state for the appearance cards.</summary>
public sealed class AppearanceState : ObservableObject
{
    private SolidColorBrush _accentPreview;
    private SolidColorBrush _customAccentBrush;
    private string _customAccentHex;
    private bool _isCustomSelected;

    public AppearanceState(AppTheme theme, AccentColor accent, string? customAccent)
    {
        Themes = [.. ThemeCatalog.Themes.Select(t => new ThemeOption(t) { IsSelected = t == theme })];
        Accents = [.. ThemeCatalog.Accents.Select(a => new AccentOption(a) { IsSelected = a == accent })];

        var normalized = customAccent is null ? null : AccentColorMath.NormalizeHex(customAccent);
        _customAccentHex = normalized ?? "#C83A9E";
        CustomAccentColor = CustomAccentDictionary.ToColor(AccentColorMath.Parse(_customAccentHex));
        _customAccentBrush = Frozen(CustomAccentColor);
        _isCustomSelected = accent == AccentColor.Custom;
        _accentPreview = _isCustomSelected ? _customAccentBrush : Frozen(ThemeCatalog.AccentPreview(accent, _customAccentHex));
    }

    public IReadOnlyList<ThemeOption> Themes { get; }
    public IReadOnlyList<AccentOption> Accents { get; }

    public Color CustomAccentColor { get; private set; }

    public string CustomAccentHex => _customAccentHex;

    public SolidColorBrush CustomAccentBrush
    {
        get => _customAccentBrush;
        private set => SetProperty(ref _customAccentBrush, value);
    }

    public bool IsCustomSelected
    {
        get => _isCustomSelected;
        private set => SetProperty(ref _isCustomSelected, value);
    }

    public SolidColorBrush AccentPreview
    {
        get => _accentPreview;
        private set => SetProperty(ref _accentPreview, value);
    }

    public void SelectTheme(AppTheme theme)
    {
        foreach (var option in Themes) option.IsSelected = option.Theme == theme;
    }

    public void SelectAccent(AccentColor accent, string? customAccent = null)
    {
        if (customAccent is not null) SetCustomAccent(customAccent);

        foreach (var option in Accents) option.IsSelected = option.Accent == accent;
        IsCustomSelected = accent == AccentColor.Custom;
        AccentPreview = IsCustomSelected ? CustomAccentBrush : Frozen(ThemeCatalog.AccentPreview(accent, _customAccentHex));
    }

    public void SetCustomAccent(string hex)
    {
        if (!SetProperty(ref _customAccentHex, hex, nameof(CustomAccentHex))) return;

        CustomAccentColor = CustomAccentDictionary.ToColor(AccentColorMath.Parse(hex));
        CustomAccentBrush = Frozen(CustomAccentColor);
        if (IsCustomSelected) AccentPreview = CustomAccentBrush;
    }

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}

public sealed partial class ThemeOption : ObservableObject
{
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    public ThemeOption(AppTheme theme)
    {
        Theme = theme;
        Name = ThemeCatalog.DisplayName(theme);
        var preview = ThemeCatalog.Preview(theme);
        Background = Frozen(preview.Background);
        Surface = Frozen(preview.Surface);
        Gradient = MakeGradient(preview.Background);
    }

    public AppTheme Theme { get; }
    public string Name { get; }
    public SolidColorBrush Background { get; }
    public SolidColorBrush Surface { get; }
    public LinearGradientBrush Gradient { get; }

    private static LinearGradientBrush MakeGradient(Color color)
    {
        var brush = new LinearGradientBrush(Blend(color, Colors.White, 0.12), Blend(color, Colors.Black, 0.14), 90);
        brush.Freeze();
        return brush;
    }

    private static Color Blend(Color from, Color to, double amount) => Color.FromArgb(255,
        (byte)(from.R + (to.R - from.R) * amount),
        (byte)(from.G + (to.G - from.G) * amount),
        (byte)(from.B + (to.B - from.B) * amount));

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}

public sealed partial class AccentOption : ObservableObject
{
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    public AccentOption(AccentColor accent)
    {
        Accent = accent;
        Name = accent.ToString();
        var brush = new SolidColorBrush(ThemeCatalog.AccentPreview(accent));
        brush.Freeze();
        Brush = brush;
    }

    public AccentColor Accent { get; }
    public string Name { get; }
    public SolidColorBrush Brush { get; }
}
