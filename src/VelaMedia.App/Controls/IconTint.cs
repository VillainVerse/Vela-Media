using System.Windows;

namespace VelaMedia.App.Controls;

/// <summary>Lets views flag an icon button as "on" (e.g. shuffle active) without needing a derived style.</summary>
public static class IconTint
{
    public static readonly DependencyProperty ActiveProperty = DependencyProperty.RegisterAttached(
        "Active", typeof(bool), typeof(IconTint), new FrameworkPropertyMetadata(false));

    public static bool GetActive(DependencyObject element) => (bool)element.GetValue(ActiveProperty);

    public static void SetActive(DependencyObject element, bool value) => element.SetValue(ActiveProperty, value);
}
