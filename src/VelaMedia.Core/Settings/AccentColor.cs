namespace VelaMedia.Core.Settings;

public enum AccentColor
{
    Pink,
    Blue,
    Violet,
    Teal,
    Amber,
    Rose,

    /// <summary>Uses <see cref="AppSettings.CustomAccent"/> instead of a built-in accent dictionary.</summary>
    Custom,
}
