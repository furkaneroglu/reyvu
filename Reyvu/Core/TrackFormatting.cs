namespace Reyvu.Core;

public sealed record TrackChoice(int Id, string Label, bool IsDisabled = false);

public sealed record RawTrackInfo(int Id, string? Name, string? Language = null, string? Description = null);

public static class TrackFormatting
{
    static readonly Dictionary<string, string> LanguageNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["tr"] = "Türkçe",
        ["tur"] = "Türkçe",
        ["turkish"] = "Türkçe",
        ["en"] = "İngilizce",
        ["eng"] = "İngilizce",
        ["english"] = "İngilizce",
        ["de"] = "Almanca",
        ["deu"] = "Almanca",
        ["ger"] = "Almanca",
        ["german"] = "Almanca",
        ["fr"] = "Fransızca",
        ["fra"] = "Fransızca",
        ["fre"] = "Fransızca",
        ["french"] = "Fransızca",
        ["es"] = "İspanyolca",
        ["spa"] = "İspanyolca",
        ["spanish"] = "İspanyolca",
        ["it"] = "İtalyanca",
        ["ita"] = "İtalyanca",
        ["italian"] = "İtalyanca",
        ["ru"] = "Rusça",
        ["rus"] = "Rusça",
        ["russian"] = "Rusça",
        ["ar"] = "Arapça",
        ["ara"] = "Arapça",
        ["arabic"] = "Arapça",
        ["ja"] = "Japonca",
        ["jpn"] = "Japonca",
        ["japanese"] = "Japonca",
        ["ko"] = "Korece",
        ["kor"] = "Korece",
        ["korean"] = "Korece",
        ["pt"] = "Portekizce",
        ["por"] = "Portekizce",
        ["portuguese"] = "Portekizce",
        ["nl"] = "Felemenkçe",
        ["nld"] = "Felemenkçe",
        ["dut"] = "Felemenkçe",
        ["pl"] = "Lehçe",
        ["pol"] = "Lehçe",
        ["el"] = "Yunanca",
        ["ell"] = "Yunanca",
        ["gre"] = "Yunanca",
        ["az"] = "Azerice",
        ["aze"] = "Azerice",
        ["und"] = "Bilinmeyen"
    };

    public static List<TrackChoice> BuildAudioTracks(IEnumerable<RawTrackInfo> rawTracks)
    {
        var result = new List<TrackChoice>();
        var seenIds = new HashSet<int>();
        int index = 0;

        foreach (var raw in rawTracks)
        {
            if (raw.Id < 0 || !seenIds.Add(raw.Id)) continue;
            index++;
            var label = FormatTrackLabel(raw, $"Ses {index}");
            result.Add(new TrackChoice(raw.Id, label));
        }

        return Disambiguate(result);
    }

    public static List<TrackChoice> BuildSubtitleTracks(IEnumerable<RawTrackInfo> rawTracks)
    {
        var result = new List<TrackChoice>
        {
            new(-1, "Kapalı", IsDisabled: true)
        };
        var seenIds = new HashSet<int> { -1 };
        int index = 0;

        foreach (var raw in rawTracks)
        {
            if (raw.Id < 0 || IsDisableName(raw.Name) || !seenIds.Add(raw.Id)) continue;
            index++;
            var label = FormatTrackLabel(raw, $"Altyazı {index}");
            result.Add(new TrackChoice(raw.Id, label));
        }

        return Disambiguate(result);
    }

    public static string NormalizeLanguage(string? codeOrName)
    {
        if (string.IsNullOrWhiteSpace(codeOrName)) return "";
        var trimmed = codeOrName.Trim();
        string clean = trimmed;
        if (clean.Length >= 2 && ((clean[0] == '[' && clean[^1] == ']') || (clean[0] == '(' && clean[^1] == ')')))
            clean = clean[1..^1].Trim();
        if (LanguageNames.TryGetValue(clean, out var localized))
            return localized;
        int dash = clean.IndexOfAny(['-', '_']);
        if (dash > 0 && LanguageNames.TryGetValue(clean[..dash], out var baseLocalized))
            return baseLocalized;
        return trimmed;
    }

    static bool IsDisableName(string? name) =>
        !string.IsNullOrWhiteSpace(name) &&
        (name.Equals("Disable", StringComparison.OrdinalIgnoreCase)
         || name.Equals("Kapalı", StringComparison.OrdinalIgnoreCase)
         || name.Equals("Devre dışı", StringComparison.OrdinalIgnoreCase)
         || name.Equals("Off", StringComparison.OrdinalIgnoreCase));

    static string FormatTrackLabel(RawTrackInfo raw, string fallback)
    {
        var lang = NormalizeLanguage(raw.Language);
        var desc = (raw.Description ?? "").Trim();
        var name = CleanVlcName(raw.Name);

        if (lang.Length > 0 && desc.Length > 0)
        {
            var normalizedDesc = NormalizeLanguage(desc);
            if (normalizedDesc.Equals(lang, StringComparison.OrdinalIgnoreCase))
                return lang;
            if (!desc.Contains(lang, StringComparison.OrdinalIgnoreCase))
                return $"{lang} · {desc}";
            return desc;
        }
        if (desc.Length > 0)
            return NormalizeLanguage(desc);
        if (lang.Length > 0)
        {
            if (name.Length > 0 && !name.Contains(lang, StringComparison.OrdinalIgnoreCase)
                && !IsGenericTrackName(name)
                && !string.Equals(NormalizeLanguage(name), lang, StringComparison.OrdinalIgnoreCase))
                return $"{lang} · {name}";
            return lang;
        }
        if (name.Length > 0)
            return NormalizeBracketedLanguage(name);

        return fallback;
    }

    static string CleanVlcName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "";
        var s = name.Trim();
        int dash = s.IndexOf(" - ", StringComparison.Ordinal);
        if (dash > 0 && s.StartsWith("Track ", StringComparison.OrdinalIgnoreCase))
        {
            var tail = s[(dash + 3)..].Trim();
            if (tail.Length > 0) return tail;
        }
        return s;
    }

    static bool IsGenericTrackName(string name) =>
        name.StartsWith("Track ", StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("İz ", StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("Iz ", StringComparison.OrdinalIgnoreCase);

    static string NormalizeBracketedLanguage(string name)
    {
        int open = name.IndexOf('[');
        int close = open >= 0 ? name.IndexOf(']', open + 1) : -1;
        if (open >= 0 && close > open)
        {
            var inside = name[(open + 1)..close].Trim();
            var localized = NormalizeLanguage(inside);
            var before = name[..open].Trim(' ', '-', '·');
            var after = name[(close + 1)..].Trim(' ', '-', '·');
            var extra = string.Join(" · ", new[] { before, after }.Where(x => x.Length > 0 && !IsGenericTrackName(x)));
            if (extra.Length > 0 && !extra.Equals(localized, StringComparison.OrdinalIgnoreCase))
                return $"{localized} · {extra}";
            return localized;
        }
        return NormalizeLanguage(name);
    }

    static List<TrackChoice> Disambiguate(List<TrackChoice> items)
    {
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
            counts[item.Label] = counts.GetValueOrDefault(item.Label) + 1;

        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var output = new List<TrackChoice>(items.Count);
        foreach (var item in items)
        {
            if (counts[item.Label] > 1 && !item.IsDisabled)
            {
                int n = seen.GetValueOrDefault(item.Label) + 1;
                seen[item.Label] = n;
                output.Add(item with { Label = $"{item.Label} ({n})" });
            }
            else
            {
                output.Add(item);
            }
        }
        return output;
    }
}
