namespace VelaMedia.Core.Settings;

/// <summary>Where the main window was last placed, so it reopens at the same size and spot. Device-independent units.</summary>
public sealed record WindowPlacement(double Left, double Top, double Width, double Height, bool IsMaximized);
