namespace VelaMedia.Core.Settings;

/// <summary>Where the compact always-on-top window was last placed, so it reopens in the same spot.</summary>
public sealed record MiniPlayerBounds(double Left, double Top, double Width, double Height);
