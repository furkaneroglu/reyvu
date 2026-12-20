global using System.IO;
using System.Globalization;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using Reyvu.Core;
using Media = Reyvu.Core.Media;

namespace Reyvu;

public partial class ShellModel : ObservableObject
{
    [ObservableProperty] public partial string Heading { get; set; } = "Ana sayfa";
    [ObservableProperty] public partial string NowPlaying { get; set; } = "";
    [ObservableProperty] public partial string NowPlayingSub { get; set; } = "";
    [ObservableProperty] public partial string Status { get; set; } = "";
}

public sealed partial class ChannelRow : ObservableObject
{
    static readonly HttpClient LogoHttp = CreateLogoClient();
    static readonly SemaphoreSlim LogoSlots = new(6, 6);
    static readonly object CacheLock = new();
    const int MaxCachedLogos = 256;
    static readonly Dictionary<string, LinkedListNode<(string Key, ImageSource Image)>> LogoCache = new(StringComparer.OrdinalIgnoreCase);
    static readonly LinkedList<(string Key, ImageSource Image)> LogoLru = new();

    static HttpClient CreateLogoClient()
    {
        var c = new HttpClient(new SocketsHttpHandler
        {
            ConnectTimeout = TimeSpan.FromSeconds(5),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5)
        })
        {
            Timeout = TimeSpan.FromSeconds(8)
        };
        c.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Reyvu/0.4");
        return c;
    }

    static bool TryGetCachedLogo(string url, out ImageSource? img)
    {
        lock (CacheLock)
        {
            if (LogoCache.TryGetValue(url, out var node))
            {
                LogoLru.Remove(node);
                LogoLru.AddFirst(node);
                img = node.Value.Image;
                return true;
            }
        }
        img = null;
        return false;
    }

    static void StoreCachedLogo(string url, ImageSource img)
    {
        lock (CacheLock)
        {
            if (LogoCache.TryGetValue(url, out var existing))
            {
                LogoLru.Remove(existing);
                existing.Value = (url, img);
                LogoLru.AddFirst(existing);
                return;
            }
            var node = LogoLru.AddFirst((url, img));
            LogoCache[url] = node;
            while (LogoCache.Count > MaxCachedLogos && LogoLru.Last is { } oldest)
            {
                LogoCache.Remove(oldest.Value.Key);
                LogoLru.RemoveLast();
            }
        }
    }

    public required Media Media { get; init; }
    public required string IndexLabel { get; init; }
    public required Brush BadgeBg { get; init; }
    public string? LogoUrl { get; init; }
    public string Title => Media.Title;

    [ObservableProperty] public partial string Subtitle { get; set; } = "";
    [ObservableProperty] public partial string BadgeText { get; set; } = "";
    [ObservableProperty] public partial Visibility PlayingVisibility { get; set; } = Visibility.Collapsed;

    ImageSource? logoImage;
    bool logoRequested;

    public ImageSource? LogoImage
    {
        get
        {
            if (!logoRequested && !string.IsNullOrWhiteSpace(LogoUrl))
            {
                logoRequested = true;
                var url = LogoUrl;
                if (TryGetCachedLogo(url, out var cached) && cached != null)
                {
                    logoImage = cached;
                    if (BadgeText.Length > 0) BadgeText = "";
                }
                else
                {
                    var disp = Application.Current?.Dispatcher;
                    _ = LoadLogoAsync(url, disp);
                }
            }
            return logoImage;
        }
    }

    async Task LoadLogoAsync(string url, Dispatcher? disp)
    {
        if (disp == null) return;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return;
        if (uri.Scheme is not ("http" or "https" or "file")) return;

        bool acquired = false;
        try
        {
            await LogoSlots.WaitAsync().ConfigureAwait(false);
            acquired = true;

            BitmapImage? bmp = null;
            if (uri.IsFile)
            {
                if (!File.Exists(uri.LocalPath)) return;
                bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.DecodePixelWidth = 96;
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = uri;
                bmp.EndInit();
                bmp.Freeze();
            }
            else
            {
                var bytes = await LogoHttp.GetByteArrayAsync(uri).ConfigureAwait(false);
                if (bytes.Length is 0 or > 2 * 1024 * 1024) return;
                using var ms = new MemoryStream(bytes, writable: false);
                bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.DecodePixelWidth = 96;
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.StreamSource = ms;
                bmp.EndInit();
                bmp.Freeze();
            }

            if (bmp == null) return;
            StoreCachedLogo(url, bmp);
            _ = disp.BeginInvoke(() =>
            {
                logoImage = bmp;
                BadgeText = "";
                OnPropertyChanged(nameof(LogoImage));
            });
        }
        catch { }
        finally
        {
            if (acquired) LogoSlots.Release();
        }
    }
}

public partial class MainWindow : Window
{
    readonly ShellModel vm = new();
    readonly Library db;
    readonly List<Button> menu = [];
    readonly List<TextBlock> menuLabels = [];
    static readonly string[] NavKeys = ["nav.home", "nav.live", "nav.movies", "nav.series", "nav.list", "nav.history"];
    static string TabName(int i) => Strings.Get(NavKeys[Math.Clamp(i, 0, NavKeys.Length - 1)]);
    readonly string folder = Environment.GetEnvironmentVariable("REYVU_TEST") is string testDir
        ? System.IO.Path.Combine(testDir, "AppData")
        : System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Reyvu");
    List<Media> items = Demo.Items(), subset = [];
    CatalogSearchIndex searchIndex;
    List<ChannelRow> currentRows = [];
    ChannelRow? activePlayingRow;
    readonly Dictionary<string, Media> episodes = [];
    readonly DispatcherTimer debounce = new() { Interval = TimeSpan.FromMilliseconds(180) };
    readonly DispatcherTimer channelSearchDebounce = new() { Interval = TimeSpan.FromMilliseconds(140) };
    readonly DispatcherTimer epgUiTimer = new() { Interval = TimeSpan.FromSeconds(60) };
    readonly Dictionary<int, (string Genre, string Sort, int Slide, int Page)> cinemaState = new()
    {
        [2] = (Catalog.AllGroupToken, "featured", 0, 0),
        [3] = (Catalog.AllGroupToken, "featured", 1, 0)
    };
    int tab, slide, version;
    bool demo = true, reset, updatingLanguage;
    string activeChannelGroup = Catalog.AllGroupToken;
    string? pendingChannelId;
    static readonly Dictionary<string, Brush> BrushCache = new(StringComparer.OrdinalIgnoreCase);
    static readonly Brush Lime = Paint("#BDF574"), Gold = Paint("#EDC58E"), Dim = Paint("#A8ACB5"), SurfaceCard = Paint("#1B1E22");
    static readonly Brush MissingArtBrush = CreateMissingArtBrush();

    static Brush CreateMissingArtBrush()
    {
        var g = new LinearGradientBrush(
            Color.FromRgb(0x20, 0x25, 0x2E),
            Color.FromRgb(0x13, 0x16, 0x1B),
            new Point(0, 0),
            new Point(1, 1));
        g.Freeze();
        return g;
    }

    static Brush Paint(string hex)
    {
        if (BrushCache.TryGetValue(hex, out var cached)) return cached;
        var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        b.Freeze();
        BrushCache[hex] = b;
        return b;
    }

    void RebuildSearchIndex() => searchIndex = new CatalogSearchIndex(items);

    public MainWindow()
    {
        searchIndex = new CatalogSearchIndex(items);
        InitializeComponent();
        DataContext = vm;
        InitPlaybackHooks();
        if (Environment.GetEnvironmentVariable("REYVU_TEST") == null)
            Directory.CreateDirectory(folder);
        db = new(Environment.GetEnvironmentVariable("REYVU_TEST") == null ? System.IO.Path.Combine(folder, "reyvu.db") : ":memory:");

        if (Environment.GetEnvironmentVariable("REYVU_TEST") == null)
        {
            var savedLang = db.GetSetting("language");
            Strings.SetLanguage(savedLang ?? Strings.ResolveSystemLanguage());
        }
        else
        {
            Strings.SetLanguage("tr");
        }

        string[] glyphs = ["\uE80F", "\uE7F4", "\uE8B2", "\uE714", "\uE734", "\uE81C"];
        for (int i = 0; i < NavKeys.Length; i++)
        {
            if (i == 4)
                Nav.Children.Add(new Border { Height = 1, Background = Paint("#1CFFFFFF"), Margin = new(10, 14, 10, 14) });
            int n = i;
            var label = new StackPanel { Orientation = Orientation.Horizontal };
            var glyph = Text(glyphs[i], 16);
            glyph.FontFamily = new("Segoe MDL2 Assets");
            glyph.VerticalAlignment = VerticalAlignment.Center;
            label.Children.Add(glyph);
            var navText = Text("   " + TabName(i), 14, bold: true);
            menuLabels.Add(navText);
            label.Children.Add(navText);
            var b = Btn(label, () => Go(n));
            b.HorizontalContentAlignment = HorizontalAlignment.Left;
            b.Padding = new(12, 11, 8, 11);
            b.Margin = new(0, 2, 0, 2);
            menu.Add(b);
            Nav.Children.Add(b);
        }

        updatingLanguage = true;
        LanguagePicker.ItemsSource = Strings.Supported;
        LanguagePicker.SelectedItem = Strings.Supported.FirstOrDefault(l => l.Code == Strings.CurrentLanguage) ?? Strings.Supported[0];
        updatingLanguage = false;
        ApplyLocalization();

        debounce.Tick += (_, _) => { debounce.Stop(); Redraw(); };
        channelSearchDebounce.Tick += (_, _) => { channelSearchDebounce.Stop(); ApplyGroup(); };
        epgUiTimer.Tick += (_, _) => { if (!demo && epgGuide.HasData) RefreshEpgUi(); };
        epgUiTimer.Start();
        SizeChanged += (_, _) =>
        {
            if (IsLoaded && current == null && Scroll.IsVisible) { debounce.Stop(); debounce.Start(); }
        };
        Loaded += async (_, _) =>
        {
            Go(0);
#if DEBUG
            if (Environment.GetEnvironmentVariable("REYVU_TEST") is string dir) { await Smoke(dir); return; }
#endif
            await RestoreSource();
        };
    }

    static TextBlock Text(string title, double size, Brush? color = null, bool bold = false)
    {
        var t = new TextBlock
        {
            Text = title,
            FontSize = size,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        if (color != null) t.Foreground = color;
        return t;
    }

    Button Btn(object content, Action action, string? styleKey = null)
    {
        var b = new Button { Content = content };
        if (styleKey != null) b.Style = (Style)FindResource(styleKey);
        b.Click += (_, _) => action();
        return b;
    }

    static ImageSource? LoadBitmap(string src, int width)
    {
        if (string.IsNullOrWhiteSpace(src)) return null;
        try
        {
            var uri = new Uri(src, UriKind.Absolute);
            if (uri.Scheme is not ("https" or "http" or "file")) return null;
            if (uri.IsFile && !File.Exists(uri.LocalPath)) return null;
            var image = new BitmapImage();
            image.BeginInit();
            image.DecodePixelWidth = width;
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.UriSource = uri;
            image.EndInit();
            return image;
        }
        catch { return null; }
    }

    static Brush Picture(string src, int width, double alignY = 0.35)
    {
        var img = LoadBitmap(src, width);
        if (img == null) return MissingArtBrush;
        return new ImageBrush(img) { Stretch = Stretch.UniformToFill, AlignmentY = alignY <= 0.35 ? AlignmentY.Top : AlignmentY.Center };
    }

    static (Brush Bg, string Tag, string? LogoUrl) StationBadgeSpec(Media m)
    {
        bool isDemoBackdrop = m.Image.StartsWith(Demo.Folder, StringComparison.OrdinalIgnoreCase);
        if (!isDemoBackdrop && !string.IsNullOrWhiteSpace(m.Image))
            return (Paint("#2A2C33"), Initials(m.Title), m.Image);

        string color = !string.IsNullOrWhiteSpace(m.BrandColor) ? m.BrandColor : FallbackPalette(m.Title);
        string tag = !string.IsNullOrWhiteSpace(m.BrandTag) ? m.BrandTag : Initials(m.Title);
        return (Paint(color), tag, null);
    }

    static (Brush Bg, string Tag, ImageSource? Logo) StationBadge(Media m)
    {
        bool isDemoBackdrop = m.Image.StartsWith(Demo.Folder, StringComparison.OrdinalIgnoreCase);
        ImageSource? logo = !isDemoBackdrop && !string.IsNullOrWhiteSpace(m.Image) ? LoadBitmap(m.Image, 96) : null;
        if (logo != null)
            return (Paint("#2A2C33"), "", logo);

        string color = !string.IsNullOrWhiteSpace(m.BrandColor) ? m.BrandColor : FallbackPalette(m.Title);
        string tag = !string.IsNullOrWhiteSpace(m.BrandTag) ? m.BrandTag : Initials(m.Title);
        return (Paint(color), tag, null);
    }

    static string FallbackPalette(string title)
    {
        string[] colors = ["#1D4ED8", "#0F766E", "#B91C1C", "#6D28D9", "#0369A1", "#334155", "#9333EA", "#B45309"];
        int hash = 0;
        foreach (char c in title) hash = unchecked(hash * 31 + c);
        return colors[Math.Abs(hash) % colors.Length];
    }

    static string Initials(string title)
    {
        var words = title.Split([' ', '·', '-', '_'], StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return "TV";
        if (words.Length == 1) return words[0][..Math.Min(3, words[0].Length)].ToUpperInvariant();
        return string.Concat(words.Take(2).Select(w => char.ToUpperInvariant(w[0])));
    }

    void LanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (updatingLanguage || LanguagePicker.SelectedItem is not LanguageOption opt) return;
        ApplyLanguage(opt.Code, persist: Environment.GetEnvironmentVariable("REYVU_TEST") == null);
    }

    internal void ApplyLanguage(string code, bool persist = true)
    {
        Strings.SetLanguage(code);
        if (persist) db.SetSetting("language", Strings.CurrentLanguage);

        updatingLanguage = true;
        LanguagePicker.SelectedItem = Strings.Supported.FirstOrDefault(l => l.Code == Strings.CurrentLanguage) ?? Strings.Supported[0];
        updatingLanguage = false;

        ApplyLocalization();
        UpdateSourceStatusText();
        UpdateEpgIndicators();
        UpdateNowPlayingSubtitle();
        UpdatePlayerFavButton();
        if (current != null)
            RefreshTracks(force: true);
        else
            ResetTracksUi();
        if (reconnect.Phase != ReconnectPhase.Idle)
            vm.Status = reconnect.FormatStatus(DateTime.UtcNow);
        if (IsLoaded) Redraw();
    }

    void ApplyLocalization()
    {
        for (int i = 0; i < menuLabels.Count; i++)
            menuLabels[i].Text = "   " + TabName(i);

        ShortcutsLabel.Text = "   " + Strings.Get("rail.shortcuts");
        AddSourceBtn.Content = Strings.Get("rail.add_source");
        Hint.Text = Strings.Get("search.placeholder");
        ChannelSearchHint.Text = Strings.Get("browse.channel_search_hint");
        EpgRefreshBtn.ToolTip = Strings.Get("browse.epg_refresh_tip");
        ClosePlayerBtn.Content = Strings.Get("common.close");
        AudioPopupTitle.Text = Strings.Get("player.audio_title");
        SubtitlePopupTitle.Text = Strings.Get("player.subtitle_title");
        LiveBadgeText.Text = Strings.Get("common.live_badge");
        Back10Btn.ToolTip = Strings.Get("player.seek_back_tip");
        Fwd10Btn.ToolTip = Strings.Get("player.seek_fwd_tip");
        MuteBtn.ToolTip = Strings.Get("player.mute_tip");
        Sound.ToolTip = Strings.Get("player.volume_tip");
        Full.Content = full ? Strings.Get("player.windowed") : Strings.Get("player.fullscreen");
        Full.ToolTip = Strings.Get("player.fullscreen_tip");
        RetryBtn.Content = Strings.Get("player.retry");
        LanguagePicker.ToolTip = Strings.Get("rail.language");
        vm.Heading = Search.Text.Trim().Length > 0 ? Strings.Get("search.heading") : TabName(tab);
        UpdateSourceStatusText();
    }

    void UpdateSourceStatusText()
    {
        if (load != null)
            SourceStatus.Text = Strings.Get("rail.loading_cancel");
        else if (demo)
            SourceStatus.Text = Strings.Get("rail.demo_catalog");
        else
            SourceStatus.Text = Strings.Format("rail.items_count", items.Count);
    }

    void Go(int target, string? selectId = null)
    {
        StopVideo();
        tab = target;
        slide = 0;
        activeChannelGroup = Catalog.AllGroupToken;
        pendingChannelId = selectId;
        reset = true;
        Search.Clear();
        ChannelSearch.Clear();
        ClearSearchBtn.Visibility = Visibility.Collapsed;
        ChannelSearchHint.Visibility = Visibility.Visible;
        reset = false;
        for (int i = 0; i < menu.Count; i++)
        {
            menu[i].Background = i == tab ? Paint("#25301F") : Brushes.Transparent;
            menu[i].Foreground = i == tab ? Lime : Dim;
        }
        Redraw();
    }

    void SearchChanged(object sender, TextChangedEventArgs e)
    {
        bool empty = Search.Text.Length == 0;
        Hint.Visibility = empty ? Visibility.Visible : Visibility.Hidden;
        ClearSearchBtn.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        if (reset) return;
        StopVideo();
        debounce.Stop();
        debounce.Start();
    }

    void ClearSearchClick(object sender, RoutedEventArgs e)
    {
        Search.Clear();
        Search.Focus();
    }

    void ChannelSearchChanged(object sender, TextChangedEventArgs e)
    {
        ChannelSearchHint.Visibility = ChannelSearch.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
        if (reset) return;
        channelSearchDebounce.Stop();
        if (ChannelSearch.Text.Length == 0)
            ApplyGroup();
        else
            channelSearchDebounce.Start();
    }

    List<Media> Stored(bool fav)
    {
        var map = items.Concat(episodes.Values).DistinctBy(x => x.Id).ToDictionary(x => x.Id);
        return db.Ids(fav).Where(map.ContainsKey).Select(id => map[id]).DistinctBy(m => m.SeriesId.Length > 0 ? m.SeriesId : m.Id).ToList();
    }

    double ProgressRatio(Media m)
    {
        if (m.Kind == Kind.Live) return 0;
        long pos = db.Position(m.Id);
        long dur = db.Duration(m.Id);
        if (pos > 0 && dur > 0) return Math.Clamp((double)pos / dur, 0.04, 1.0);
        if (demo && m.DemoProgressSeconds > 0 && m.DurationSeconds > 0)
            return Math.Clamp((double)m.DemoProgressSeconds / m.DurationSeconds, 0.05, 1.0);
        return 0;
    }

    string ResumeSubtitle(Media m)
    {
        if (m.Kind == Kind.Live) return !string.IsNullOrWhiteSpace(m.Show) ? m.Show : m.Group;
        long pos = db.Position(m.Id);
        long dur = db.Duration(m.Id);
        if (pos > 0 && dur > pos)
        {
            int leftMin = Math.Max(1, (int)Math.Ceiling((dur - pos) / 60000.0));
            return m.Episode > 0 ? $"S{m.Season} B{m.Episode} · {Strings.Format("common.min_left", leftMin)}" : Strings.Format("common.min_left", leftMin);
        }
        if (pos > 0)
            return Strings.Format("common.watched_suffix", $"{TimeSpan.FromMilliseconds(pos):hh\\:mm\\:ss}");
        if (demo && Demo.DemoProgress.TryGetValue(m.Id, out var dp) && m.DurationSeconds > 0)
        {
            int leftMin = Math.Max(1, (int)Math.Ceiling((m.DurationSeconds - dp.PosSec) / 60.0));
            return dp.Season > 0 ? $"S{dp.Season} B{dp.Episode} · {Strings.Format("common.min_left", leftMin)}" : Strings.Format("common.min_left", leftMin);
        }
        return m.Caption;
    }

    void Redraw()
    {
        version++;
        Scroll.ScrollToTop();
        ContentStack.Children.Clear();
        var q = Library.Normalize(Search.Text.Trim());
        bool isSearch = q.Length > 0;
        vm.Heading = isSearch ? Strings.Get("search.heading") : TabName(tab);

        subset = isSearch
            ? items.Where(x => searchIndex.Matches(x, q)).ToList()
            : tab == 0 ? items
            : tab >= 4 ? Stored(tab == 4)
            : items.Where(x => (int)x.Kind == tab - 1).ToList();

        bool browse = subset.Count > 0 && (isSearch || tab == 1);
        Browse.Visibility = browse ? Visibility.Visible : Visibility.Collapsed;
        Scroll.Visibility = browse ? Visibility.Collapsed : Visibility.Visible;

        if (browse)
        {
            SetupBrowse(isSearch);
            return;
        }

        if (subset.Count == 0)
        {
            ContentStack.Children.Add(EmptyState(
                isSearch ? "\uE721" : tab == 4 ? "\uE734" : tab == 5 ? "\uE81C" : "\uE8B2",
                isSearch ? Strings.Get("empty.search") :
                tab == 4 ? Strings.Get("empty.list") :
                tab == 5 ? Strings.Get("empty.history") : Strings.Get("empty.source"),
                !isSearch && tab is 4 or 5 ? (Strings.Get("empty.browse_movies"), () => Go(2)) : null));
            return;
        }

        if (tab == 0)
        {
            DrawHome();
        }
        else if (tab is 2 or 3)
        {
            DrawCinema();
        }
        else if (tab == 5)
        {
            int cols = Math.Clamp((int)(ActualWidth - 260) / 260, 2, 4);
            Shelf(TabName(5), subset, 5, cols, all: true, hideHeader: true);
        }
        else
        {
            DrawCollectionPage(subset, 0, goldAccent: false, hideHeader: true);
        }
    }

    void DrawHome()
    {
        List<Media> banners;
        if (demo)
        {
            string[] picks = ["s0", "m3", "s2", "m7"];
            banners = picks.Select(id => items.FirstOrDefault(x => x.Id == id)).OfType<Media>().ToList();
        }
        else
        {
            banners = items.Where(x => x.Kind != Kind.Live).Take(4).ToList();
        }
        if (banners.Count == 0) banners = items.Take(4).ToList();
        ContentStack.Children.Add(HomeHero(banners));

        var liveItems = items.Where(x => x.Kind == Kind.Live).ToList();
        if (liveItems.Count > 0)
            LiveShelf(liveItems, Math.Clamp((int)(ActualWidth - 260) / 176, 3, 6));

        var history = Stored(false);
        if (history.Count == 0 && demo)
            history = new[] { "m1", "s2", "s1", "m3" }.Select(id => items.FirstOrDefault(x => x.Id == id)).OfType<Media>().ToList();
        if (history.Count > 0)
            Shelf(Strings.Get("home.continue_watching"), history, 5, Math.Clamp((int)(ActualWidth - 260) / 245, 2, 4));

        int posterCols = Math.Clamp((int)(ActualWidth - 260) / 132, 4, 8);
        Shelf(TabName(2), items.Where(x => x.Kind == Kind.Movie), 2, posterCols);
        Shelf(TabName(3), items.Where(x => x.Kind == Kind.Series), 3, posterCols);
    }

    void DrawCinema()
    {
        var st = cinemaState[tab];
        var slides = subset.Take(4).ToList();
        int idx = slides.Count > 0 ? ((st.Slide % slides.Count) + slides.Count) % slides.Count : 0;
        if (slides.Count > 0)
            ContentStack.Children.Add(CinemaHero(slides, idx));

        var filtered = Catalog.FilterAndSort(subset, st.Genre, st.Sort);
        var allGenresLabel = Strings.Get("common.all_genres");
        var genres = new[] { allGenresLabel }.Concat(subset.Select(x => x.Group).Where(g => !string.IsNullOrWhiteSpace(g)).Distinct().Order(Strings.CurrentCulture.CompareInfo.GetStringComparer(CompareOptions.IgnoreCase))).ToList();
        string selectedGenre = Catalog.IsAllGroup(st.Genre) || !genres.Contains(st.Genre) ? allGenresLabel : st.Genre;

        var toolbar = new DockPanel { Margin = new(0, 24, 0, 14) };

        var filters = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(filters, Dock.Right);

        var genreBox = new ComboBox { Width = 152, Height = 34, ItemsSource = genres, SelectedItem = selectedGenre };
        genreBox.SelectionChanged += (_, _) =>
        {
            if (genreBox.SelectedItem is string g)
            {
                var cur = cinemaState[tab];
                cinemaState[tab] = (g == allGenresLabel ? Catalog.AllGroupToken : g, cur.Sort, cur.Slide, 0);
                Redraw();
            }
        };
        filters.Children.Add(genreBox);

        var sortOptions = new (string Key, string Label)[]
        {
            ("featured", Strings.Get("cinema.sort_featured")),
            ("newest", Strings.Get("cinema.sort_newest")),
            ("title", Strings.Get("cinema.sort_title"))
        };
        var sortBox = new ComboBox
        {
            Width = 136,
            Height = 34,
            Margin = new(10, 0, 0, 0),
            ItemsSource = sortOptions.Select(s => s.Label).ToList(),
            SelectedIndex = Math.Max(0, Array.FindIndex(sortOptions, s => s.Key == st.Sort))
        };
        sortBox.SelectionChanged += (_, _) =>
        {
            int si = Math.Clamp(sortBox.SelectedIndex, 0, sortOptions.Length - 1);
            var cur = cinemaState[tab];
            cinemaState[tab] = (cur.Genre, sortOptions[si].Key, cur.Slide, 0);
            Redraw();
        };
        filters.Children.Add(sortBox);
        toolbar.Children.Add(filters);

        var headingRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var titleBlock = Text(tab == 2 ? Strings.Get("cinema.all_movies") : Strings.Get("cinema.all_series"), 26, Paint("#F7F0E9"), bold: false);
        titleBlock.FontFamily = new("Georgia");
        headingRow.Children.Add(titleBlock);
        var countText = Text(Strings.Format("common.items_count", filtered.Count), 12, Paint("#B5ABB1"));
        countText.VerticalAlignment = VerticalAlignment.Bottom;
        countText.Margin = new(12, 0, 0, 4);
        headingRow.Children.Add(countText);
        toolbar.Children.Add(headingRow);

        ContentStack.Children.Add(toolbar);

        if (filtered.Count == 0)
        {
            ContentStack.Children.Add(Text(Strings.Get("cinema.no_filter_match"), 15, Dim));
            return;
        }
        DrawCollectionPage(filtered, st.Page, goldAccent: true, hideHeader: true);
    }

    void DrawCollectionPage(List<Media> source, int start, bool goldAccent, bool hideHeader = false)
    {
        int cols = Math.Clamp((int)(ActualWidth - 260) / 132, 4, 8);
        int limit = cols * 5;
        if (start >= source.Count) start = 0;
        Shelf(TabName(tab), source.Skip(start).Take(limit), tab, cols, all: true, goldAccent: goldAccent, hideHeader: hideHeader);

        if (source.Count > limit)
        {
            var arrows = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 18, 0, 20) };
            void Jump(int offset)
            {
                if (tab is 2 or 3)
                {
                    var cur = cinemaState[tab];
                    cinemaState[tab] = (cur.Genre, cur.Sort, cur.Slide, offset);
                    Redraw();
                }
                else
                {
                    ContentStack.Children.Clear();
                    DrawCollectionPage(source, offset, goldAccent, hideHeader);
                    Scroll.ScrollToTop();
                }
            }
            if (start > 0)
            {
                var prev = Btn(Strings.Get("common.prev"), () => Jump(Math.Max(0, start - limit)));
                prev.Margin = new(0, 0, 10, 0);
                arrows.Children.Add(prev);
            }
            var pageInfo = Text($"{start / limit + 1} / {(source.Count + limit - 1) / limit}", 13, Dim);
            pageInfo.VerticalAlignment = VerticalAlignment.Center;
            pageInfo.Margin = new(8, 0, 8, 0);
            arrows.Children.Add(pageInfo);
            if (start + limit < source.Count)
            {
                var next = Btn(Strings.Get("common.next"), () => Jump(start + limit));
                next.Margin = new(10, 0, 0, 0);
                arrows.Children.Add(next);
            }
            ContentStack.Children.Add(arrows);
        }
    }

    FrameworkElement EmptyState(string glyph, string message, (string Label, Action Action)? cta)
    {
        var box = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 110, 0, 0) };
        var icon = Text(glyph, 40, Paint("#6D727E"));
        icon.FontFamily = new("Segoe MDL2 Assets");
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        box.Children.Add(icon);
        var heading = Text(message, 20, Paint("#C5C9D2"), bold: true);
        heading.HorizontalAlignment = HorizontalAlignment.Center;
        heading.Margin = new(0, 16, 0, 16);
        box.Children.Add(heading);
        if (cta != null)
        {
            var b = Btn(cta.Value.Label, cta.Value.Action);
            b.Background = Brushes.Transparent;
            b.Foreground = Lime;
            b.HorizontalAlignment = HorizontalAlignment.Center;
            box.Children.Add(b);
        }
        return box;
    }

    void LiveShelf(List<Media> channels, int cols)
    {
        var list = channels.Take(cols).ToList();
        if (list.Count == 0) return;

        var header = new DockPanel { Margin = new(0, 22, 0, 12) };
        var link = Btn(Strings.Get("common.see_all"), () => Go(1));
        link.Foreground = Dim;
        link.Background = Brushes.Transparent;
        link.Padding = new(8, 2, 4, 2);
        DockPanel.SetDock(link, Dock.Right);
        header.Children.Add(link);

        var titleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        titleRow.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = Paint("#FF625A"), VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 1, 9, 0) });
        titleRow.Children.Add(Text(Strings.Get("home.live_tv"), 19, null, bold: true));
        header.Children.Add(titleRow);
        ContentStack.Children.Add(header);

        var grid = new Grid { Margin = new(-5, 0, -5, 0) };
        for (int j = 0; j < cols; j++) grid.ColumnDefinitions.Add(new());
        for (int i = 0; i < list.Count; i++)
        {
            var m = list[i];
            var (bg, tag, logo) = StationBadge(m);

            var badge = new Border { Width = 48, Height = 36, CornerRadius = new(7), Background = bg, ClipToBounds = true, VerticalAlignment = VerticalAlignment.Center };
            var badgeGrid = new Grid();
            if (logo != null)
                badgeGrid.Children.Add(new Image { Source = logo, Stretch = Stretch.Uniform, Margin = new(3) });
            else
                badgeGrid.Children.Add(new TextBlock { Text = tag, Foreground = Brushes.White, FontSize = 10, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new(3, 0, 3, 0) });
            badge.Child = badgeGrid;

            var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(10, 0, 0, 0) };
            string shortTitle = m.Id == "c0" ? "Nat Geo" : m.Title;
            textStack.Children.Add(Text(shortTitle, 13, Brushes.White, bold: true));
            var liveSub = CurrentProgramSubtitle(m);
            var sub = Text(!string.IsNullOrWhiteSpace(liveSub) ? liveSub : (!string.IsNullOrWhiteSpace(m.Show) ? m.Show : m.Group), 11, Dim);
            sub.Margin = new(0, 3, 0, 0);
            textStack.Children.Add(sub);

            var row = new Grid();
            row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new());
            Grid.SetColumn(badge, 0);
            Grid.SetColumn(textStack, 1);
            row.Children.Add(badge);
            row.Children.Add(textStack);

            var card = new Border
            {
                Background = SurfaceCard,
                BorderBrush = Paint("#16FFFFFF"),
                BorderThickness = new(1),
                CornerRadius = new(10),
                Padding = new(12, 14, 10, 14),
                Child = row
            };

            var b = Btn(card, () => OpenLiveFromHome(m));
            b.Background = Brushes.Transparent;
            b.Padding = new(0);
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            b.Margin = new(5, 0, 5, 4);
            b.ToolTip = m.Title;
            Grid.SetColumn(b, i);
            grid.Children.Add(b);
        }
        ContentStack.Children.Add(grid);
    }

    void OpenLiveFromHome(Media m)
    {
        Go(1, m.Id);
        if (!demo) Start(m);
    }

    void Shelf(string title, IEnumerable<Media> source, int target, int cols, bool all = false, bool goldAccent = false, bool hideHeader = false)
    {
        var list = (all ? source : source.Take(cols)).ToList();
        if (list.Count == 0) return;

        if (!hideHeader)
        {
            var header = new DockPanel { Margin = new(0, 22, 0, 12) };
            if (!all)
            {
                var link = Btn(Strings.Get("common.see_all"), () => Go(target));
                link.Foreground = Dim;
                link.Background = Brushes.Transparent;
                link.Padding = new(8, 2, 4, 2);
                DockPanel.SetDock(link, Dock.Right);
                header.Children.Add(link);
            }
            header.Children.Add(Text(title, 19, null, bold: true));
            ContentStack.Children.Add(header);
        }

        var grid = new Grid { Margin = new(-6, 0, -6, 0) };
        for (int j = 0; j < cols; j++) grid.ColumnDefinitions.Add(new());
        double availWidth = Math.Max(600, ActualWidth - 260);
        double cardW = availWidth / cols - 14;

        for (int i = 0; i < list.Count; i++)
        {
            if (i % cols == 0) grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
            var m = list[i];
            bool resumeCard = target == 5;
            bool live = m.Kind == Kind.Live;
            bool wide = resumeCard || live;
            double imgH = wide ? Math.Max(108, cardW * 0.54) : Math.Max(165, cardW * 1.46);

            var artBorder = new Border
            {
                CornerRadius = new(goldAccent ? 8 : 10),
                Height = imgH,
                Background = Picture(wide ? m.Artwork : m.Image, wide ? 520 : 380, alignY: 0.25),
                BorderBrush = Paint(goldAccent ? "#26FFFFFF" : "#16FFFFFF"),
                BorderThickness = new(1),
                ClipToBounds = true
            };

            var overlay = new Grid();
            if (resumeCard && live)
            {
                var badge = new Border
                {
                    Background = Paint("#D93E3E"),
                    CornerRadius = new(4),
                    Padding = new(7, 3, 7, 3),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new(10),
                    Child = Text(Strings.Get("common.live_dot_badge"), 10, Brushes.White, bold: true)
                };
                overlay.Children.Add(badge);
            }
            else if (resumeCard)
            {
                double ratio = ProgressRatio(m);
                if (ratio > 0)
                {
                    var track = new Grid { Height = 4, VerticalAlignment = VerticalAlignment.Bottom, Background = Paint("#55000000") };
                    track.ColumnDefinitions.Add(new() { Width = new GridLength(ratio, GridUnitType.Star) });
                    track.ColumnDefinitions.Add(new() { Width = new GridLength(Math.Max(0.001, 1 - ratio), GridUnitType.Star) });
                    var fill = new Border { Background = Lime };
                    Grid.SetColumn(fill, 0);
                    track.Children.Add(fill);
                    overlay.Children.Add(track);
                }
            }
            artBorder.Child = overlay;

            var stack = new StackPanel();
            stack.Children.Add(artBorder);
            var titleText = Text(m.Title, 13.5, Brushes.White, bold: true);
            titleText.Margin = new(2, 8, 2, 0);
            stack.Children.Add(titleText);
            var subText = Text(resumeCard ? ResumeSubtitle(m) : m.Caption, 11.5, Dim);
            subText.Margin = new(2, 3, 2, 0);
            stack.Children.Add(subText);

            var button = Btn(stack, () =>
            {
                if (m.Kind == Kind.Live) OpenLiveFromHome(m);
                else if (resumeCard) Open(m);
                else ShowDetails(m);
            });
            button.Background = Brushes.Transparent;
            button.Padding = new(0);
            button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            button.Margin = new(6, 0, 6, 12);
            button.ToolTip = m.Title;
            Grid.SetColumn(button, i % cols);
            Grid.SetRow(button, i / cols);
            grid.Children.Add(button);
        }
        ContentStack.Children.Add(grid);
    }

    FrameworkElement HomeHero(List<Media> banners)
    {
        int idx = ((slide % banners.Count) + banners.Count) % banners.Count;
        var m = banners[idx];

        var outer = new Border
        {
            Height = 310,
            CornerRadius = new(15),
            BorderBrush = Paint("#1CFFFFFF"),
            BorderThickness = new(1),
            Background = Picture(m.Artwork, 1400, alignY: 0.30),
            ClipToBounds = true
        };

        var panel = new Grid();
        panel.Children.Add(new Border
        {
            CornerRadius = new(15),
            Background = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new(Color.FromArgb(242, 10, 14, 18), 0.0),
                    new(Color.FromArgb(204, 10, 14, 18), 0.38),
                    new(Color.FromArgb(28, 10, 14, 18), 0.85)
                }, 0)
        });
        panel.Children.Add(new Border
        {
            CornerRadius = new(15),
            Background = new LinearGradientBrush(Color.FromArgb(0, 8, 12, 18), Color.FromArgb(145, 8, 12, 18), 90)
        });

        var box = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(36, 0, 36, 0) };
        var eyebrowRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        eyebrowRow.Children.Add(new Border { Width = 22, Height = 2, Background = Lime, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 9, 0) });
        eyebrowRow.Children.Add(Text(m.Kind switch { Kind.Series => Strings.Get("home.featured_series"), Kind.Movie => Strings.Get("home.featured_movie"), _ => Strings.Get("common.live_label") }, 11.5, Lime, bold: true));
        box.Children.Add(eyebrowRow);

        var h = Text(m.Title, 46, Brushes.White, bold: true);
        h.Margin = new(0, 6, 0, 6);
        box.Children.Add(h);

        string meta = !string.IsNullOrWhiteSpace(m.MetaLine) ? m.MetaLine : m.Caption;
        if (!string.IsNullOrWhiteSpace(meta))
            box.Children.Add(Text(meta, 13.5, Paint("#E6E8EE"), bold: true));

        if (!string.IsNullOrWhiteSpace(m.Description))
        {
            var desc = Text(m.Description, 14, Paint("#E0E2E7"));
            desc.MaxWidth = 470;
            desc.HorizontalAlignment = HorizontalAlignment.Left;
            desc.TextWrapping = TextWrapping.Wrap;
            desc.MaxHeight = 46;
            desc.Margin = new(0, 10, 0, 0);
            box.Children.Add(desc);
        }

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 20, 0, 0) };
        bool hasProgress = ProgressRatio(m) > 0;
        var play = Btn(hasProgress ? Strings.Get("common.resume") : Strings.Get("common.watch"), () => Open(m), "Primary");
        actions.Children.Add(play);
        var detailsBtn = Btn(Strings.Get("common.details"), () => ShowDetails(m), "Outline");
        detailsBtn.Margin = new(10, 0, 0, 0);
        actions.Children.Add(detailsBtn);
        box.Children.Add(actions);
        panel.Children.Add(box);

        if (banners.Count > 1)
        {
            var dots = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new(24, 0, 26, 20)
            };
            for (int i = 0; i < banners.Count; i++)
            {
                int targetSlide = i;
                bool active = i == idx;
                var pill = new Border
                {
                    Width = active ? 24 : 7,
                    Height = 7,
                    CornerRadius = new(4),
                    Background = active ? Lime : Paint("#80FFFFFF")
                };
                var dotBtn = Btn(pill, () => { slide = targetSlide; Redraw(); });
                dotBtn.Background = Brushes.Transparent;
                dotBtn.Padding = new(4, 8, 4, 8);
                dotBtn.ToolTip = banners[i].Title;
                dots.Children.Add(dotBtn);
            }
            panel.Children.Add(dots);
        }

        outer.Child = panel;
        return outer;
    }

    FrameworkElement CinemaHero(List<Media> slides, int idx)
    {
        var m = slides[idx];
        var outer = new Border
        {
            Height = 335,
            CornerRadius = new(15),
            BorderBrush = Paint("#24FFFFFF"),
            BorderThickness = new(1),
            Background = Picture(m.Artwork, 1400, alignY: 0.35),
            ClipToBounds = true
        };

        var panel = new Grid();
        panel.Children.Add(new Border
        {
            CornerRadius = new(15),
            Background = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new(Color.FromArgb(247, 21, 18, 17), 0.0),
                    new(Color.FromArgb(228, 21, 18, 17), 0.25),
                    new(Color.FromArgb(160, 21, 18, 17), 0.52),
                    new(Color.FromArgb(35, 21, 18, 17), 0.85)
                }, 0)
        });
        panel.Children.Add(new Border
        {
            CornerRadius = new(15),
            Background = new LinearGradientBrush(Color.FromArgb(0, 21, 18, 17), Color.FromArgb(190, 21, 18, 17), 90)
        });

        var box = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(38, 0, 38, 10) };
        var kicker = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        kicker.Children.Add(new Border { Width = 20, Height = 1.5, Background = Gold, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 9, 0) });
        kicker.Children.Add(Text(tab == 3 ? Strings.Get("home.featured_series") : Strings.Get("home.featured_movie"), 11, Gold, bold: true));
        box.Children.Add(kicker);

        var h = Text(m.Title, 46, Paint("#F7F0E9"), bold: false);
        h.FontFamily = new("Georgia");
        h.Margin = new(0, 8, 0, 6);
        box.Children.Add(h);

        string meta = !string.IsNullOrWhiteSpace(m.MetaLine) ? m.MetaLine : m.Caption;
        if (!string.IsNullOrWhiteSpace(meta))
            box.Children.Add(Text(meta, 12.5, Paint("#E7DDD7"), bold: true));

        if (!string.IsNullOrWhiteSpace(m.Description))
        {
            var desc = Text(m.Description, 13, Paint("#E7DDD7"));
            desc.MaxWidth = 420;
            desc.HorizontalAlignment = HorizontalAlignment.Left;
            desc.TextWrapping = TextWrapping.Wrap;
            desc.MaxHeight = 44;
            desc.Margin = new(0, 10, 0, 0);
            box.Children.Add(desc);
        }

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 18, 0, 0) };
        actions.Children.Add(Btn(Strings.Get("common.watch"), () => Open(m), "GoldPrimary"));
        var detailsBtn = Btn(Strings.Get("common.details"), () => ShowDetails(m), "Outline");
        detailsBtn.Margin = new(10, 0, 0, 0);
        actions.Children.Add(detailsBtn);
        box.Children.Add(actions);
        panel.Children.Add(box);

        if (slides.Count > 1)
        {
            var controls = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new(0, 0, 24, 18)
            };
            void Step(int delta)
            {
                var cur = cinemaState[tab];
                cinemaState[tab] = (cur.Genre, cur.Sort, (idx + delta + slides.Count) % slides.Count, cur.Page);
                Redraw();
            }
            var prev = Btn("‹", () => Step(-1), "Outline");
            prev.Width = 32; prev.Height = 32; prev.Padding = new(0, 0, 0, 2); prev.FontSize = 18;
            var counter = Text($"{idx + 1} / {slides.Count}", 12, Paint("#DCC7B6"), bold: true);
            counter.VerticalAlignment = VerticalAlignment.Center;
            counter.Margin = new(10, 0, 10, 0);
            var next = Btn("›", () => Step(1), "Outline");
            next.Width = 32; next.Height = 32; next.Padding = new(0, 0, 0, 2); next.FontSize = 18;
            controls.Children.Add(prev);
            controls.Children.Add(counter);
            controls.Children.Add(next);
            panel.Children.Add(controls);
        }

        outer.Child = panel;
        return outer;
    }

    void SetupBrowse(bool isSearch)
    {
        BrowseTitle.Text = isSearch ? Strings.Get("browse.results") : Strings.Get("browse.channels");
        ChannelSearchBox.Visibility = isSearch ? Visibility.Collapsed : Visibility.Visible;
        UpdateEpgIndicators();

        var allLabel = Strings.Get("common.all");
        var groupNames = subset.Select(x => x.Group).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().Order(Strings.CurrentCulture.CompareInfo.GetStringComparer(CompareOptions.IgnoreCase)).ToList();
        var tokens = new[] { Catalog.AllGroupToken }.Concat(groupNames).ToList();
        bool useChips = !isSearch && tokens.Count is > 1 and <= 8;

        GroupChips.Visibility = useChips ? Visibility.Visible : Visibility.Collapsed;
        Groups.Visibility = useChips || tokens.Count <= 1 ? Visibility.Collapsed : Visibility.Visible;

        if (!tokens.Contains(activeChannelGroup)) activeChannelGroup = Catalog.AllGroupToken;

        if (useChips)
        {
            RenderGroupChips(tokens, allLabel);
        }
        else
        {
            reset = true;
            var displayList = tokens.Select(t => t == Catalog.AllGroupToken ? allLabel : t).ToList();
            Groups.ItemsSource = displayList;
            Groups.SelectedItem = activeChannelGroup == Catalog.AllGroupToken ? allLabel : activeChannelGroup;
            if (Groups.SelectedIndex < 0) Groups.SelectedIndex = 0;
            reset = false;
        }

        ApplyGroup();
    }

    void RenderGroupChips(List<string> groups, string allLabel)
    {
        GroupChips.Children.Clear();
        foreach (var g in groups)
        {
            string cat = g;
            bool selected = string.Equals(activeChannelGroup, cat, StringComparison.OrdinalIgnoreCase);
            var chip = Btn(cat == Catalog.AllGroupToken ? allLabel : cat, () =>
            {
                activeChannelGroup = cat;
                StopVideo();
                RenderGroupChips(groups, allLabel);
                ApplyGroup();
            });
            chip.FontSize = 11.5;
            chip.Padding = new(9, 5, 9, 5);
            chip.Margin = new(0, 0, 5, 5);
            chip.Background = selected ? Lime : Paint("#17181D");
            chip.Foreground = selected ? Paint("#151C0E") : Paint("#B6B8C0");
            chip.BorderBrush = selected ? Lime : Paint("#33343B");
            GroupChips.Children.Add(chip);
        }
    }

    void ApplyGroup()
    {
        channelSearchDebounce.Stop();
        bool isSearch = Search.Text.Trim().Length > 0;
        var allLabel = Strings.Get("common.all");
        string group = Groups.Visibility == Visibility.Visible && Groups.SelectedItem is string s
            ? (s == allLabel ? Catalog.AllGroupToken : s)
            : activeChannelGroup;
        var filtered = isSearch
            ? (Catalog.IsAllGroup(group) ? subset : subset.Where(x => string.Equals(x.Group, group, StringComparison.OrdinalIgnoreCase)).ToList())
            : Catalog.FilterChannels(subset, group, ChannelSearch.Text, m => CurrentProgramTitle(m), searchIndex);

        ChannelCount.Text = filtered.Count.ToString("N0", Strings.CurrentCulture);

        var nowUtc = DateTimeOffset.UtcNow;
        var rows = new List<ChannelRow>(filtered.Count);
        ChannelRow? playingRow = null;
        string? curId = current?.Id;
        bool useEpg = !demo && epgGuide.HasData;
        for (int i = 0; i < filtered.Count; i++)
        {
            var m = filtered[i];
            var (bg, tag, logoUrl) = StationBadgeSpec(m);
            string caption = m.Kind == Kind.Live ? LiveRowSubtitle(m, nowUtc, useEpg) : m.Caption;
            string kindName = m.Kind == Kind.Live ? Strings.Get("common.live_name") : m.Kind == Kind.Movie ? Strings.Get("common.movie_name") : Strings.Get("common.series_name");
            string sub = isSearch
                ? $"{kindName}{(string.IsNullOrWhiteSpace(caption) ? "" : " · " + caption)}"
                : caption;
            bool isPlaying = curId != null && curId == m.Id;
            var row = new ChannelRow
            {
                Media = m,
                IndexLabel = (i + 1).ToString("D2"),
                Subtitle = sub,
                BadgeBg = bg,
                BadgeText = tag,
                LogoUrl = logoUrl,
                PlayingVisibility = isPlaying ? Visibility.Visible : Visibility.Collapsed
            };
            if (isPlaying) playingRow = row;
            rows.Add(row);
        }

        currentRows = rows;
        activePlayingRow = playingRow;

        string? keepId = pendingChannelId ?? current?.Id ?? SelectedBrowseMedia()?.Id;
        pendingChannelId = null;

        reset = true;
        Rows.ItemsSource = rows;
        int idx = keepId != null ? rows.FindIndex(r => r.Media.Id == keepId) : 0;
        Rows.SelectedIndex = rows.Count == 0 ? -1 : (idx >= 0 ? idx : 0);
        reset = false;

        if (SelectedBrowseMedia() is Media sel)
        {
            if (current == null) Preview(sel);
        }
        else
        {
            Details.Children.Clear();
            Details.Children.Add(Text(Strings.Get("browse.no_channel_match"), 15, Dim));
        }
    }

    void RefreshPlayingIndicators()
    {
        if (currentRows.Count == 0) return;
        string? curId = current?.Id;
        if (activePlayingRow != null && activePlayingRow.Media.Id != curId)
        {
            activePlayingRow.PlayingVisibility = Visibility.Collapsed;
            activePlayingRow = null;
        }
        if (curId != null && activePlayingRow == null)
        {
            for (int i = 0; i < currentRows.Count; i++)
            {
                var r = currentRows[i];
                if (r.Media.Id == curId)
                {
                    r.PlayingVisibility = Visibility.Visible;
                    activePlayingRow = r;
                    break;
                }
            }
        }
    }

    string? CurrentProgramTitle(Media m)
    {
        if (demo || m.Kind != Kind.Live || !epgGuide.HasData) return null;
        return epgGuide.GetNowNext(m, DateTimeOffset.UtcNow).Now?.Title;
    }

    string CurrentProgramSubtitle(Media m, DateTimeOffset? nowOverride = null)
    {
        if (demo || m.Kind != Kind.Live || !epgGuide.HasData) return "";
        var nn = epgGuide.GetNowNext(m, nowOverride ?? DateTimeOffset.UtcNow);
        if (nn.Now is not null) return $"{EpgGuide.FormatTime(nn.Now.StartUtc)} · {nn.Now.Title}";
        if (nn.Next is not null) return Strings.Format("live.next_row", EpgGuide.FormatTime(nn.Next.StartUtc), nn.Next.Title);
        return "";
    }

    string LiveRowSubtitle(Media m, DateTimeOffset nowUtc, bool useEpg)
    {
        if (useEpg)
        {
            var epg = CurrentProgramSubtitle(m, nowUtc);
            if (!string.IsNullOrWhiteSpace(epg)) return epg;
        }
        return m.Caption;
    }

    void RefreshChannelRowSubtitles()
    {
        if (currentRows.Count == 0) return;
        bool isSearch = Search.Text.Trim().Length > 0;
        var nowUtc = DateTimeOffset.UtcNow;
        bool useEpg = !demo && epgGuide.HasData;
        for (int i = 0; i < currentRows.Count; i++)
        {
            var r = currentRows[i];
            string caption = r.Media.Kind == Kind.Live ? LiveRowSubtitle(r.Media, nowUtc, useEpg) : r.Media.Caption;
            string kindName = r.Media.Kind == Kind.Live ? Strings.Get("common.live_name") : r.Media.Kind == Kind.Movie ? Strings.Get("common.movie_name") : Strings.Get("common.series_name");
            string sub = isSearch
                ? $"{kindName}{(string.IsNullOrWhiteSpace(caption) ? "" : " · " + caption)}"
                : caption;
            if (!string.Equals(r.Subtitle, sub, StringComparison.Ordinal))
                r.Subtitle = sub;
        }
    }

    Media? SelectedBrowseMedia() => Rows.SelectedItem is ChannelRow row ? row.Media : null;

    void Filter(object sender, SelectionChangedEventArgs e)
    {
        if (!reset)
        {
            var allLabel = Strings.Get("common.all");
            activeChannelGroup = Groups.SelectedItem is string s && s != allLabel ? s : Catalog.AllGroupToken;
            StopVideo();
            ApplyGroup();
        }
    }

    void Selection(object sender, SelectionChangedEventArgs e)
    {
        if (reset) return;
        if (SelectedBrowseMedia() is Media m)
        {
            if (current != null && m.Kind == Kind.Live)
            {
                if (current.Id != m.Id)
                    Start(m, preserveFullscreen: preserveFullscreenSwitch);
            }
            else
            {
                StopVideo();
                Preview(m);
            }
        }
    }

    void Preview(Media m)
    {
        Details.Children.Clear();
        if (m.Kind == Kind.Live)
            Details.Children.Add(LivePreviewStage(m));
        else
            Details.Children.Add(NonLivePreview(m));
    }

    FrameworkElement LivePreviewStage(Media m)
    {
        var root = new StackPanel();

        var head = new DockPanel { Margin = new(0, 0, 0, 18) };
        var rightBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom };
        DockPanel.SetDock(rightBtns, Dock.Right);
        rightBtns.Children.Add(Btn(demo ? Strings.Get("rail.add_source") : Strings.Get("common.watch"), () => Open(m), "Primary"));
        bool isFav = db.Ids(true).Contains(m.Id);
        var favBtn = Btn(isFav ? Strings.Get("common.in_list") : Strings.Get("common.add_list"), () => { db.Toggle(m.Id); Preview(m); }, "Outline");
        favBtn.Margin = new(10, 0, 0, 0);
        rightBtns.Children.Add(favBtn);
        head.Children.Add(rightBtns);

        var nowUtc = DateTimeOffset.UtcNow;
        var nowNext = !demo && epgGuide.HasData ? epgGuide.GetNowNext(m, nowUtc) : new EpgNowNext(null, null);
        var epgNow = nowNext.Now;
        var epgNext = nowNext.Next;

        var leftHead = new StackPanel();
        leftHead.Children.Add(Text(epgNow != null || demo ? Strings.Get("live.on_air") : Strings.Get("live.live_channel"), 11, Paint("#FA7B84"), bold: true));
        string mainTitle = epgNow?.Title ?? (!string.IsNullOrWhiteSpace(m.Show) ? m.Show : m.Title);
        var big = Text(mainTitle, 32, Brushes.White, bold: true);
        big.Margin = new(0, 4, 0, 5);
        leftHead.Children.Add(big);
        string timeMeta = epgNow != null ? EpgGuide.FormatRange(epgNow) : (demo ? "20.00–21.00" : "");
        string meta = string.Join("  ·  ", new[] { m.Title, m.Group, timeMeta, epgNow?.Category ?? "" }.Where(x => !string.IsNullOrWhiteSpace(x)));
        leftHead.Children.Add(Text(meta, 13, Paint("#B0B0B8")));
        if (epgNow != null)
        {
            double ratio = EpgGuide.ProgressRatio(epgNow, nowUtc);
            var progTrack = new Grid { Height = 4, MaxWidth = 340, HorizontalAlignment = HorizontalAlignment.Left, Width = 280, Margin = new(0, 8, 0, 0), Background = Paint("#33FFFFFF") };
            progTrack.ColumnDefinitions.Add(new() { Width = new GridLength(Math.Max(0.02, ratio), GridUnitType.Star) });
            progTrack.ColumnDefinitions.Add(new() { Width = new GridLength(Math.Max(0.001, 1.0 - Math.Max(0.02, ratio)), GridUnitType.Star) });
            var fill = new Border { Background = Lime, CornerRadius = new(2) };
            Grid.SetColumn(fill, 0);
            progTrack.Children.Add(fill);
            leftHead.Children.Add(progTrack);
        }
        if (epgNext != null)
        {
            var nextLine = Text(Strings.Format("live.next_prefix", EpgGuide.FormatTime(epgNext.StartUtc), epgNext.Title), 12.5, Paint("#C8CCD6"), bold: true);
            nextLine.Margin = new(0, 7, 0, 0);
            leftHead.Children.Add(nextLine);
        }
        if (!string.IsNullOrWhiteSpace(epgNow?.Description))
        {
            var descText = Text(epgNow.Description, 12.5, Dim);
            descText.TextWrapping = TextWrapping.Wrap;
            descText.MaxWidth = 640;
            descText.HorizontalAlignment = HorizontalAlignment.Left;
            descText.Margin = new(0, 6, 0, 0);
            leftHead.Children.Add(descText);
        }
        head.Children.Add(leftHead);
        root.Children.Add(head);

        var screen = new Border
        {
            Height = 370,
            CornerRadius = new(10),
            BorderBrush = Paint("#36383C"),
            BorderThickness = new(1),
            Background = Picture(m.Artwork, 1280, alignY: 0.35),
            ClipToBounds = true,
            Cursor = Cursors.Hand
        };
        screen.MouseLeftButtonUp += (_, _) => Open(m);

        var stageGrid = new Grid();
        var topBar = new Border
        {
            VerticalAlignment = VerticalAlignment.Top,
            Padding = new(16, 12, 16, 22),
            Background = new LinearGradientBrush(Color.FromArgb(200, 8, 9, 11), Color.FromArgb(0, 8, 9, 11), 90)
        };
        var topDock = new DockPanel();
        var onAir = new Border
        {
            Background = Paint("#911E30"),
            CornerRadius = new(4),
            Padding = new(9, 4, 9, 4),
            VerticalAlignment = VerticalAlignment.Center
        };
        var onAirRow = new StackPanel { Orientation = Orientation.Horizontal };
        onAirRow.Children.Add(new Ellipse { Width = 6, Height = 6, Fill = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 6, 0) });
        onAirRow.Children.Add(Text(Strings.Get("common.live_badge"), 11, Brushes.White, bold: true));
        onAir.Child = onAirRow;
        DockPanel.SetDock(onAir, Dock.Right);
        topDock.Children.Add(onAir);

        var (bg, tag, logo) = StationBadge(m);
        var bugRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var bugBadge = new Border { Width = 30, Height = 24, CornerRadius = new(4), Background = bg, Margin = new(0, 0, 8, 0), ClipToBounds = true };
        if (logo != null) bugBadge.Child = new Image { Source = logo, Stretch = Stretch.Uniform, Margin = new(2) };
        else bugBadge.Child = new TextBlock { Text = tag, Foreground = Brushes.White, FontSize = 8, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        bugRow.Children.Add(bugBadge);
        bugRow.Children.Add(Text(m.Title, 13, Brushes.White, bold: true));
        topDock.Children.Add(bugRow);
        topBar.Child = topDock;
        stageGrid.Children.Add(topBar);

        var playCircle = new Border
        {
            Width = 66,
            Height = 66,
            CornerRadius = new(33),
            Background = Paint("#B0161719"),
            BorderBrush = Paint("#99FFFFFF"),
            BorderThickness = new(1.5),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = "▶", FontSize = 24, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new(4, 0, 0, 0) }
        };
        stageGrid.Children.Add(playCircle);

        var bottomBar = new Border
        {
            VerticalAlignment = VerticalAlignment.Bottom,
            Padding = new(16, 22, 16, 12),
            Background = new LinearGradientBrush(Color.FromArgb(0, 9, 10, 12), Color.FromArgb(228, 9, 10, 12), 90)
        };
        var bottomDock = new DockPanel();
        var hd = new Border { BorderBrush = Paint("#66FFFFFF"), BorderThickness = new(1), CornerRadius = new(3), Padding = new(5, 1, 5, 1), VerticalAlignment = VerticalAlignment.Center };
        hd.Child = Text("HD", 10, Brushes.White, bold: true);
        DockPanel.SetDock(hd, Dock.Right);
        bottomDock.Children.Add(hd);
        bottomDock.Children.Add(Text(demo ? Strings.Get("live.preview_demo_banner") : Strings.Get("live.preview_play_banner"), 11, Paint("#D0D3DC"), bold: true));
        bottomBar.Child = bottomDock;
        stageGrid.Children.Add(bottomBar);

        screen.Child = stageGrid;
        root.Children.Add(screen);

        if (demo && Demo.UpcomingShows.TryGetValue(m.Group, out var next))
        {
            var guideHead = new DockPanel { Margin = new(0, 22, 0, 12) };
            var dateTag = Text(Strings.Get("live.today_demo"), 12, Paint("#B0B0B8"));
            DockPanel.SetDock(dateTag, Dock.Right);
            guideHead.Children.Add(dateTag);
            guideHead.Children.Add(Text(Strings.Get("live.schedule_title"), 17, Brushes.White, bold: true));
            root.Children.Add(guideHead);

            var guideGrid = new Grid();
            for (int i = 0; i < 3; i++) guideGrid.ColumnDefinitions.Add(new());
            (string Time, string? Badge, string Show, bool Current)[] slots =
            [
                ("20.00", Strings.Get("live.on_air_tag"), mainTitle, true),
                ("21.00", null, next.Next1, false),
                ("22.00", null, next.Next2, false)
            ];
            for (int i = 0; i < slots.Length; i++)
            {
                var sl = slots[i];
                var item = new Border
                {
                    Background = Paint(sl.Current ? "#22291F" : "#1C1D22"),
                    BorderBrush = Paint(sl.Current ? "#405335" : "#2B2D33"),
                    BorderThickness = new(1),
                    CornerRadius = new(7),
                    Padding = new(13, 11, 13, 13),
                    Margin = new(i == 0 ? 0 : 4, 0, i == 2 ? 0 : 4, 0)
                };
                var sp = new StackPanel();
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 0, 0, 6) };
                row.Children.Add(Text(sl.Time, 12, Paint("#B0B0B8"), bold: true));
                if (sl.Badge != null)
                {
                    var bText = Text("   " + sl.Badge, 10, Paint("#FA7B84"), bold: true);
                    bText.VerticalAlignment = VerticalAlignment.Center;
                    row.Children.Add(bText);
                }
                sp.Children.Add(row);
                sp.Children.Add(Text(sl.Show, 13, Brushes.White, bold: true));
                item.Child = sp;
                Grid.SetColumn(item, i);
                guideGrid.Children.Add(item);
            }
            root.Children.Add(guideGrid);
        }
        else if (!demo)
        {
            var schedule = epgGuide.HasData ? epgGuide.GetSchedule(m, nowUtc, TimeSpan.FromHours(24), maxItems: 12) : Array.Empty<EpgProgram>();
            var guideHead = new DockPanel { Margin = new(0, 22, 0, 12) };
            var rightTools = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(rightTools, Dock.Right);

            string tzLabel = Strings.Format("live.local_time", TimeZoneInfo.Local.BaseUtcOffset.TotalHours.ToString("+0;-0;+0"));
            if (!string.IsNullOrWhiteSpace(epgStatusText))
            {
                var st = Text(epgStatusText, 12, !string.IsNullOrWhiteSpace(epgErrorText) && !epgGuide.HasData ? Paint("#E5989B") : Paint("#B0B0B8"));
                st.VerticalAlignment = VerticalAlignment.Center;
                st.Margin = new(0, 0, 10, 0);
                rightTools.Children.Add(st);
            }
            else
            {
                var tzText = Text(tzLabel, 12, Paint("#B0B0B8"));
                tzText.VerticalAlignment = VerticalAlignment.Center;
                tzText.Margin = new(0, 0, 10, 0);
                rightTools.Children.Add(tzText);
            }

            var refreshBtn = Btn(activeEpgSources.Count > 0 ? Strings.Get("live.refresh_guide") : Strings.Get("live.add_epg"), () => RefreshEpgClick(this, new()), "Outline");
            refreshBtn.Padding = new(10, 5, 10, 5);
            refreshBtn.FontSize = 12;
            refreshBtn.IsEnabled = !epgLoading;
            rightTools.Children.Add(refreshBtn);

            guideHead.Children.Add(rightTools);
            guideHead.Children.Add(Text(Strings.Get("live.schedule_title"), 17, Brushes.White, bold: true));
            root.Children.Add(guideHead);

            if (schedule.Count > 0)
            {
                var listPanel = new StackPanel();
                for (int i = 0; i < schedule.Count; i++)
                {
                    var p = schedule[i];
                    bool isNow = p.StartUtc <= nowUtc && nowUtc < p.StopUtc;
                    var itemCard = new Border
                    {
                        Background = Paint(isNow ? "#22291F" : "#1C1D22"),
                        BorderBrush = Paint(isNow ? "#405335" : "#2B2D33"),
                        BorderThickness = new(1),
                        CornerRadius = new(7),
                        Padding = new(14, 10, 14, 11),
                        Margin = new(0, 0, 0, 7)
                    };
                    var sp = new StackPanel();
                    var topRow = new DockPanel { Margin = new(0, 0, 0, 4) };
                    if (isNow)
                    {
                        var liveTag = Text(Strings.Get("live.on_air_tag"), 10, Paint("#FA7B84"), bold: true);
                        liveTag.VerticalAlignment = VerticalAlignment.Center;
                        DockPanel.SetDock(liveTag, Dock.Right);
                        topRow.Children.Add(liveTag);
                    }
                    else if (!string.IsNullOrWhiteSpace(p.Category))
                    {
                        var catTag = Text(p.Category, 11, Paint("#9DA2AE"));
                        catTag.VerticalAlignment = VerticalAlignment.Center;
                        DockPanel.SetDock(catTag, Dock.Right);
                        topRow.Children.Add(catTag);
                    }
                    topRow.Children.Add(Text(EpgGuide.FormatRange(p), 12, isNow ? Lime : Paint("#B0B0B8"), bold: true));
                    sp.Children.Add(topRow);
                    sp.Children.Add(Text(p.Title, 13.5, Brushes.White, bold: true));
                    if (!string.IsNullOrWhiteSpace(p.Description))
                    {
                        var d = Text(p.Description, 12, Dim);
                        d.TextWrapping = TextWrapping.Wrap;
                        d.Margin = new(0, 3, 0, 0);
                        sp.Children.Add(d);
                    }
                    itemCard.Child = sp;
                    listPanel.Children.Add(itemCard);
                }
                root.Children.Add(listPanel);
            }
            else
            {
                string msg = epgLoading
                    ? Strings.Get("live.epg_bg_loading_hint")
                    : !string.IsNullOrWhiteSpace(epgErrorText)
                        ? Strings.Format("live.epg_error_hint", epgErrorText)
                        : activeEpgSources.Count > 0
                            ? Strings.Get("live.epg_no_match_hint")
                            : Strings.Get("live.epg_add_hint");
                var hintBar = new Border
                {
                    Background = Paint("#191B20"),
                    BorderBrush = Paint("#26282F"),
                    BorderThickness = new(1),
                    CornerRadius = new(8),
                    Padding = new(14, 11, 14, 11),
                    Child = Text(msg, 12.5, Dim)
                };
                root.Children.Add(hintBar);
            }
        }

        return root;
    }

    FrameworkElement NonLivePreview(Media m)
    {
        var outer = new Border
        {
            Height = 350,
            CornerRadius = new(15),
            BorderBrush = Paint("#1CFFFFFF"),
            BorderThickness = new(1),
            Background = Picture(m.Artwork, 1280, alignY: 0.30),
            ClipToBounds = true,
            VerticalAlignment = VerticalAlignment.Top
        };
        var panel = new Grid();
        panel.Children.Add(new Border
        {
            CornerRadius = new(15),
            Background = new LinearGradientBrush(Color.FromArgb(240, 10, 13, 18), Color.FromArgb(25, 10, 13, 18), 0)
        });
        var box = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(32) };
        box.Children.Add(Text(m.Kind == Kind.Series ? Strings.Get("common.series_label") : Strings.Get("common.movie_label"), 12, Lime, bold: true));
        var h = Text(m.Title, 40, Brushes.White, bold: true);
        h.Margin = new(0, 6, 0, 6);
        box.Children.Add(h);
        box.Children.Add(Text(!string.IsNullOrWhiteSpace(m.MetaLine) ? m.MetaLine : m.Caption, 14, Paint("#E2E4EA")));
        if (!string.IsNullOrWhiteSpace(m.Description))
        {
            var desc = Text(m.Description, 14, Paint("#D8DBE2"));
            desc.MaxWidth = 480;
            desc.HorizontalAlignment = HorizontalAlignment.Left;
            desc.TextWrapping = TextWrapping.Wrap;
            desc.Margin = new(0, 10, 0, 0);
            box.Children.Add(desc);
        }
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 22, 0, 0) };
        actions.Children.Add(Btn(m.Kind == Kind.Series && !demo && m.Episode == 0 && m.SeriesId == "" ? Strings.Get("common.episodes") : Strings.Get("common.watch"), () => Open(m), "Primary"));
        var detail = Btn(Strings.Get("common.details"), () => ShowDetails(m), "Outline");
        detail.Margin = new(10, 0, 0, 0);
        actions.Children.Add(detail);
        var fav = Btn(db.Ids(true).Contains(m.Id) ? Strings.Get("common.in_list") : Strings.Get("common.add_list"), () => { db.Toggle(m.Id); Preview(m); });
        fav.Margin = new(10, 0, 0, 0);
        actions.Children.Add(fav);
        box.Children.Add(actions);
        panel.Children.Add(box);
        outer.Child = panel;
        return outer;
    }

    void OpenRow(object sender, MouseButtonEventArgs e)
    {
        if (SelectedBrowseMedia() is Media m) Open(m);
    }
}
