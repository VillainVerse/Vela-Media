using System.Globalization;

namespace VelaMedia.Core.Settings;

/// <summary>An sRGB colour; the app layer turns these into WPF brushes.</summary>
public readonly record struct Rgb(byte R, byte G, byte B)
{
    public string ToHex() => $"#{R:X2}{G:X2}{B:X2}";
}

/// <summary>Normalises the custom accent and derives the shades an accent dictionary needs.</summary>
public static class AccentColorMath
{
    /// <summary>Accepts #RGB and #RRGGBB (with or without the hash); returns #RRGGBB or null.</summary>
    public static string? NormalizeHex(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var text = value.Trim().TrimStart('#');
        if (text.Length == 3) text = string.Concat(text.Select(c => new string(c, 2)));
        if (text.Length != 6 || !text.All(Uri.IsHexDigit)) return null;
        return "#" + text.ToUpperInvariant();
    }

    public static Rgb Parse(string hex)
    {
        var normalized = NormalizeHex(hex) ?? throw new ArgumentException("Not a hex colour.", nameof(hex));
        return new Rgb(
            byte.Parse(normalized.AsSpan(1, 2), NumberStyles.HexNumber),
            byte.Parse(normalized.AsSpan(3, 2), NumberStyles.HexNumber),
            byte.Parse(normalized.AsSpan(5, 2), NumberStyles.HexNumber));
    }

    /// <summary>Moves the colour toward white; <paramref name="amount"/> is 0–1.</summary>
    public static Rgb Lighten(Rgb color, double amount) => Mix(color, new Rgb(255, 255, 255), amount);

    /// <summary>Moves the colour toward black; <paramref name="amount"/> is 0–1.</summary>
    public static Rgb Darken(Rgb color, double amount) => Mix(color, new Rgb(0, 0, 0), amount);

    public static Rgb Mix(Rgb from, Rgb to, double amount)
    {
        var t = Math.Clamp(amount, 0, 1);
        return new Rgb(
            (byte)Math.Round(from.R + (to.R - from.R) * t),
            (byte)Math.Round(from.G + (to.G - from.G) * t),
            (byte)Math.Round(from.B + (to.B - from.B) * t));
    }

    /// <summary>Text colour with enough contrast to sit on the accent fill.</summary>
    public static Rgb OnAccent(Rgb accent)
    {
        // Rec. 709 relative luminance; accents above the threshold take dark text, otherwise white.
        var luminance = (0.2126 * accent.R + 0.7152 * accent.G + 0.0722 * accent.B) / 255;
        return luminance > 0.62 ? new Rgb(0x14, 0x14, 0x16) : new Rgb(255, 255, 255);
    }

    /// <summary>Strips and lowercases a language code; blank becomes null.</summary>
    public static string? NormalizeLanguage(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var text = value.Trim().ToLowerInvariant();
        return text.Length is 2 or 3 && text.All(char.IsLetter) ? text : null;
    }
}
