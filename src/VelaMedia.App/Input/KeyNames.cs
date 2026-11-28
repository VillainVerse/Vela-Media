using System.Windows.Input;
using VelaMedia.Core.Input;

namespace VelaMedia.App.Input;

public static class KeyNames
{
    private static readonly Dictionary<Key, string> Friendly = new()
    {
        [Key.OemOpenBrackets] = "[",
        [Key.OemCloseBrackets] = "]",
        [Key.OemPlus] = "=",
        [Key.OemMinus] = "-",
        [Key.OemComma] = ",",
        [Key.OemPeriod] = ".",
        [Key.OemQuestion] = "/",
        [Key.OemSemicolon] = ";",
        [Key.OemQuotes] = "'",
        [Key.OemPipe] = "\\",
        [Key.OemTilde] = "`",
        [Key.Space] = "Space",
        [Key.Enter] = "Enter",
        [Key.Escape] = "Esc",
        [Key.PageUp] = "PageUp",
        [Key.PageDown] = "PageDown",
        [Key.MediaPlayPause] = "Media Play/Pause",
        [Key.MediaStop] = "Media Stop",
        [Key.MediaNextTrack] = "Media Next",
        [Key.MediaPreviousTrack] = "Media Previous",
        [Key.LeftShift] = "Left Shift",
        [Key.RightShift] = "Right Shift",
        [Key.LeftCtrl] = "Left Ctrl",
        [Key.RightCtrl] = "Right Ctrl",
        [Key.LeftAlt] = "Left Alt",
        [Key.RightAlt] = "Right Alt",
    };

    public static string Describe(Key key) =>
        Friendly.TryGetValue(key, out var name) ? name : key.ToString();

    public static string Describe(Shortcut shortcut) =>
        Describe(KeyInterop.KeyFromVirtualKey(shortcut.Key), shortcut.Modifiers);

    public static string Describe(Key key, ModifierKeys modifiers) =>
        Describe(key, ShortcutService.ToShortcutModifiers(modifiers));

    public static string Describe(Key key, ShortcutModifiers modifiers)
    {
        var parts = new List<string>(4);
        if (modifiers.HasFlag(ShortcutModifiers.Control)) parts.Add("Ctrl");
        if (modifiers.HasFlag(ShortcutModifiers.Alt)) parts.Add("Alt");
        if (modifiers.HasFlag(ShortcutModifiers.Shift)) parts.Add("Shift");
        if (modifiers.HasFlag(ShortcutModifiers.Windows)) parts.Add("Win");
        parts.Add(Describe(key));
        return string.Join("+", parts);
    }

    /// <summary>"Toggle play/pause" for <c>TogglePlayPause</c>; single words are handled per case.</summary>
    public static string Describe(PlayerCommand command) => command switch
    {
        PlayerCommand.OpenFile => "Open files",
        PlayerCommand.Stop => "Stop",
        PlayerCommand.Next => "Next item",
        PlayerCommand.Previous => "Previous item",
        PlayerCommand.ToggleMute => "Mute",
        PlayerCommand.ToggleShuffle => "Shuffle",
        PlayerCommand.CycleRepeat => "Repeat",
        PlayerCommand.ToggleQueue => "Queue panel",
        PlayerCommand.ToggleLibrary => "Library panel",
        PlayerCommand.ToggleFullscreen => "Fullscreen",
        PlayerCommand.ExitFullscreen => "Exit fullscreen",
        PlayerCommand.ToggleMiniPlayer => "Mini player",
        PlayerCommand.CycleVisualizer => "Visual effects",
        PlayerCommand.ToggleAudioOnly => "Audio-only view",
        PlayerCommand.VolumeUp => "Volume up",
        PlayerCommand.VolumeDown => "Volume down",
        _ => SeparateWords(command.ToString()),
    };

    private static string SeparateWords(string name)
    {
        var words = new List<string>(4);
        var start = 0;
        for (var i = 1; i < name.Length; i++)
        {
            if (!char.IsUpper(name[i])) continue;
            words.Add(name[start..i]);
            start = i;
        }
        words.Add(name[start..]);
        var text = string.Join(' ', words).ToLowerInvariant();
        return char.ToUpperInvariant(text[0]) + text[1..];
    }
}
