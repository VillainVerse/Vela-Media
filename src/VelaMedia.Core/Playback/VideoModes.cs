namespace VelaMedia.Core.Playback;

/// <summary>Deinterlacing for interlaced sources; Auto lets libvlc decide per stream.</summary>
public enum VideoDeinterlace
{
    Off,
    Auto,
    Blend,
    Linear,
    Yadif,
}

/// <summary>The video adjustments offered in the tracks menu, plus cycling for keyboard commands.</summary>
public static class VideoModes
{
    /// <summary>Null means the source's own aspect ratio.</summary>
    public static IReadOnlyList<string?> AspectRatios { get; } = [null, "16:9", "4:3", "1:1", "2.35:1"];

    /// <summary>Zero means fit the window.</summary>
    public static IReadOnlyList<double> ZoomSteps { get; } = [0, 1.25, 1.5, 2.0];

    public static IReadOnlyList<int> RotationSteps { get; } = [0, 90, 180, 270];

    public static IReadOnlyList<VideoDeinterlace> DeinterlaceModes { get; } = Enum.GetValues<VideoDeinterlace>();

    public static string AspectLabel(string? ratio) => ratio ?? "Auto";

    public static string ZoomLabel(double zoom) => zoom <= 0 ? "Fit" : $"{zoom * 100:0}%";

    public static string RotationLabel(int degrees) => degrees == 0 ? "None" : $"{degrees}°";

    public static string DeinterlaceLabel(VideoDeinterlace mode) => mode switch
    {
        VideoDeinterlace.Auto => "Auto",
        VideoDeinterlace.Off => "Off",
        VideoDeinterlace.Blend => "Blend",
        VideoDeinterlace.Linear => "Linear",
        VideoDeinterlace.Yadif => "Yadif",
        _ => mode.ToString(),
    };
}
