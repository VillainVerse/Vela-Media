using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VelaMedia.App.Input;
using VelaMedia.Core.Input;

namespace VelaMedia.App;

public partial class ShortcutsWindow : Window
{
    private readonly ShortcutService _shortcuts;
    private readonly Action _persist;
    private readonly ObservableCollection<ShortcutRow> _rows;

    public ShortcutsWindow(ShortcutService shortcuts, Action persist, bool darkTitleBar)
    {
        InitializeComponent();
        _shortcuts = shortcuts;
        _persist = persist;
        _rows = [.. DefaultShortcuts.Commands.Select(c => new ShortcutRow(this, shortcuts, c))];
        ShortcutItems.ItemsSource = _rows;
        SourceInitialized += (_, _) => Interop.TitleBarTheme.Apply(this, darkTitleBar);
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        var row = _rows.FirstOrDefault(r => r.IsCapturing);
        if (row is null) return;

        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (IsModifier(key)) return;

        if (key == Key.Escape)
        {
            CancelCapture();
            return;
        }

        var modifiers = ShortcutService.ToShortcutModifiers(Keyboard.Modifiers);
        row.Pending = new Shortcut(row.Command, KeyInterop.VirtualKeyFromKey(key), modifiers);
        row.PendingText = KeyNames.Describe(key, modifiers);
        row.NotifyDisplayChanged();
        ApplyButton.IsEnabled = true;
    }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        var row = _rows.FirstOrDefault(r => r.Pending is not null);
        if (row?.Pending is not { } shortcut) return;

        var displaced = _shortcuts.CommandFor(shortcut);
        if (displaced is { } other && other != row.Command)
        {
            SetStatus($"{KeyNames.Describe(shortcut)} is already used for \"{KeyNames.Describe(other)}\". Pick another key.");
            return;
        }

        _shortcuts.Assign(shortcut);
        row.Refresh();
        SetStatus(null);
        ApplyButton.IsEnabled = false;
        _persist();
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        _shortcuts.Reset();
        foreach (var row in _rows) row.Refresh();
        SetStatus(null);
        ApplyButton.IsEnabled = false;
        _persist();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void CancelCapture()
    {
        foreach (var row in _rows) row.Refresh();
        ApplyButton.IsEnabled = false;
        SetStatus(null);
    }

    private void SetStatus(string? text)
    {
        StatusText.Text = text ?? "";
        StatusText.Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private static bool IsModifier(Key key) => key is
        Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or
        Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin;

    private sealed partial class ShortcutRow(ShortcutsWindow owner, ShortcutService shortcuts, PlayerCommand command) : ObservableObject
    {
        public PlayerCommand Command { get; } = command;
        public string Label { get; } = KeyNames.Describe(command);
        public string Display => PendingText ?? DescribeCurrent();

        [ObservableProperty]
        public partial bool IsCapturing { get; set; }

        [ObservableProperty]
        public partial Shortcut? Pending { get; set; }

        [ObservableProperty]
        public partial string? PendingText { get; set; }

        [RelayCommand]
        private void Change()
        {
            owner.CancelCapture();
            IsCapturing = true;
            owner.SetStatus($"Press the new key for \"{Label}\".");
            owner.ApplyButton.IsEnabled = false;
        }

        public void NotifyDisplayChanged() => OnPropertyChanged(nameof(Display));

        public void Refresh()
        {
            IsCapturing = false;
            PendingText = null;
            OnPropertyChanged(nameof(Display));
        }

        private string DescribeCurrent()
        {
            if (shortcuts.GestureFor(Command) is not { } shortcut) return "Not set";
            return KeyNames.Describe(shortcut);
        }
    }
}
