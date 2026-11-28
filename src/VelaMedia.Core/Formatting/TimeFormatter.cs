namespace VelaMedia.Core.Formatting;

public static class TimeFormatter
{
    public static string Format(TimeSpan time)
    {
        if (time < TimeSpan.Zero) time = TimeSpan.Zero;

        return time.TotalHours >= 1
            ? $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}"
            : $"{time.Minutes}:{time.Seconds:00}";
    }

    /// <summary>Signed milliseconds for audio/subtitle sync offsets, e.g. "+150 ms" or "-1200 ms".</summary>
    public static string FormatDelay(TimeSpan delay)
    {
        var ms = (long)Math.Round(delay.TotalMilliseconds);
        return ms switch
        {
            > 0 => $"+{ms} ms",
            < 0 => $"-{-ms} ms",
            _ => "0 ms",
        };
    }
}
