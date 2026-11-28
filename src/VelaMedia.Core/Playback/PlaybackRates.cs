using System.Globalization;

namespace VelaMedia.Core.Playback;

public static class PlaybackRates
{
    public const double Normal = 1.0;
    private const double Tolerance = 0.001;

    public static IReadOnlyList<double> Steps { get; } = [0.25, 0.5, 0.75, 1.0, 1.25, 1.5, 1.75, 2.0, 2.5, 3.0];

    public static double Faster(double rate) => Steps.FirstOrDefault(s => s > rate + Tolerance, Steps[^1]);

    public static double Slower(double rate) => Steps.LastOrDefault(s => s < rate - Tolerance, Steps[0]);

    public static bool IsNormal(double rate) => Math.Abs(rate - Normal) < Tolerance;

    public static bool AreEqual(double a, double b) => Math.Abs(a - b) < Tolerance;

    public static string Format(double rate) => rate.ToString("0.##", CultureInfo.InvariantCulture) + "×";
}
