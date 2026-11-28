namespace VelaMedia.Core.Input;

/// <summary>
/// Every key bound out of the box, as virtual-key codes so Core stays free of WPF.
/// The first entry of each command is its primary binding: the one the settings UI shows and replaces.
/// </summary>
public static class DefaultShortcuts
{
    private const int KeyO = 0x4F;
    private const int KeySpace = 0x20;
    private const int KeyMediaPlayPause = 0xB3;
    private const int KeyMediaStop = 0xB2;
    private const int KeyRight = 0x27;
    private const int KeyLeft = 0x25;
    private const int KeyUp = 0x26;
    private const int KeyDown = 0x28;
    private const int KeyM = 0x4D;
    private const int KeyF = 0x46;
    private const int KeyF11 = 0x7A;
    private const int KeyEnter = 0x0D;
    private const int KeyEscape = 0x1B;
    private const int KeyN = 0x4E;
    private const int KeyPageDown = 0x22;
    private const int KeyMediaNext = 0xB0;
    private const int KeyP = 0x50;
    private const int KeyPageUp = 0x21;
    private const int KeyMediaPrevious = 0xB1;
    private const int KeyS = 0x53;
    private const int KeyL = 0x4C;
    private const int KeyQ = 0x51;
    private const int KeyB = 0x42;
    private const int KeyV = 0x56;
    private const int KeyOemOpenBrackets = 0xDB;
    private const int KeyOemCloseBrackets = 0xDD;
    private const int KeyOemPlus = 0xBB;
    private const int KeyK = 0x4B;
    private const int KeyJ = 0x4A;
    private const int KeyH = 0x48;
    private const int KeyG = 0x47;
    private const int KeyZ = 0x5A;
    private const int KeyE = 0x45;
    private const int KeyA = 0x41;

    public static IReadOnlyList<Shortcut> All { get; } =
    [
        new(PlayerCommand.OpenFile, KeyO, ShortcutModifiers.Control),
        new(PlayerCommand.TogglePlayPause, KeySpace, ShortcutModifiers.None),
        new(PlayerCommand.TogglePlayPause, KeyMediaPlayPause, ShortcutModifiers.None),
        new(PlayerCommand.Stop, KeyMediaStop, ShortcutModifiers.None),
        new(PlayerCommand.SeekForward, KeyRight, ShortcutModifiers.None),
        new(PlayerCommand.SeekBackward, KeyLeft, ShortcutModifiers.None),
        new(PlayerCommand.SeekForwardLarge, KeyRight, ShortcutModifiers.Control),
        new(PlayerCommand.SeekBackwardLarge, KeyLeft, ShortcutModifiers.Control),
        new(PlayerCommand.VolumeUp, KeyUp, ShortcutModifiers.None),
        new(PlayerCommand.VolumeDown, KeyDown, ShortcutModifiers.None),
        new(PlayerCommand.ToggleMute, KeyM, ShortcutModifiers.None),
        new(PlayerCommand.ToggleFullscreen, KeyF, ShortcutModifiers.None),
        new(PlayerCommand.ToggleFullscreen, KeyF11, ShortcutModifiers.None),
        new(PlayerCommand.ToggleFullscreen, KeyEnter, ShortcutModifiers.Alt),
        new(PlayerCommand.ExitFullscreen, KeyEscape, ShortcutModifiers.None),
        new(PlayerCommand.Next, KeyN, ShortcutModifiers.None),
        new(PlayerCommand.Next, KeyPageDown, ShortcutModifiers.None),
        new(PlayerCommand.Next, KeyMediaNext, ShortcutModifiers.None),
        new(PlayerCommand.Previous, KeyP, ShortcutModifiers.None),
        new(PlayerCommand.Previous, KeyPageUp, ShortcutModifiers.None),
        new(PlayerCommand.Previous, KeyMediaPrevious, ShortcutModifiers.None),
        new(PlayerCommand.ToggleShuffle, KeyS, ShortcutModifiers.None),
        new(PlayerCommand.CycleRepeat, KeyL, ShortcutModifiers.None),
        new(PlayerCommand.ToggleQueue, KeyQ, ShortcutModifiers.None),
        new(PlayerCommand.CycleAudioTrack, KeyB, ShortcutModifiers.None),
        new(PlayerCommand.CycleSubtitleTrack, KeyV, ShortcutModifiers.None),
        new(PlayerCommand.SpeedUp, KeyOemCloseBrackets, ShortcutModifiers.None),
        new(PlayerCommand.SpeedDown, KeyOemOpenBrackets, ShortcutModifiers.None),
        new(PlayerCommand.ResetSpeed, KeyOemPlus, ShortcutModifiers.None),
        new(PlayerCommand.AudioDelayUp, KeyK, ShortcutModifiers.None),
        new(PlayerCommand.AudioDelayDown, KeyJ, ShortcutModifiers.None),
        new(PlayerCommand.SubtitleDelayUp, KeyH, ShortcutModifiers.None),
        new(PlayerCommand.SubtitleDelayDown, KeyG, ShortcutModifiers.None),
        new(PlayerCommand.TakeScreenshot, KeyZ, ShortcutModifiers.Control),
        new(PlayerCommand.ToggleMiniPlayer, KeyZ, ShortcutModifiers.Control | ShortcutModifiers.Shift),
        new(PlayerCommand.ToggleLibrary, KeyL, ShortcutModifiers.Control),
        new(PlayerCommand.CycleVisualizer, KeyE, ShortcutModifiers.None),
        new(PlayerCommand.ToggleAudioOnly, KeyA, ShortcutModifiers.None),
    ];

    /// <summary>Commands that have a key out of the box, in the order the shortcuts dialog lists them.</summary>
    public static IReadOnlyList<PlayerCommand> Commands { get; } =
        [.. All.Select(s => s.Command).Distinct()];

    public static IEnumerable<Shortcut> For(PlayerCommand command) => All.Where(s => s.Command == command);
}
