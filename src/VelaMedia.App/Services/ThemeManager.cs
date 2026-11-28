using System.Windows;
using System.Windows.Media.Animation;
using Microsoft.Win32;
using VelaMedia.App.Themes;
using VelaMedia.Core.Settings;

namespace VelaMedia.App.Services;

/// <summary>
/// Swaps the palette, accent, layout style and icon set dictionaries at runtime.
/// Everything themed is looked up with DynamicResource.
/// </summary>
public sealed class ThemeManager
{
    private readonly Application _application;
    private bool _animating;

    public ThemeManager(Application application)
    {
        _application = application;
        // Re-resolve "Follow Windows" when the OS switches light/dark or turns on high contrast.
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    /// <summary>Raised after a new appearance is applied so self-drawn controls can refresh.</summary>
    public static event Action? AppearanceChanged;

    /// <summary>The theme the user picked; <see cref="AppTheme.System"/> resolves through <see cref="ResolvedTheme"/>.</summary>
    public AppTheme Current { get; private set; } = AppTheme.Dark;

    /// <summary>The concrete palette on screen.</summary>
    public AppTheme ResolvedTheme { get; private set; } = AppTheme.Dark;

    public AccentColor CurrentAccent { get; private set; } = AccentColor.Pink;

    public AppearanceStyle CurrentStyle { get; private set; } = AppearanceStyle.Aurora;

    public string? CurrentCustomAccent { get; private set; }

    /// <summary>Applies an appearance; themes fade in and out briefly, accent and style swaps stay instant.</summary>
    public void Apply(AppTheme theme, AccentColor accent, AppearanceStyle style, string? customAccent = null, bool animate = false)
    {
        Current = theme;
        CurrentAccent = accent;
        CurrentStyle = style;
        CurrentCustomAccent = AccentColorMath.NormalizeHex(customAccent);

        if (animate && !_animating && _application.Windows.Count > 0)
            FadeThenSwap(Swap);
        else
            Swap();
    }

    private void Swap()
    {
        ResolvedTheme = ThemeCatalog.Resolve(Current);

        var merged = _application.Resources.MergedDictionaries;
        foreach (var marker in new[] { "/Colors.", "/Accents.", "/Style.", "/Icons." })
        {
            var previous = merged.FirstOrDefault(d => IsDictionary(d, marker));
            if (previous is not null) merged.Remove(previous);
        }

        // Later dictionaries win, so accents come after the palette and styles after both.
        merged.Insert(0, new ResourceDictionary { Source = ThemeCatalog.PaletteUri(ResolvedTheme) });
        merged.Insert(1, CreateAccentDictionary());
        merged.Insert(2, new ResourceDictionary { Source = ThemeCatalog.StyleUri(CurrentStyle) });
        merged.Insert(3, new ResourceDictionary { Source = ThemeCatalog.IconsUri(CurrentStyle) });

        AppearanceChanged?.Invoke();
    }

    private ResourceDictionary CreateAccentDictionary()
    {
        if (CurrentAccent == AccentColor.Custom && CurrentCustomAccent is { } hex)
            return CustomAccentDictionary.Create(hex);

        var accent = CurrentAccent == AccentColor.Custom ? AccentColor.Pink : CurrentAccent;
        return new ResourceDictionary { Source = ThemeCatalog.AccentUri(accent) };
    }

    private void FadeThenSwap(Action swap)
    {
        _animating = true;
        var windows = _application.Windows.OfType<Window>().Where(window => window.IsVisible).ToList();
        if (windows.Count == 0)
        {
            swap();
            _animating = false;
            return;
        }

        var fadeOut = new DoubleAnimation(1, 0.72, TimeSpan.FromMilliseconds(80))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn },
        };
        fadeOut.Completed += (_, _) =>
        {
            swap();

            var fadeIn = new DoubleAnimation(0.72, 1, TimeSpan.FromMilliseconds(150))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
            };
            fadeIn.Completed += (_, _) => _animating = false;
            foreach (var window in windows) window.BeginAnimation(UIElement.OpacityProperty, fadeIn);
        };

        foreach (var window in windows) window.BeginAnimation(UIElement.OpacityProperty, fadeOut);
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (Current != AppTheme.System) return;

        _application.Dispatcher.BeginInvoke(() =>
        {
            // Windows light/dark or high-contrast switched while following the system.
            if (ThemeCatalog.Resolve(Current) != ResolvedTheme) Swap();
        });
    }

    private static bool IsDictionary(ResourceDictionary dictionary, string marker) =>
        dictionary.Source?.OriginalString.Contains(marker, StringComparison.OrdinalIgnoreCase) == true;
}
