using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using VelaMedia.Core.Settings;

namespace VelaMedia.App.Themes;

/// <summary>The available appearances and everything the UI needs to describe them.</summary>
internal static class ThemeCatalog
{
    public static IReadOnlyList<AppTheme> Themes { get; } = Enum.GetValues<AppTheme>();

    // Custom is not a preset; the appearance dialog gives it a dedicated card and editor.
    public static IReadOnlyList<AccentColor> Accents { get; } =
        [.. Enum.GetValues<AccentColor>().Where(accent => accent != AccentColor.Custom)];

    public static IReadOnlyList<AppearanceStyle> Styles { get; } = Enum.GetValues<AppearanceStyle>();

    public static string DisplayName(AppTheme theme) => theme switch
    {
        AppTheme.Midnight => "Midnight",
        AppTheme.Mocha => "Mocha",
        AppTheme.Moss => "Moss",
        AppTheme.System => "Follow Windows",
        AppTheme.HighContrast => "High contrast",
        _ => theme.ToString(),
    };

    public static string DisplayName(AppearanceStyle style) => style switch
    {
        AppearanceStyle.Classic => "Classic",
        AppearanceStyle.Aurora => "Aurora",
        AppearanceStyle.Neo => "Neo",
        _ => style.ToString(),
    };

    public static string Description(AppearanceStyle style) => style switch
    {
        AppearanceStyle.Classic => "Docked bar, solid icons",
        AppearanceStyle.Aurora => "Floating dock, fine line icons",
        AppearanceStyle.Neo => "Edge-to-edge bar, bold icons",
        _ => string.Empty,
    };

    /// <summary>Turns "Follow Windows" into the palette Windows is currently using.</summary>
    public static AppTheme Resolve(AppTheme theme)
    {
        if (theme != AppTheme.System) return theme;
        if (SystemParameters.HighContrast) return AppTheme.HighContrast;

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int value && value == 0 ? AppTheme.Dark : AppTheme.Light;
        }
        catch (Exception)
        {
            return AppTheme.Dark;
        }
    }

    public static bool IsDark(AppTheme theme) => Resolve(theme) switch
    {
        AppTheme.Midnight or AppTheme.Moss or AppTheme.HighContrast => true,
        AppTheme.Light => false,
        _ => true,
    };

    public static Uri PaletteUri(AppTheme theme) => PackUri($"Themes/Colors.{Resolve(theme)}.xaml");

    public static Uri AccentUri(AccentColor accent) => PackUri($"Themes/Accents.{accent}.xaml");

    public static Uri StyleUri(AppearanceStyle style) => PackUri($"Themes/Style.{style}.xaml");

    public static Uri IconsUri(AppearanceStyle style) => PackUri($"Themes/Icons.{style}.xaml");

    /// <summary>Colors for the little theme card in the appearance dialog.</summary>
    public static ThemePreview Preview(AppTheme theme)
    {
        var palette = new ResourceDictionary { Source = PaletteUri(theme) };
        return new ThemePreview(
            ColorOf(palette, ThemePalette.WindowBackgroundKey),
            ColorOf(palette, ThemePalette.SurfaceKey),
            ColorOf(palette, ThemePalette.TextKey));
    }

    /// <summary>The colour shown for an accent card; the custom accent needs its chosen hex.</summary>
    public static Color AccentPreview(AccentColor accent, string? customAccent = null)
    {
        if (accent == AccentColor.Custom)
        {
            return customAccent is not null
                ? CustomAccentDictionary.ToColor(AccentColorMath.Parse(customAccent))
                : Color.FromRgb(0xC8, 0x3A, 0x9E);
        }

        var palette = new ResourceDictionary { Source = AccentUri(accent) };
        return ColorOf(palette, ThemePalette.AccentKey);
    }

    private static Color ColorOf(ResourceDictionary dictionary, string key) =>
        dictionary[key] is SolidColorBrush brush ? brush.Color : Colors.Gray;

    private static Uri PackUri(string path) =>
        new($"pack://application:,,,/{typeof(ThemeCatalog).Assembly.GetName().Name};component/{path}");
}

internal readonly record struct ThemePreview(Color Background, Color Surface, Color Text);
