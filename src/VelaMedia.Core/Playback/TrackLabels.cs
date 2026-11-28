using System.Globalization;
using System.Text.RegularExpressions;

namespace VelaMedia.Core.Playback;

/// <summary>Builds readable track labels when libvlc only knows an id.</summary>
public static partial class TrackLabels
{
    private static readonly Lazy<Dictionary<string, string>> LanguageNames = new(BuildLanguageMap);

    /// <summary>
    /// Prefers libvlc's own name; otherwise composes language and codec (e.g. "English · AAC") and falls back to "Track 2".
    /// </summary>
    public static string Build(string? name, string? language, string? codec, int id)
    {
        if (!string.IsNullOrWhiteSpace(name) && !IsGenericName(name))
            return name.Trim();

        var languageLabel = LanguageName(language);
        var codecLabel = string.IsNullOrWhiteSpace(codec) ? null : codec.Trim().ToUpperInvariant();

        return (languageLabel, codecLabel) switch
        {
            (not null, not null) => $"{languageLabel} · {codecLabel}",
            (not null, null) => languageLabel,
            (null, not null) => $"Track {id} · {codecLabel}",
            _ => $"Track {id}",
        };
    }

    /// <summary>English name for an ISO 639-1/2 code; unknown codes are returned uppercased, blank becomes null.</summary>
    public static string? LanguageName(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        var key = code.Trim().ToLowerInvariant();
        if (LegacyCodes.TryGetValue(key, out var modern)) key = modern;
        return LanguageNames.Value.TryGetValue(key, out var name) ? name : key.ToUpperInvariant();
    }

    // libvlc reports ISO 639-2/B ("fre", "ger", ...); .NET uses the terminology codes ("fra", "deu", ...).
    private static readonly Dictionary<string, string> LegacyCodes = new()
    {
        ["alb"] = "sqi", ["arm"] = "hye", ["baq"] = "eus", ["bur"] = "mya", ["chi"] = "zho",
        ["cze"] = "ces", ["dut"] = "nld", ["fre"] = "fra", ["geo"] = "kat", ["ger"] = "deu",
        ["gre"] = "ell", ["ice"] = "isl", ["mac"] = "mkd", ["mao"] = "mri", ["may"] = "msa",
        ["per"] = "fas", ["rum"] = "ron", ["slo"] = "slk", ["tib"] = "bod", ["wel"] = "cym",
    };

    /// <summary>True for names libvlc invents when a stream has no title or language.</summary>
    public static bool IsGenericName(string name) =>
        GenericNamePattern().IsMatch(name.Trim());

    [GeneratedRegex(@"^(track|audio|stream|subtitle|sub|spu|piste|disque|sous-titre|chapitre)\s*-?\s*\d+$", RegexOptions.IgnoreCase)]
    private static partial Regex GenericNamePattern();

    private static Dictionary<string, string> BuildLanguageMap()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var culture in CultureInfo.GetCultures(CultureTypes.NeutralCultures))
        {
            if (culture.Equals(CultureInfo.InvariantCulture)) continue;
            var name = culture.EnglishName;
            if (string.IsNullOrWhiteSpace(name)) continue;

            map.TryAdd(culture.TwoLetterISOLanguageName, name);
            map.TryAdd(culture.ThreeLetterISOLanguageName, name);
        }
        return map;
    }
}
