namespace Reyvu.Core;

public enum Kind { Live, Movie, Series }

public sealed record Media(
    string Id,
    string Title,
    Kind Kind,
    string Url,
    string Group = "",
    string Image = "",
    string Description = "",
    int Season = 0,
    int Episode = 0,
    string SeriesId = "",
    int Year = 0,
    string DurationText = "",
    string Show = "",
    int DurationSeconds = 0,
    int DemoProgressSeconds = 0,
    string BrandColor = "",
    string BrandTag = "",
    string EpgId = "",
    string TvgName = "",
    string Backdrop = "",
    string Logo = "",
    double Rating = 0)
{
    public bool HasRating => Rating is >= 0.5 and <= 10.0;
    public string RatingText => HasRating ? Rating.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : "";
    public string PosterUrl => Image;
    public string BackdropUrl =>
        !string.IsNullOrWhiteSpace(Backdrop) ? Backdrop :
        (Image.EndsWith("p.jpg", StringComparison.OrdinalIgnoreCase) && Image.StartsWith(Demo.Folder, StringComparison.OrdinalIgnoreCase)
            ? Image[..^5] + ".jpg"
            : Image);
    public string LogoUrl => !string.IsNullOrWhiteSpace(Logo) ? Logo : Image;
    public string LocalizedDurationText
    {
        get
        {
            if (Kind == Kind.Series && Episode == 0 && Season > 0)
                return Season == 1 ? Strings.Get("common.season_singular") : Strings.Format("common.seasons_count", Season);
            if (DurationSeconds > 0 && Kind == Kind.Movie)
            {
                int totalMin = Math.Max(1, DurationSeconds / 60);
                int h = totalMin / 60;
                int min = totalMin % 60;
                return Strings.Format("common.duration_hm", h, min);
            }
            return DurationText;
        }
    }

    public string Caption
    {
        get
        {
            if (Episode > 0)
            {
                var epTag = Strings.Format("common.season_episode_short", Season, Episode);
                return string.IsNullOrWhiteSpace(Group) ? epTag : $"{epTag}  ·  {Group}";
            }
            if (Kind == Kind.Live && !string.IsNullOrWhiteSpace(Show))
                return Show;
            if (Kind == Kind.Series && Season > 0)
            {
                var sLabel = LocalizedDurationText;
                return string.IsNullOrWhiteSpace(Group) ? sLabel : $"{sLabel} · {Group}";
            }
            if (Year > 0 && !string.IsNullOrWhiteSpace(Group))
                return $"{Year} · {Group}";
            return Group;
        }
    }

    public string MetaLine
    {
        get
        {
            var parts = new List<string>(3);
            if (Year > 0) parts.Add(Year.ToString());
            if (!string.IsNullOrWhiteSpace(Group)) parts.Add(Group);
            var dur = LocalizedDurationText;
            if (!string.IsNullOrWhiteSpace(dur)) parts.Add(dur);
            return string.Join("  ·  ", parts);
        }
    }

    public string Artwork => BackdropUrl;
}

public static class Demo
{
    public static string Folder => Path.Combine(AppContext.BaseDirectory, "Demo");

    public static readonly Dictionary<string, (string Next1, string Next2)> UpcomingShows = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Belgesel"] = ("Yabanın İzinde", "Doğanın Ritmi"),
        ["Haber"] = ("Günün Özeti", "Gece Bülteni"),
        ["Spor"] = ("Maçın Ardından", "Spor Gündemi"),
        ["Kültür"] = ("Kent ve Hafıza", "Kültür Ajandası")
    };

    public static readonly Dictionary<string, (int Season, int Episode, int PosSec)> DemoProgress = new()
    {
        ["m1"] = (0, 0, 4080),
        ["s2"] = (1, 4, 1260),
        ["s1"] = (1, 2, 2190),
        ["m3"] = (0, 0, 2700)
    };

    public static List<Media> Items()
    {
        var list = new List<Media>();

        (string Title, string Category, string Show, string Color, string Tag)[] live =
        [
            ("National Geographic", "Belgesel", "Vahşi Doğa", "#C99A18", "NG"),
            ("TRT 1", "Kültür", "İstanbul Sokakları", "#D62828", "TRT 1"),
            ("NTV", "Haber", "Akşam Haberleri", "#1D4ED8", "NTV"),
            ("Eurosport 1", "Spor", "Atletizm", "#1E40AF", "EURO"),
            ("BBC Earth", "Belgesel", "Yırtıcılar", "#0F766E", "BBC"),
            ("CNN Türk", "Haber", "Gündem", "#C81E1E", "CNN"),
            ("Discovery", "Belgesel", "Zirveye Doğru", "#0369A1", "DISC"),
            ("TV8", "Kültür", "O Ses Türkiye", "#334155", "TV8"),
            ("TRT Müzik", "Kültür", "Akustik", "#9333EA", "MÜZİK"),
            ("beIN Sports", "Spor", "Maç Zamanı", "#5B21B6", "beIN"),
            ("Kanal D", "Kültür", "Uzak Şehir", "#0284C7", "KD"),
            ("Star TV", "Kültür", "Sahipsizler", "#B91C1C", "STAR")
        ];
        for (int i = 0; i < live.Length; i++)
        {
            var c = live[i];
            list.Add(new Media(
                $"c{i}", c.Title, Kind.Live, "", c.Category,
                Path.Combine(Folder, $"c{i}.jpg"),
                $"{c.Title} · {c.Show}",
                Show: c.Show,
                BrandColor: c.Color,
                BrandTag: c.Tag));
        }

        (string Title, int Year, string Genre, int Min, string Desc, double Rating)[] movies =
        [
            ("Dune: İkinci Bölüm", 2024, "Bilim kurgu", 166, "Paul Atreides, ailesinin intikamını almak için Chani ve Fremenlerle birlikte Arrakis çöllerinde savaşır.", 8.5),
            ("Yıldızlararası", 2014, "Bilim kurgu", 169, "Dünya yaşanmaz hâle gelirken bir grup astronot insanlığa yeni bir yuva aramak için yola çıkar.", 8.7),
            ("Oppenheimer", 2023, "Biyografi", 180, "Bir fizikçi dünyayı değiştiren bir projenin ardından kendi kararlarıyla yüzleşir.", 8.3),
            ("Blade Runner 2049", 2017, "Bilim kurgu", 164, "Bir memur, Los Angeles’ın karanlık sokaklarında geçmişe dair bir sırrın izini sürer.", 8.0),
            ("Başlangıç", 2010, "Gerilim", 148, "Rüyalara giren bir ekip bu kez bir düşünceyi zihne yerleştirmeyi dener.", 8.8),
            ("Dune", 2021, "Macera", 155, "Genç Paul ve ailesi çöl gezegeni Arrakis’e doğru yola çıkar.", 8.0),
            ("Örümcek-Adam: Örümcek-Evrenine Geçiş", 2023, "Animasyon", 140, "Miles, çoklu evrenin farklı köşelerinden gelen kahramanlarla karşılaşır.", 8.6),
            ("Top Gun: Maverick", 2022, "Aksiyon", 130, "Maverick, imkânsız görünen bir görev için genç pilotları eğitir.", 8.2)
        ];
        for (int i = 0; i < movies.Length; i++)
        {
            var m = movies[i];
            var id = $"m{i}";
            DemoProgress.TryGetValue(id, out var p);
            list.Add(new Media(
                id, m.Title, Kind.Movie, "", m.Genre,
                Path.Combine(Folder, $"{id}p.jpg"),
                m.Desc,
                Year: m.Year,
                DurationText: "",
                DurationSeconds: m.Min * 60,
                DemoProgressSeconds: p.PosSec,
                Rating: m.Rating));
        }

        (string Title, int Year, string Genre, int Seasons, string Desc, double Rating)[] series =
        [
            ("Andor", 2022, "Bilim kurgu", 2, "İmparatorluğun gölgesinde, Cassian Andor’un geçmişini arayışı onu büyüyen bir isyanın kalbine sürükler.", 8.4),
            ("Severance", 2022, "Gizem", 2, "İş ve özel hayatlarına ait anıları ayrılan bir ekip, şirketin sırlarını araştırır.", 8.7),
            ("The Last of Us", 2023, "Dram", 2, "Joel ve Ellie, yıkılmış bir dünyanın ortasında hayatta kalmak için birbirine güvenmek zorundadır.", 8.7),
            ("Stranger Things", 2016, "Gizem", 5, "Hawkins’te bir çocuğun kaybolması, kasabayı başka bir dünyaya bağlayan kapıyı aralar.", 8.7),
            ("Breaking Bad", 2008, "Dram", 5, "Bir kimya öğretmeninin hayatı aldığı bir haberle yön değiştirir.", 9.5),
            ("Wednesday", 2022, "Fantastik", 2, "Wednesday, Nevermore Akademisi’nde bir dizi tuhaf olayı araştırır.", 8.1),
            ("House of the Dragon", 2022, "Fantastik", 2, "Targaryen ailesinin içinde taht kavgası başlar.", 8.4),
            ("Black Mirror", 2011, "Bilim kurgu", 7, "Teknolojinin gündelik hayatı değiştirdiği farklı geleceklerden öyküler.", 8.7)
        ];
        for (int i = 0; i < series.Length; i++)
        {
            var s = series[i];
            var id = $"s{i}";
            DemoProgress.TryGetValue(id, out var p);
            list.Add(new Media(
                id, s.Title, Kind.Series, "", s.Genre,
                Path.Combine(Folder, $"{id}p.jpg"),
                s.Desc,
                Season: s.Seasons,
                Year: s.Year,
                DurationText: "",
                DurationSeconds: 50 * 60,
                DemoProgressSeconds: p.PosSec,
                Rating: s.Rating));
        }

        return list;
    }
}
