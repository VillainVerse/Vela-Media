namespace VelaMedia.Core.Input;

/// <summary>A user override of the key bound to a command. <see cref="Key"/> is a WPF virtual-key code.</summary>
public sealed record Shortcut(PlayerCommand Command, int Key, ShortcutModifiers Modifiers);

[Flags]
public enum ShortcutModifiers
{
    None = 0,
    Alt = 1,
    Control = 2,
    Shift = 4,
    Windows = 8,
}
