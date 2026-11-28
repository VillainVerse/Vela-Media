using System.Windows;
using System.Windows.Media;
using VelaMedia.Core.Settings;

namespace VelaMedia.App.Themes;

/// <summary>Builds the same seven resources as a Themes/Accents.*.xaml file from one colour.</summary>
internal static class CustomAccentDictionary
{
    public static ResourceDictionary Create(string hex)
    {
        var accent = AccentColorMath.Parse(hex);
        var hover = AccentColorMath.Lighten(accent, 0.16);
        var light = AccentColorMath.Lighten(accent, 0.18);
        var dark = AccentColorMath.Darken(accent, 0.22);

        var gradient = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
        gradient.GradientStops.Add(new GradientStop(ToColor(light), 0));
        gradient.GradientStops.Add(new GradientStop(ToColor(accent), 0.5));
        gradient.GradientStops.Add(new GradientStop(ToColor(dark), 1));

        var glow = new RadialGradientBrush();
        glow.GradientStops.Add(new GradientStop(ToColor(hover, 0x4D), 0));
        glow.GradientStops.Add(new GradientStop(ToColor(accent, 0x1A), 0.55));
        glow.GradientStops.Add(new GradientStop(ToColor(accent, 0x00), 1));

        return new ResourceDictionary
        {
            ["AccentBrush"] = Solid(accent),
            ["AccentHoverBrush"] = Solid(hover),
            // The visualizer sits on artwork, so it uses the deeper tone rather than the hover highlight.
            ["VisualizerBrush"] = Solid(dark),
            ["OnAccentBrush"] = Solid(AccentColorMath.OnAccent(accent)),
            ["AccentGradientBrush"] = gradient,
            ["AccentSoftBrush"] = Solid(accent, 0x2E),
            ["AccentGlowBrush"] = glow,
        };
    }

    public static Color ToColor(Rgb color, byte alpha = 0xFF) =>
        Color.FromArgb(alpha, color.R, color.G, color.B);

    private static SolidColorBrush Solid(Rgb color, byte alpha = 0xFF)
    {
        var brush = new SolidColorBrush(ToColor(color, alpha));
        brush.Freeze();
        return brush;
    }
}
