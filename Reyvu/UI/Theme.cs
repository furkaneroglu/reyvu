using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Reyvu.Core;
using Media = Reyvu.Core.Media;

namespace Reyvu.UI;

/// <summary>
/// Multi-accent surface & category palette plus rich procedural fallback artwork builder.
/// </summary>
public static class Theme
{
    static readonly Dictionary<string, Brush> BrushCache = new(StringComparer.OrdinalIgnoreCase);

    public static Brush Paint(string hex)
    {
        if (BrushCache.TryGetValue(hex, out var cached)) return cached;
        var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        b.Freeze();
        BrushCache[hex] = b;
        return b;
    }

    // Surfaces
    public static readonly Brush BgCanvas = Paint("#0D0F13");
    public static readonly Brush BgRail = Paint("#13161C");
    public static readonly Brush BgElevated = Paint("#1A1E26");
    public static readonly Brush BgCard = Paint("#181C23");
    public static readonly Brush BgCardHover = Paint("#222732");
    public static readonly Brush BgCinemaCard = Paint("#1D1815");
    public static readonly Brush GlassCard = Paint("#9C161B25");
    public static readonly Brush GlassElevated = Paint("#CC181D29");
    public static readonly Brush GlassDock = Paint("#DC10141E");
    public static readonly Brush LineSubtle = Paint("#1AFFFFFF");
    public static readonly Brush LineStrong = Paint("#32FFFFFF");
    public static readonly Brush SpecularBorder = CreateSpecularBorder();

    static LinearGradientBrush CreateSpecularBorder()
    {
        var g = new LinearGradientBrush(
            new GradientStopCollection
            {
                new(Color.FromArgb(84, 255, 255, 255), 0.0),
                new(Color.FromArgb(24, 255, 255, 255), 0.48),
                new(Color.FromArgb(46, 255, 255, 255), 1.0)
            },
            new Point(0, 0),
            new Point(1, 1));
        g.Freeze();
        return g;
    }

    public static Color TabAuraColor(int tab) => tab switch
    {
        0 => Color.FromArgb(48, 0xBD, 0xF5, 0x74),
        1 => Color.FromArgb(52, 0xFF, 0x5A, 0x67),
        2 => Color.FromArgb(52, 0xED, 0xC5, 0x8E),
        3 => Color.FromArgb(54, 0xC0, 0x84, 0xFC),
        4 => Color.FromArgb(48, 0xF6, 0xC4, 0x53),
        5 => Color.FromArgb(50, 0x38, 0xBD, 0xF8),
        _ => Color.FromArgb(48, 0xBD, 0xF5, 0x74)
    };

    public static Color TabPillBgColor(int tab) => ((SolidColorBrush)TabAccentBg(tab)).Color;
    public static Color TabPillBorderColor(int tab) => ((SolidColorBrush)TabAccentBorder(tab)).Color;

    // Brand & page accents
    public static readonly Brush Lime = Paint("#BDF574");
    public static readonly Brush LimeInk = Paint("#101809");
    public static readonly Brush Gold = Paint("#EDC58E");
    public static readonly Brush GoldInk = Paint("#211A14");
    public static readonly Brush Coral = Paint("#FF5A67");
    public static readonly Brush Amber = Paint("#F6C453");
    public static readonly Brush Cyan = Paint("#38BDF8");
    public static readonly Brush Violet = Paint("#A78BFA");
    public static readonly Brush Emerald = Paint("#34D399");
    public static readonly Brush Dim = Paint("#A8ACB5");
    public static readonly Brush DimSoft = Paint("#8B909C");

    public static Brush TabAccent(int tab) => tab switch
    {
        0 => Lime,
        1 => Coral,
        2 or 3 => Gold,
        4 => Amber,
        5 => Cyan,
        _ => Lime
    };

    public static Brush TabAccentBg(int tab) => tab switch
    {
        0 => Paint("#22301C"),
        1 => Paint("#321D22"),
        2 or 3 => Paint("#30261B"),
        4 => Paint("#302716"),
        5 => Paint("#162A35"),
        _ => Paint("#22301C")
    };

    public static Brush TabAccentBorder(int tab) => tab switch
    {
        0 => Paint("#425E32"),
        1 => Paint("#5E2D35"),
        2 or 3 => Paint("#5E4831"),
        4 => Paint("#5E4B23"),
        5 => Paint("#255068"),
        _ => Paint("#425E32")
    };

    public static IconKind TabIcon(int tab) => tab switch
    {
        0 => IconKind.Home,
        1 => IconKind.LiveTv,
        2 => IconKind.Film,
        3 => IconKind.Clapperboard,
        4 => IconKind.Bookmark,
        5 => IconKind.History,
        _ => IconKind.Home
    };

    public static string CategoryHex(string? group, Kind kind)
    {
        var n = Library.Normalize(group ?? "");
        if (n.Contains("spor") || n.Contains("sport") || n.Contains("futbol") || n.Contains("match"))
            return "#22C55E";
        if (n.Contains("haber") || n.Contains("news") || n.Contains("info") || n.Contains("nachricht"))
            return "#EF4444";
        if (n.Contains("belgesel") || n.Contains("doc"))
            return "#F59E0B";
        if (n.Contains("cocuk") || n.Contains("kid") || n.Contains("anim") || n.Contains("kinder"))
            return "#06B6D4";
        if (n.Contains("muzik") || n.Contains("music") || n.Contains("musik"))
            return "#8B5CF6";
        if (n.Contains("bilim") || n.Contains("sci"))
            return "#38BDF8";
        if (n.Contains("aksiyon") || n.Contains("action") || n.Contains("gerilim") || n.Contains("thriller"))
            return "#F97316";
        if (n.Contains("dram") || n.Contains("romant") || n.Contains("biyografi"))
            return "#EC4899";
        if (n.Contains("fantast") || n.Contains("gizem") || n.Contains("mystery") || n.Contains("korku") || n.Contains("horror"))
            return "#A855F7";
        if (n.Contains("komedi") || n.Contains("comedy"))
            return "#EAB308";
        if (n.Contains("macera") || n.Contains("advent"))
            return "#10B981";
        if (n.Contains("kultur") || n.Contains("ulusal") || n.Contains("genel"))
            return "#3B82F6";

        return kind switch
        {
            Kind.Series => "#D946EF",
            Kind.Movie => "#8B5CF6",
            _ => "#0EA5E9"
        };
    }

    public static Brush CategoryBrush(string? group, Kind kind) => Paint(CategoryHex(group, kind));

    public static Brush CategoryTintBg(string? group, Kind kind)
    {
        var c = ((SolidColorBrush)CategoryBrush(group, kind)).Color;
        var tinted = new SolidColorBrush(Color.FromArgb(44, c.R, c.G, c.B));
        tinted.Freeze();
        return tinted;
    }

    public static string FallbackPalette(string title)
    {
        string[] colors = ["#1D4ED8", "#0F766E", "#B91C1C", "#6D28D9", "#0369A1", "#C2410C", "#9333EA", "#B45309", "#047857", "#BE123C"];
        int hash = StableHash(title);
        return colors[Math.Abs(hash) % colors.Length];
    }

    public static int StableHash(string text)
    {
        int hash = 17;
        foreach (char c in text) hash = unchecked(hash * 31 + c);
        return hash;
    }

    readonly record struct ArtPalette(string C1, string C2, string C3, string Glow);

    static readonly ArtPalette[] RichPalettes =
    [
        new("#1C2E4A", "#151F33", "#0D1119", "#38BDF8"), // Deep Sapphire-Cyan
        new("#2D1E3E", "#1B1629", "#0E0D14", "#C084FC"), // Velvet Violet
        new("#163832", "#112422", "#0B1313", "#34D399"), // Emerald Forest
        new("#3E2125", "#26161B", "#120C0F", "#FB7185"), // Burgundy Coral
        new("#3B2C1A", "#241B12", "#120E0B", "#EDC58E"), // Warm Cinema Gold
        new("#1B3340", "#13202A", "#0C1217", "#22D3EE"), // Nordic Teal
        new("#2A331C", "#1B2114", "#0E120C", "#BDF574"), // Obsidian Lime
        new("#362038", "#221526", "#100B13", "#F472B6"), // Magenta Dusk
        new("#3A251B", "#241813", "#120D0B", "#FB923C"), // Copper Amber
        new("#232946", "#161B2E", "#0D1018", "#818CF8")  // Indigo Night
    ];

    public static Color ParseColor(string hex) => (Color)ColorConverter.ConvertFromString(hex)!;

    static LinearGradientBrush MakeRichGradient(ArtPalette p)
    {
        var g = new LinearGradientBrush(
            new GradientStopCollection
            {
                new(ParseColor(p.C1), 0.0),
                new(ParseColor(p.C2), 0.52),
                new(ParseColor(p.C3), 1.0)
            },
            new Point(0, 0),
            new Point(1, 1));
        g.Freeze();
        return g;
    }

    static RadialGradientBrush MakeGlowBrush(string hex, byte alpha)
    {
        var c = ParseColor(hex);
        var g = new RadialGradientBrush(
            Color.FromArgb(alpha, c.R, c.G, c.B),
            Color.FromArgb(0, c.R, c.G, c.B))
        {
            Center = new Point(0.82, 0.18),
            GradientOrigin = new Point(0.82, 0.18),
            RadiusX = 0.78,
            RadiusY = 0.78
        };
        g.Freeze();
        return g;
    }

    public static string Monogram(string title)
    {
        var words = title.Split([' ', '·', '-', '_', ':', '/'], StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return "RV";
        if (words.Length == 1)
        {
            var raw = words[0][..Math.Min(2, words[0].Length)];
            return raw.Replace('ı', 'I').ToUpper(Strings.CurrentCulture);
        }
        return string.Concat(words.Take(2).Select(w => w[0] == 'ı' ? 'I' : char.ToUpper(w[0], Strings.CurrentCulture)));
    }

    /// <summary>
    /// Builds a rich multi-stop gradient + ambient glow + watermark vector icon fallback cover
    /// so cards without remote artwork never collapse to flat monochrome grey boxes.
    /// </summary>
    public static Grid BuildFallbackArt(Media m, bool wide, bool cinemaAccent = false, bool showCenterMark = true)
        => FallbackArtwork.Build(m, wide, cinemaAccent, showCenterMark);
}
