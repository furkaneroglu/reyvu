namespace Reyvu.Core;

public sealed record TrackChoice(int Id, string Label, bool IsDisabled = false);

public sealed record RawTrackInfo(int Id, string? Name, string? Language = null, string? Description = null);

public static class TrackFormatting
{
    static readonly Dictionary<string, string> CanonicalLanguageCode = new(StringComparer.OrdinalIgnoreCase)
    {
        ["tr"] = "tr", ["tur"] = "tr", ["turkish"] = "tr",
        ["en"] = "en", ["eng"] = "en", ["english"] = "en",
        ["de"] = "de", ["deu"] = "de", ["ger"] = "de", ["german"] = "de",
        ["fr"] = "fr", ["fra"] = "fr", ["fre"] = "fr", ["french"] = "fr",
        ["es"] = "es", ["spa"] = "es", ["spanish"] = "es",
        ["it"] = "it", ["ita"] = "it", ["italian"] = "it",
        ["ru"] = "ru", ["rus"] = "ru", ["russian"] = "ru",
        ["ar"] = "ar", ["ara"] = "ar", ["arabic"] = "ar",
        ["ja"] = "ja", ["jpn"] = "ja", ["japanese"] = "ja",
        ["ko"] = "ko", ["kor"] = "ko", ["korean"] = "ko",
        ["pt"] = "pt", ["por"] = "pt", ["portuguese"] = "pt",
        ["nl"] = "nl", ["nld"] = "nl", ["dut"] = "nl",
        ["pl"] = "pl", ["pol"] = "pl",
        ["el"] = "el", ["ell"] = "el", ["gre"] = "el",
        ["az"] = "az", ["aze"] = "az",
        ["und"] = "und"
    };

    static readonly Dictionary<string, Dictionary<string, string>> LocalizedLanguageNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["tr"] = new(StringComparer.OrdinalIgnoreCase)
        {
            ["tr"] = "Türkçe", ["en"] = "İngilizce", ["de"] = "Almanca", ["fr"] = "Fransızca",
            ["es"] = "İspanyolca", ["it"] = "İtalyanca", ["ru"] = "Rusça", ["ar"] = "Arapça",
            ["ja"] = "Japonca", ["ko"] = "Korece", ["pt"] = "Portekizce", ["nl"] = "Felemenkçe",
            ["pl"] = "Lehçe", ["el"] = "Yunanca", ["az"] = "Azerice"
        },
        ["en"] = new(StringComparer.OrdinalIgnoreCase)
        {
            ["tr"] = "Turkish", ["en"] = "English", ["de"] = "German", ["fr"] = "French",
            ["es"] = "Spanish", ["it"] = "Italian", ["ru"] = "Russian", ["ar"] = "Arabic",
            ["ja"] = "Japanese", ["ko"] = "Korean", ["pt"] = "Portuguese", ["nl"] = "Dutch",
            ["pl"] = "Polish", ["el"] = "Greek", ["az"] = "Azerbaijani"
        },
        ["de"] = new(StringComparer.OrdinalIgnoreCase)
        {
            ["tr"] = "Türkisch", ["en"] = "Englisch", ["de"] = "Deutsch", ["fr"] = "Französisch",
            ["es"] = "Spanisch", ["it"] = "Italienisch", ["ru"] = "Russisch", ["ar"] = "Arabisch",
            ["ja"] = "Japanisch", ["ko"] = "Koreanisch", ["pt"] = "Portugiesisch", ["nl"] = "Niederländisch",
            ["pl"] = "Polnisch", ["el"] = "Griechisch", ["az"] = "Aserbaidschanisch"
        },
        ["es"] = new(StringComparer.OrdinalIgnoreCase)
        {
            ["tr"] = "Turco", ["en"] = "Inglés", ["de"] = "Alemán", ["fr"] = "Francés",
            ["es"] = "Español", ["it"] = "Italiano", ["ru"] = "Ruso", ["ar"] = "Árabe",
            ["ja"] = "Japonés", ["ko"] = "Coreano", ["pt"] = "Portugués", ["nl"] = "Neerlandés",
            ["pl"] = "Polaco", ["el"] = "Griego", ["az"] = "Azerí"
        },
        ["fr"] = new(StringComparer.OrdinalIgnoreCase)
        {
            ["tr"] = "Turc", ["en"] = "Anglais", ["de"] = "Allemand", ["fr"] = "Français",
            ["es"] = "Espagnol", ["it"] = "Italien", ["ru"] = "Russe", ["ar"] = "Arabe",
            ["ja"] = "Japonais", ["ko"] = "Coréen", ["pt"] = "Portugais", ["nl"] = "Néerlandais",
            ["pl"] = "Polonais", ["el"] = "Grec", ["az"] = "Azéri"
        }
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
            var label = FormatTrackLabel(raw, Strings.Format("track.audio_fallback", index));
            result.Add(new TrackChoice(raw.Id, label));
        }

        return Disambiguate(result);
    }

    public static List<TrackChoice> BuildSubtitleTracks(IEnumerable<RawTrackInfo> rawTracks)
    {
        var result = new List<TrackChoice>
        {
            new(-1, Strings.Get("player.off"), IsDisabled: true)
        };
        var seenIds = new HashSet<int> { -1 };
        int index = 0;

        foreach (var raw in rawTracks)
        {
            if (raw.Id < 0 || IsDisableName(raw.Name) || !seenIds.Add(raw.Id)) continue;
            index++;
            var label = FormatTrackLabel(raw, Strings.Format("track.subtitle_fallback", index));
            result.Add(new TrackChoice(raw.Id, label));
        }

        return Disambiguate(result);
    }

    static string? LookupLanguageName(string key)
    {
        if (!CanonicalLanguageCode.TryGetValue(key, out var canonical)) return null;
        if (canonical == "und") return Strings.Get("track.unknown");
        if (LocalizedLanguageNames.TryGetValue(Strings.CurrentLanguage, out var table)
            && table.TryGetValue(canonical, out var name))
            return name;
        return LocalizedLanguageNames["en"].GetValueOrDefault(canonical);
    }

    public static string NormalizeLanguage(string? codeOrName)
    {
        if (string.IsNullOrWhiteSpace(codeOrName)) return "";
        var trimmed = codeOrName.Trim();
        string clean = trimmed;
        if (clean.Length >= 2 && ((clean[0] == '[' && clean[^1] == ']') || (clean[0] == '(' && clean[^1] == ')')))
            clean = clean[1..^1].Trim();
        if (LookupLanguageName(clean) is { } localized)
            return localized;
        int dash = clean.IndexOfAny(['-', '_']);
        if (dash > 0 && LookupLanguageName(clean[..dash]) is { } baseLocalized)
            return baseLocalized;
        return trimmed;
    }

    static bool IsDisableName(string? name) =>
        !string.IsNullOrWhiteSpace(name) &&
        (name.Equals("Disable", StringComparison.OrdinalIgnoreCase)
         || name.Equals("Kapalı", StringComparison.OrdinalIgnoreCase)
         || name.Equals("Devre dışı", StringComparison.OrdinalIgnoreCase)
         || name.Equals("Off", StringComparison.OrdinalIgnoreCase)
         || name.Equals("Aus", StringComparison.OrdinalIgnoreCase)
         || name.Equals("Desactivado", StringComparison.OrdinalIgnoreCase)
         || name.Equals("Désactivé", StringComparison.OrdinalIgnoreCase));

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
