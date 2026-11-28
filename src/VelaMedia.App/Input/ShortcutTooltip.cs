using System.Windows;
using System.Windows.Automation;
using VelaMedia.Core.Input;

namespace VelaMedia.App.Input;

/// <summary>Keeps a control's tooltip in sync with the key currently bound to a command.</summary>
public static class ShortcutTooltip
{
    private static readonly List<WeakReference<FrameworkElement>> Tracked = [];
    private static bool _subscribed;

    public static readonly DependencyProperty LabelProperty = DependencyProperty.RegisterAttached(
        "Label", typeof(string), typeof(ShortcutTooltip), new PropertyMetadata(null, OnChanged));

    public static readonly DependencyProperty CommandProperty = DependencyProperty.RegisterAttached(
        "Command", typeof(PlayerCommand?), typeof(ShortcutTooltip), new PropertyMetadata(null, OnChanged));

    public static readonly DependencyProperty AlternateCommandProperty = DependencyProperty.RegisterAttached(
        "AlternateCommand", typeof(PlayerCommand?), typeof(ShortcutTooltip), new PropertyMetadata(null, OnChanged));

    public static string? GetLabel(DependencyObject element) => (string?)element.GetValue(LabelProperty);

    public static void SetLabel(DependencyObject element, string? value) => element.SetValue(LabelProperty, value);

    public static PlayerCommand? GetCommand(DependencyObject element) => (PlayerCommand?)element.GetValue(CommandProperty);

    public static void SetCommand(DependencyObject element, PlayerCommand? value) => element.SetValue(CommandProperty, value);

    public static PlayerCommand? GetAlternateCommand(DependencyObject element) =>
        (PlayerCommand?)element.GetValue(AlternateCommandProperty);

    public static void SetAlternateCommand(DependencyObject element, PlayerCommand? value) =>
        element.SetValue(AlternateCommandProperty, value);

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element) return;
        Track(element);
        Subscribe();
        Refresh(element);
    }

    private static void Subscribe()
    {
        if (_subscribed || ShortcutService.Current is not { } shortcuts) return;
        shortcuts.Changed += OnShortcutsChanged;
        _subscribed = true;
    }

    private static void OnShortcutsChanged(object? sender, EventArgs e)
    {
        for (var i = Tracked.Count - 1; i >= 0; i--)
        {
            if (Tracked[i].TryGetTarget(out var element)) Refresh(element);
            else Tracked.RemoveAt(i);
        }
    }

    private static void Track(FrameworkElement element)
    {
        foreach (var reference in Tracked)
        {
            if (reference.TryGetTarget(out var target) && ReferenceEquals(target, element)) return;
        }

        Tracked.Add(new WeakReference<FrameworkElement>(element));
        element.Loaded += OnLoaded;
        element.Unloaded += OnUnloaded;
    }

    private static void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element) Refresh(element);
    }

    private static void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement element) return;
        element.Loaded -= OnLoaded;
        element.Unloaded -= OnUnloaded;
        Tracked.RemoveAll(reference => reference.TryGetTarget(out var target) && ReferenceEquals(target, element));
    }

    private static void Refresh(FrameworkElement element)
    {
        var label = GetLabel(element);
        if (label is null) return;

        var shortcuts = ShortcutService.Current;
        var gestures = new List<string>(2);
        AddGesture(shortcuts, GetCommand(element), gestures);
        AddGesture(shortcuts, GetAlternateCommand(element), gestures);

        element.ToolTip = gestures.Count == 0 ? label : $"{label} ({string.Join(" / ", gestures)})";
        // Icon-only buttons have no text, so the label doubles as their screen-reader and automation name.
        AutomationProperties.SetName(element, label);
    }

    private static void AddGesture(ShortcutService? shortcuts, PlayerCommand? command, List<string> gestures)
    {
        if (command is { } value && shortcuts?.GestureFor(value) is { } shortcut)
            gestures.Add(KeyNames.Describe(shortcut));
    }
}
