global using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using Reyvu.Core;
using Reyvu.UI;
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
    public required Media Media { get; init; }
    public required string IndexLabel { get; init; }
    public string? LogoUrl { get; init; }
    public string Title => Media.Title;

    [ObservableProperty] public partial Brush BadgeBg { get; set; } = Theme.Paint("#2A2C33");
    [ObservableProperty] public partial string Subtitle { get; set; } = "";
    [ObservableProperty] public partial string BadgeText { get; set; } = "";
    [ObservableProperty] public partial Visibility PlayingVisibility { get; set; } = Visibility.Collapsed;
    [ObservableProperty] public partial Visibility EpgProgressVisibility { get; set; } = Visibility.Collapsed;
    [ObservableProperty] public partial GridLength EpgProgressLength { get; set; } = new(0, GridUnitType.Star);
    [ObservableProperty] public partial GridLength EpgRemainingLength { get; set; } = new(1, GridUnitType.Star);
    [ObservableProperty] public partial string RemainingText { get; set; } = "";
    [ObservableProperty] public partial bool IsFavorite { get; set; }
    [ObservableProperty] public partial bool AnimateEqualizer { get; set; } = true;

    public FrameworkElement FavoriteIcon => Icons.Create(
        IsFavorite ? IconKind.HeartFilled : IconKind.Heart,
        12.5,
        IsFavorite ? Theme.Coral : Theme.DimSoft,
        filled: IsFavorite);

    public double FavoriteOpacity => IsFavorite ? 1.0 : 0.42;

    partial void OnIsFavoriteChanged(bool value)
    {
        OnPropertyChanged(nameof(FavoriteIcon));
        OnPropertyChanged(nameof(FavoriteOpacity));
    }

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
                if (ArtworkLoader.TryGetCached(url, 96, out var cached) && cached != null)
                {
                    logoImage = cached;
                    BadgeText = "";
                    BadgeBg = Theme.Paint("#20242C");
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
        var bmp = await ArtworkLoader.LoadAsync(url, 96).ConfigureAwait(false);
        if (bmp == null) return;
        _ = disp.BeginInvoke(() =>
        {
            logoImage = bmp;
            BadgeText = "";
            BadgeBg = Theme.Paint("#20242C");
            OnPropertyChanged(nameof(LogoImage));
        });
    }
}

public partial class MainWindow : Window
{
    const int SearchResultPageSize = 500;

    readonly ShellModel vm = new();
    readonly Library db;
    readonly VideoEnhancementPreferences enhancementPrefs = new();
    readonly List<Button> menu = [];
    readonly List<ContentPresenter> menuIconHosts = [];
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
    readonly DispatcherTimer heroAutoTimer = new() { Interval = TimeSpan.FromSeconds(8) };
    readonly DispatcherTimer toastTimer = new() { Interval = TimeSpan.FromMilliseconds(2200) };
    readonly Dictionary<int, (string Genre, string Sort, int Slide, int Page)> cinemaState = new()
    {
        [2] = (Catalog.AllGroupToken, "featured", 0, 0),
        [3] = (Catalog.AllGroupToken, "featured", 1, 0)
    };
    readonly Dictionary<int, bool> cinemaGenresExpanded = new();
    readonly Dictionary<int, string> cinemaGenreFilterText = new();
    DateTimeOffset? lastSourceSyncUtc;
    int tab, slide, version, lastLayoutCols = -1, searchResultLimit = SearchResultPageSize, favoritesPage;
    Kind? listKindFilter;
    Kind? searchKindFilter;
    bool demo = true, reset, updatingLanguage, railCollapsed, heroAutoPlay = true, shimmerRunning, navPillInitialized, denseGrid;
    BackdropStyle currentBackdrop = BackdropStyle.Acrylic;
    string activeChannelGroup = Catalog.AllGroupToken;
    string liveQuickFilter = "all";
    string? pendingChannelId;
    HeroShowcase? activeHero;
    Reyvu.UI.Controls.EpgTimelineView? epgTimelineView;
    internal bool IsEpgGuideOpen => EpgGuideLayer.Visibility == Visibility.Visible;
    internal Reyvu.UI.Controls.EpgTimelineView? EpgTimelineForTest => epgTimelineView;
    HashSet<string> favSnapshot = new(StringComparer.Ordinal);
    Dictionary<string, (long Position, long Duration)> progressSnapshot = new(StringComparer.Ordinal);
    static readonly Brush Lime = Theme.Lime, Gold = Theme.Gold, Dim = Theme.Dim, SurfaceCard = Theme.GlassCard;
    static Brush Paint(string hex) => Theme.Paint(hex);

    void RefreshSnapshots()
    {
        favSnapshot = db.GetFavoritesSet();
        progressSnapshot = db.GetProgressMap();
    }

    void RebuildSearchIndex() => searchIndex = new CatalogSearchIndex(items, m3uSeriesEpisodes);

    public MainWindow()
    {
        searchIndex = new CatalogSearchIndex(items);
        bool isTest = Environment.GetEnvironmentVariable("REYVU_TEST") != null;
        if (!isTest)
            Directory.CreateDirectory(folder);
        db = new(!isTest ? System.IO.Path.Combine(folder, "reyvu.db") : ":memory:");
        enhancementPrefs.LoadFrom(db);

        if (!isTest)
        {
            var savedLang = db.GetSetting("language");
            Strings.SetLanguage(savedLang ?? Strings.ResolveSystemLanguage());
            currentBackdrop = WindowBackdrop.Parse(db.GetSetting("backdrop"));
            Motion.ReducedMotion = db.GetSetting("motion") == "reduced";
            railCollapsed = db.GetSetting("rail_collapsed") == "1";
            heroAutoPlay = db.GetSetting("hero_autoplay") != "0";
            HeroStage3D.Effects3DEnabled = db.GetSetting("effects_3d") != "0";
            denseGrid = db.GetSetting("dense_grid") == "1";
            if (DateTimeOffset.TryParse(db.GetSetting("source.last_sync_utc"), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var syncedAt))
                lastSourceSyncUtc = syncedAt;
        }
        else
        {
            Strings.SetLanguage("tr");
            currentBackdrop = BackdropStyle.Solid;
            Motion.ReducedMotion = true;
            railCollapsed = false;
            heroAutoPlay = false;
            HeroStage3D.Effects3DEnabled = false;
            denseGrid = false;
        }

        updatingVolume = true;
        InitializeComponent();
        updatingVolume = false;
        DataContext = vm;
        InitPlaybackHooks();

        SourceInitialized += (_, _) =>
        {
            WindowBackdrop.AttachChrome(this, captionHeight: 48, resizable: true);
            WindowBackdrop.Apply(this, currentBackdrop, BackdropTintLayer, roundedCorners: true);
            UpdateWindowFrameMargin();
        };
        StateChanged += (_, _) =>
        {
            UpdateWindowFrameMargin();
            UpdateMaxBtnIcon();
            if (!full) WindowBackdrop.StripNativeCaptionButtons(this);
        };

        // Static vector icons wired once in XAML hosts
        RailToggleBtn.Content = Icons.Create(railCollapsed ? IconKind.PanelLeftOpen : IconKind.PanelLeftClose, 16, Paint("#C8CEDC"));
        SettingsBtn.Content = Icons.Create(IconKind.Sliders, 15, Paint("#C8CEDC"));
        MinBtn.Content = Icons.Create(IconKind.WindowMinimize, 13, Paint("#D4D8E4"));
        UpdateMaxBtnIcon();
        CloseBtn.Content = Icons.Create(IconKind.Close, 13, Paint("#F0F2F8"));
        LanguageIconHost.Content = Icons.Create(IconKind.Globe, 15, Theme.DimSoft);
        ShortcutsIconHost.Content = Icons.Create(IconKind.Keyboard, 15, Paint("#B4B8C2"));
        AddSourceIconHost.Content = Icons.Create(IconKind.Plus, 15, Theme.LimeInk, strokeThickness: 2.3);
        SyncNowIconHost.Content = Icons.Create(IconKind.Refresh, 12.5, Theme.Lime);
        GlobalSearchIconHost.Content = Icons.Create(IconKind.Search, 14, Theme.DimSoft);
        ClearSearchBtn.Content = Icons.Create(IconKind.Close, 11.5, Theme.Dim);
        ChannelSearchIconHost.Content = Icons.Create(IconKind.Search, 14, Theme.DimSoft);
        EpgRefreshBtn.Content = Icons.Create(IconKind.Refresh, 13.5, Theme.Dim);
        EpgGuideBtn.Content = Icons.Create(IconKind.Calendar, 13.5, Theme.Cyan);
        MiniPlayerBtn.Content = Icons.Create(IconKind.PictureInPicture, 14.5, Paint("#DCE0EA"));
        MiniExpandBtn.Content = Icons.Create(IconKind.Maximize, 13.5, Paint("#DCE0EA"));
        StatsHudIconHost.Content = Icons.Create(IconKind.Activity, 14, Paint("#DCE0EA"));
        ClosePlayerIconHost.Content = Icons.Create(IconKind.Close, 13, Brushes.White);
        PrevChannelBtn.Content = Icons.Create(IconKind.ChevronUp, 16, Paint("#D8DCE6"));
        NextChannelBtn.Content = Icons.Create(IconKind.ChevronDown, 16, Paint("#D8DCE6"));
        LastChannelIconHost.Content = Icons.Create(IconKind.HistoryBack, 14.5, Paint("#D8DCE6"));
        Back10IconHost.Content = Icons.Create(IconKind.SkipBack10, 14, Brushes.White);
        Fwd10IconHost.Content = Icons.Create(IconKind.SkipForward10, 14, Brushes.White);
        AudioIconHost.Content = Icons.Create(IconKind.AudioTracks, 14, Paint("#DCE0EA"));
        SubtitleIconHost.Content = Icons.Create(IconKind.Subtitles, 14, Paint("#DCE0EA"));
        AspectIconHost.Content = Icons.Create(IconKind.AspectRatio, 13.5, Paint("#DCE0EA"));
        SpeedIconHost.Content = Icons.Create(IconKind.Gauge, 13.5, Paint("#DCE0EA"));
        SleepIconHost.Content = Icons.Create(IconKind.Moon, 14, Paint("#DCE0EA"));
        EnhSectionIconHost.Content = Icons.Create(IconKind.Sparkles, 13.5, Theme.Lime);
        FullIconHost.Content = Icons.Create(IconKind.Maximize, 14, Brushes.White);
        RetryIconHost.Content = Icons.Create(IconKind.Refresh, 13, Brushes.White);
        PlayerFavIconHost.Content = Icons.Create(IconKind.Bookmark, 14, Paint("#DCE0EA"));
        Motion.StartPulse(LivePulseDot);

        for (int i = 0; i < NavKeys.Length; i++)
        {
            if (i == 4)
                Nav.Children.Add(new Border { Height = 1, Background = Theme.LineSubtle, Margin = new(10, 11, 10, 11) });
            int n = i;

            var iconHost = new ContentPresenter { VerticalAlignment = VerticalAlignment.Center, Margin = new(4, 0, 11, 0) };
            menuIconHosts.Add(iconHost);

            var navText = Text(TabName(i), 13.5, bold: true);
            navText.VerticalAlignment = VerticalAlignment.Center;
            menuLabels.Add(navText);

            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(iconHost);
            row.Children.Add(navText);

            var b = Btn(row, () => Go(n));
            b.Height = 42;
            b.HorizontalContentAlignment = HorizontalAlignment.Left;
            b.Padding = new(10, 0, 8, 0);
            b.Margin = new(0, 2, 0, 2);
            b.Background = Brushes.Transparent;
            b.BorderThickness = new(0);
            b.ToolTip = TabName(i);
            menu.Add(b);
            Nav.Children.Add(b);
        }

        updatingLanguage = true;
        LanguagePicker.ItemsSource = Strings.Supported;
        LanguagePicker.SelectedItem = Strings.Supported.FirstOrDefault(l => l.Code == Strings.CurrentLanguage) ?? Strings.Supported[0];
        updatingLanguage = false;
        ApplyRailState(persist: false);
        ApplyLocalization();

        debounce.Tick += (_, _) => { debounce.Stop(); Redraw(); };
        channelSearchDebounce.Tick += (_, _) => { channelSearchDebounce.Stop(); ApplyGroup(); };
        epgUiTimer.Tick += (_, _) =>
        {
            UpdateSourceStatusText();
            if (!demo && epgGuide.HasData) RefreshEpgUi();
        };
        epgUiTimer.Start();
        heroAutoTimer.Tick += (_, _) => AdvanceHeroAutomatically();
        if (heroAutoPlay && !Motion.ReducedMotion) heroAutoTimer.Start();
        toastTimer.Tick += (_, _) =>
        {
            toastTimer.Stop();
            Motion.HideToastAnimation(ToastHost, () => { });
        };

        Playback.IsVisibleChanged += (_, _) =>
        {
            if (!autoCompact || full || miniPlayer) return;
            narrowExpanded = false;
            ApplyRailState(false);
            if (Playback.IsVisible) Playback.Margin = WindowedPlaybackMargin();
        };
        SizeChanged += (_, _) =>
        {
            UpdateModalBounds();
            if (AudioPopupScroll != null)
                AudioPopupScroll.MaxHeight = Math.Clamp(ActualHeight - 130, 220, 480);
            if (miniPlayer) ApplyMiniPlayerLayout();
            if (IsLoaded) SyncRailWidth();
            if (IsLoaded && current == null && !IsDetailsOpen && Scroll.IsVisible)
            {
                int newCols = ComputeGridCols();
                if (newCols != lastLayoutCols)
                {
                    lastLayoutCols = newCols;
                    double offset = Scroll.VerticalOffset;
                    debounce.Stop();
                    Redraw(preserveScroll: true, scrollOffset: offset);
                }
            }
        };
        Loaded += async (_, _) =>
        {
            SyncRailWidth();
            RefreshMonitorDisplayTarget(force: true);
            Go(0);
#if DEBUG
            if (Environment.GetEnvironmentVariable("REYVU_TEST") is string dir) { await Smoke(dir); return; }
#endif
            await RestoreSource();
            if (!enhancementPrefs.IsSetupCompleted)
                await ShowQuickSetupModalAsync(isRerun: false);
        };
    }

    int ComputeGridCols()
    {
        double sideW = RailCol.Width.Value + 54;
        double avail = Math.Max(600, ActualWidth) - sideW;
        return denseGrid
            ? Math.Clamp((int)(avail / 138), 4, 8)
            : Math.Clamp((int)(avail / 184), 3, 6);
    }

    internal void ApplyEffects3DPreference(bool enabled, bool persist = true)
    {
        HeroStage3D.Effects3DEnabled = enabled;
        if (persist && Environment.GetEnvironmentVariable("REYVU_TEST") == null)
            db.SetSetting("effects_3d", enabled ? "1" : "0");
        if (IsLoaded && !IsDetailsOpen && current == null)
            Redraw(preserveScroll: true, scrollOffset: Scroll.VerticalOffset, animatePage: false);
    }

    internal void ApplyDenseGridPreference(bool dense, bool persist = true)
    {
        denseGrid = dense;
        if (persist && Environment.GetEnvironmentVariable("REYVU_TEST") == null)
            db.SetSetting("dense_grid", dense ? "1" : "0");
        if (IsLoaded && !IsDetailsOpen && current == null && Scroll.IsVisible)
            Redraw(preserveScroll: true, scrollOffset: Scroll.VerticalOffset, animatePage: false);
    }

    void ApplyAmbientColor(Color color)
    {
        Motion.AnimateGradientStop(AuraStop, Color.FromArgb(62, color.R, color.G, color.B), 460);
    }

    internal void StepActiveHeroForTest() => activeHero?.NextSlide();
    internal int ActiveHeroIndexForTest => activeHero?.CurrentIndex ?? -1;
    internal bool IsHeroUsingInPlaceSwap => activeHero != null;

    void UpdateWindowFrameMargin()
    {
        if (RootGrid == null) return;
        RootGrid.Margin = (!full && WindowState == WindowState.Maximized)
            ? new Thickness(7)
            : new Thickness(0);
    }

    void UpdateMaxBtnIcon()
    {
        if (MaxBtn == null) return;
        bool isMax = WindowState == WindowState.Maximized;
        MaxBtn.Content = Icons.Create(isMax ? IconKind.WindowRestore : IconKind.WindowMaximize, 12.5, Paint("#D4D8E4"));
        MaxBtn.ToolTip = Strings.Get(isMax ? "titlebar.restore" : "titlebar.maximize");
    }

    void MinBtnClick(object s, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    void MaxBtnClick(object s, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    void CloseBtnClick(object s, RoutedEventArgs e) => Close();

    bool autoCompact, narrowExpanded;
    void SyncRailWidth()
    {
        if (full || ActualWidth <= 0) return;
        bool narrow = ActualWidth <= 1150;
        if (autoCompact == narrow) return;
        autoCompact = narrow;
        narrowExpanded = false;
        ApplyRailState(false);
        if (current != null)
        {
            if (miniPlayer) ApplyMiniPlayerLayout();
            else Playback.Margin = WindowedPlaybackMargin();
        }
    }

    void RailToggleClick(object s, RoutedEventArgs e)
    {
        if (!autoCompact) { ToggleRail(!railCollapsed); return; }
        narrowExpanded = !narrowExpanded;
        ApplyRailState(false);
        if (Scroll.IsVisible) Redraw(preserveScroll: true, scrollOffset: Scroll.VerticalOffset);
    }

    internal void ToggleRail(bool collapsed, bool persist = true)
    {
        railCollapsed = collapsed;
        ApplyRailState(persist);
        if (IsLoaded)
        {
            if (current != null && !full) Playback.Margin = WindowedPlaybackMargin();
            if (current == null && Scroll.IsVisible) Redraw(preserveScroll: true, scrollOffset: Scroll.VerticalOffset);
        }
    }

    void ApplyRailState(bool persist)
    {
        bool compact = autoCompact ? !narrowExpanded : railCollapsed;
        RailToggleBtn.Visibility = autoCompact && Playback.IsVisible ? Visibility.Collapsed : Visibility.Visible;
        RailCol.Width = new GridLength(compact ? 72 : 216);
        RailToggleBtn.Content = Icons.Create(compact ? IconKind.PanelLeftOpen : IconKind.PanelLeftClose, 16, Paint("#C8CEDC"));
        for (int i = 0; i < menuLabels.Count; i++)
        {
            menuLabels[i].Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            menuIconHosts[i].Margin = compact ? new Thickness(6, 0, 0, 0) : new Thickness(4, 0, 11, 0);
            menu[i].HorizontalContentAlignment = compact ? HorizontalAlignment.Center : HorizontalAlignment.Left;
            menu[i].Padding = compact ? new Thickness(0) : new Thickness(10, 0, 8, 0);
        }
        LanguageRow.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        ShortcutsLabel.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        ShortcutsIconHost.Margin = compact ? new Thickness(0) : new Thickness(0, 0, 10, 0);
        ShortcutsBtn.HorizontalContentAlignment = compact ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        ShortcutsBtn.Padding = compact ? new Thickness(0, 9, 0, 9) : new Thickness(11, 9, 11, 9);
        SourceStatus.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        SourceSyncTime.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        SyncNowLabel.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        SourceDot.Margin = compact ? new Thickness(0) : new Thickness(0, 0, 9, 0);
        SourceStatusBtn.HorizontalContentAlignment = compact ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        SyncNowBtn.Padding = compact ? new Thickness(0, 6, 0, 6) : new Thickness(8, 5, 8, 5);
        SourceStatusCard.Padding = compact ? new Thickness(4, 6, 4, 6) : new Thickness(9, 7, 9, 7);
        AddSourceLabel.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        AddSourceBtn.Padding = compact ? new Thickness(0, 10, 0, 10) : new Thickness(12, 10, 12, 10);

        if (persist && Environment.GetEnvironmentVariable("REYVU_TEST") == null)
            db.SetSetting("rail_collapsed", railCollapsed ? "1" : "0");
    }

    internal void ApplyBackdropStyle(BackdropStyle style, bool persist = true)
    {
        currentBackdrop = style;
        if (!full)
            WindowBackdrop.Apply(this, currentBackdrop, BackdropTintLayer, roundedCorners: true);
        if (persist && Environment.GetEnvironmentVariable("REYVU_TEST") == null)
            db.SetSetting("backdrop", WindowBackdrop.Serialize(style));
    }

    internal void ApplyMotionPreference(bool reduced, bool persist = true)
    {
        Motion.ReducedMotion = reduced;
        if (reduced) heroAutoTimer.Stop();
        else if (heroAutoPlay) heroAutoTimer.Start();
        Motion.StartPulse(LivePulseDot);
        for (int i = 0; i < currentRows.Count; i++)
            currentRows[i].AnimateEqualizer = !reduced;
        if (persist && Environment.GetEnvironmentVariable("REYVU_TEST") == null)
            db.SetSetting("motion", reduced ? "reduced" : "full");
    }

    internal void ApplyHeroAutoPlay(bool enabled, bool persist = true)
    {
        heroAutoPlay = enabled;
        if (heroAutoPlay && !Motion.ReducedMotion) heroAutoTimer.Start();
        else heroAutoTimer.Stop();
        if (persist && Environment.GetEnvironmentVariable("REYVU_TEST") == null)
            db.SetSetting("hero_autoplay", enabled ? "1" : "0");
    }

    void UpdateShimmerState()
    {
        bool active = load != null || epgLoading;
        if (active && !shimmerRunning)
        {
            shimmerRunning = true;
            LoadingShimmerBar.Visibility = Visibility.Visible;
            Motion.StartShimmer(ShimmerTransform, Math.Max(900, ActualWidth));
        }
        else if (!active && shimmerRunning)
        {
            shimmerRunning = false;
            Motion.StopShimmer(ShimmerTransform);
            LoadingShimmerBar.Visibility = Visibility.Collapsed;
        }
    }

    void ShowToast(string message, IconKind icon = IconKind.CheckCircle, Brush? accent = null)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        toastTimer.Stop();
        ToastIconHost.Content = Icons.Create(icon, 15, accent ?? Lime);
        ToastText.Text = message;
        Motion.ShowToastAnimation(ToastHost);
        toastTimer.Start();
    }

    void AdvanceHeroAutomatically()
    {
        if (current != null || IsModalOpen || IsDetailsOpen || !heroAutoPlay || Motion.ReducedMotion || Search.Text.Trim().Length > 0)
            return;
        if (activeHero is { IsHovered: false, IsKeyboardFocusWithin: false, SlideCount: > 1 })
        {
            activeHero.NextSlide();
        }
    }

    void GlobalSearchFocusChanged(object sender, KeyboardFocusChangedEventArgs e)
    {
        bool focused = Search.IsKeyboardFocused;
        GlobalSearchBorder.BorderBrush = focused ? Lime : Theme.SpecularBorder;
        Motion.AnimateWidth(GlobalSearchBorder, focused ? 426 : 344, 210);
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

    static bool IsRemoteOrLocalArt(Media m)
    {
        if (string.IsNullOrWhiteSpace(m.Image)) return false;
        if (m.Image.StartsWith(Demo.Folder, StringComparison.OrdinalIgnoreCase))
            return File.Exists(m.Artwork);
        return Uri.TryCreate(m.Image, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" or "file";
    }

    static void ApplyRoundedClip(FrameworkElement target, double radius)
    {
        if (radius <= 0) return;
        void UpdateClip()
        {
            if (target.ActualWidth > 0 && target.ActualHeight > 0)
            {
                var g = new RectangleGeometry(new Rect(0, 0, target.ActualWidth, target.ActualHeight), radius, radius);
                g.Freeze();
                target.Clip = g;
            }
        }
        target.SizeChanged += (_, _) => UpdateClip();
        target.Loaded += (_, _) => UpdateClip();
    }

    /// <summary>
    /// Creates an artwork container with rich procedural gradient + watermark fallback rendered immediately,
    /// and asynchronously overlays the remote/local artwork when available.
    /// </summary>
    static Grid CreateArtHost(Media m, double height, int decodeWidth, bool wide, bool cinemaAccent, double radius, bool showCenterMark = true)
    {
        var host = new Grid { ClipToBounds = true };
        if (height > 0) host.Height = height;
        ApplyRoundedClip(host, radius);
        var fallback = Theme.BuildFallbackArt(m, wide, cinemaAccent, showCenterMark);
        host.Children.Add(fallback);

        string url = wide ? m.Artwork : m.Image;
        bool tryLoad = !string.IsNullOrWhiteSpace(url) &&
            (!url.StartsWith(Demo.Folder, StringComparison.OrdinalIgnoreCase) || File.Exists(url));

        if (tryLoad)
        {
            double targetAspect = wide ? 16.0 / 9.0 : 2.0 / 3.0;
            var blurBg = new Image
            {
                Stretch = Stretch.UniformToFill,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Opacity = 0.72,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
                Effect = new BlurEffect { Radius = 24, RenderingBias = RenderingBias.Performance }
            };
            var blurScrim = new Border
            {
                Background = Paint("#8A0B0F18"),
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };
            var img = new Image
            {
                Stretch = Stretch.UniformToFill,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                UseLayoutRounding = true,
                SnapsToDevicePixels = true
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.Fant);

            var bottomVignette = new Border
            {
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed,
                Background = new LinearGradientBrush(
                    new GradientStopCollection
                    {
                        new(Color.FromArgb(0, 10, 13, 20), 0.72),
                        new(Color.FromArgb(102, 10, 13, 20), 1.0)
                    },
                    new Point(0, 0),
                    new Point(0, 1))
            };

            host.Children.Add(blurBg);
            host.Children.Add(blurScrim);
            host.Children.Add(img);
            host.Children.Add(bottomVignette);

            ArtworkLoader.AttachImage(
                img, url, decodeWidth,
                onSuccess: loaded =>
                {
                    if (loaded is BitmapSource bs)
                    {
                        var mode = ArtworkFraming.Decide(bs.PixelWidth, bs.PixelHeight, targetAspect, wide);
                        if (mode == ArtworkFitMode.RejectLowRes)
                        {
                            img.Source = null;
                            blurBg.Source = null;
                            blurBg.Visibility = Visibility.Collapsed;
                            blurScrim.Visibility = Visibility.Collapsed;
                            bottomVignette.Visibility = Visibility.Collapsed;
                            fallback.Visibility = Visibility.Visible;
                            return;
                        }
                        if (mode == ArtworkFitMode.LetterboxBlur)
                        {
                            blurBg.Source = bs;
                            blurBg.Visibility = Visibility.Visible;
                            blurScrim.Visibility = Visibility.Visible;
                            img.Stretch = Stretch.Uniform;
                            img.Margin = new Thickness(wide ? 10 : 6);
                            img.VerticalAlignment = VerticalAlignment.Center;
                        }
                        else
                        {
                            blurBg.Source = null;
                            blurBg.Visibility = Visibility.Collapsed;
                            blurScrim.Visibility = Visibility.Collapsed;
                            img.Stretch = Stretch.UniformToFill;
                            img.Margin = new Thickness(0);
                            img.VerticalAlignment = mode == ArtworkFitMode.CoverTop ? VerticalAlignment.Top : VerticalAlignment.Center;
                        }
                    }
                    bottomVignette.Visibility = Visibility.Visible;
                    fallback.Visibility = Visibility.Collapsed;
                },
                onFallback: () =>
                {
                    blurBg.Source = null;
                    blurBg.Visibility = Visibility.Collapsed;
                    blurScrim.Visibility = Visibility.Collapsed;
                    bottomVignette.Visibility = Visibility.Collapsed;
                    fallback.Visibility = Visibility.Visible;
                });
        }

        return host;
    }

    static (Brush Bg, string Tag, string? LogoUrl) StationBadgeSpec(Media m)
    {
        bool isDemoBackdrop = m.Image.StartsWith(Demo.Folder, StringComparison.OrdinalIgnoreCase);
        string color = !string.IsNullOrWhiteSpace(m.BrandColor) ? m.BrandColor : Theme.CategoryHex(m.Group, m.Kind);
        string tag = !string.IsNullOrWhiteSpace(m.BrandTag) ? m.BrandTag : Initials(m.Title);
        if (!isDemoBackdrop && !string.IsNullOrWhiteSpace(m.Image))
            return (Paint(color), tag, m.Image);

        return (Paint(color), tag, null);
    }

    static string Initials(string title) => Theme.Monogram(title);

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
        if (IsLoaded)
        {
            if (IsDetailsOpen && activeDetailMedia is Media openDetail)
            {
                bool keepBrowse = detailReturnToBrowse;
                Redraw(animatePage: false);
                detailReturnToBrowse = keepBrowse;
                ShowDetails(openDetail);
            }
            else
            {
                Redraw();
            }
        }
    }

    void ApplyLocalization()
    {
        for (int i = 0; i < menuLabels.Count; i++)
        {
            menuLabels[i].Text = TabName(i);
            menu[i].ToolTip = TabName(i);
        }

        RailToggleBtn.ToolTip = Strings.Get("titlebar.toggle_rail");
        SettingsBtn.ToolTip = Strings.Get("titlebar.settings");
        MinBtn.ToolTip = Strings.Get("titlebar.minimize");
        UpdateMaxBtnIcon();
        CloseBtn.ToolTip = Strings.Get("titlebar.close");
        ShortcutsLabel.Text = Strings.Get("rail.shortcuts");
        ShortcutsBtn.ToolTip = Strings.Get("rail.shortcuts");
        AddSourceLabel.Text = Strings.CleanLabel("rail.add_source");
        AddSourceBtn.ToolTip = Strings.CleanLabel("rail.add_source");
        Hint.Text = Strings.Get("search.placeholder");
        ChannelSearchHint.Text = Strings.Get("browse.channel_search_hint");
        EpgRefreshBtn.ToolTip = Strings.Get("browse.epg_refresh_tip");
        EpgGuideBtn.ToolTip = Strings.Get("epg_grid.open_tip");
        MiniPlayerBtn.ToolTip = Strings.Get("pip.enter_tip");
        MiniExpandBtn.ToolTip = Strings.Get("pip.expand_tip");
        ClosePlayerLabel.Text = Strings.CleanLabel("common.close");
        AudioPopupTitle.Text = Strings.Get("player.settings");
        PlayerSettingsBtn.ToolTip = Strings.Get("player.settings");
        PauseButton.ToolTip = Strings.Get("shortcuts.play_pause");
        SubtitlePopupTitle.Text = Strings.Get("player.subtitle_title");
        LiveBadgeText.Text = Strings.Get("common.live_badge");
        Back10Btn.ToolTip = Strings.Get("player.seek_back_tip");
        Fwd10Btn.ToolTip = Strings.Get("player.seek_fwd_tip");
        PrevChannelBtn.ToolTip = Strings.Get("player.prev_channel_tip");
        NextChannelBtn.ToolTip = Strings.Get("player.next_channel_tip");
        MuteBtn.ToolTip = Strings.Get("player.mute_tip");
        Sound.ToolTip = Strings.Get("player.volume_tip");
        UpdateFullscreenButtonText();
        RetryBtn.ToolTip = Strings.CleanLabel("player.retry");
        LanguagePicker.ToolTip = Strings.Get("rail.language");
        SearchShowMoreBtn.Content = Strings.Get("search.show_more");
        LastChannelBtn.ToolTip = Strings.Get("player.last_channel_tip");
        UpdateAspectUi();
        UpdateSpeedUi();
        UpdateSleepUi();
        UpdatePlayerEnhancementsUi();
        UpdateStatsHudUiLabels();
        UpdateEnhancementActiveBadges();
        UpdateStatsHud(force: statsHudVisible);
        if (IsEpgGuideOpen) epgTimelineView?.Refresh();
        UpdateHeadingChrome();
        UpdateSourceStatusText();
    }

    void UpdateHeadingChrome()
    {
        bool isSearch = Search.Text.Trim().Length > 0;
        vm.Heading = isSearch ? Strings.Get("search.heading") : TabName(tab);
        var accent = isSearch ? Theme.Cyan : Theme.TabAccent(tab);
        var bg = isSearch ? Theme.TabAccentBg(5) : Theme.TabAccentBg(tab);
        var bd = isSearch ? Theme.TabAccentBorder(5) : Theme.TabAccentBorder(tab);
        var icon = isSearch ? IconKind.Search : Theme.TabIcon(tab);

        HeadingIconHost.Content = Icons.Create(icon, 16, accent);
        HeadingIconPill.Background = bg;
        HeadingIconPill.BorderBrush = bd;

        var auraColor = isSearch ? Theme.TabAuraColor(5) : Theme.TabAuraColor(tab);
        Motion.AnimateGradientStop(AuraStop, auraColor, 420);
    }

    void UpdateNavHighlights()
    {
        for (int i = 0; i < menu.Count; i++)
        {
            bool active = i == tab;
            var accent = Theme.TabAccent(i);
            menu[i].Foreground = active ? accent : Dim;
            menuIconHosts[i].Content = Icons.Create(Theme.TabIcon(i), 16, active ? accent : Theme.DimSoft);
        }

        double targetY = tab * 46 + (tab >= 4 ? 23 : 0) + 2;
        NavPillAccentBar.Background = Theme.TabAccent(tab);
        Motion.AnimateNavPill(
            NavActivePill,
            NavPillTransform,
            targetY,
            Theme.TabPillBgColor(tab),
            Theme.TabPillBorderColor(tab),
            immediate: !navPillInitialized);
        navPillInitialized = true;
    }

    void UpdateSourceStatusText(bool loading = false, bool error = false)
    {
        bool isLoading = loading || load != null;
        if (isLoading)
        {
            SourceStatus.Text = Strings.Get("rail.loading_cancel");
            SourceDot.Fill = Theme.Cyan;
        }
        else if (error)
        {
            SourceStatus.Text = Strings.Get("rail.source_failed");
            SourceDot.Fill = Theme.Coral;
        }
        else if (demo)
        {
            SourceStatus.Text = Strings.Get("rail.demo_catalog");
            SourceDot.Fill = Theme.Amber;
        }
        else
        {
            SourceStatus.Text = Strings.Format("rail.items_count", items.Count);
            SourceDot.Fill = Lime;
        }

        SourceSyncTime.Text = SourceSyncFormatter.FormatLastSync(lastSourceSyncUtc, DateTimeOffset.Now);
        SyncNowLabel.Text = Strings.Get(isLoading ? "rail.syncing" : "rail.sync_now");
        bool canSync = !demo && activeSourceConfig != null && !isLoading;
        SyncNowBtn.IsEnabled = canSync;
        SyncNowBtn.Opacity = canSync ? 1.0 : 0.52;
        SyncNowBtn.ToolTip = demo || activeSourceConfig == null
            ? Strings.Get("rail.sync_demo_tip")
            : $"{SourceStatus.Text} · {SourceSyncTime.Text}";
        SourceStatusBtn.ToolTip = $"{SourceStatus.Text} · {SourceSyncTime.Text}";
        UpdateShimmerState();
    }

    async void SyncNowClick(object s, RoutedEventArgs e)
    {
        if (load != null || activeSourceConfig == null || demo) return;
        await LoadSource(activeSourceConfig, remembered: activeSourceRemembered, updateRemembered: false);
    }

    void Go(int target, string? selectId = null)
    {
        CloseAllModals();
        CloseEpgTimeline(restoreUnderlying: false);
        CloseDetails(restoreUnderlying: false);
        if (!miniPlayer) StopVideo();
        tab = target;
        slide = 0;
        activeChannelGroup = Catalog.AllGroupToken;
        liveQuickFilter = "all";
        favoritesPage = 0;
        pendingChannelId = selectId;
        listKindFilter = null;
        searchKindFilter = null;
        searchResultLimit = SearchResultPageSize;
        reset = true;
        Search.Clear();
        ChannelSearch.Clear();
        ClearSearchBtn.Visibility = Visibility.Collapsed;
        ChannelSearchHint.Visibility = Visibility.Visible;
        reset = false;
        UpdateNavHighlights();
        UpdateHeadingChrome();
        Redraw();
    }

    void SearchChanged(object sender, TextChangedEventArgs e)
    {
        bool empty = Search.Text.Length == 0;
        Hint.Visibility = empty ? Visibility.Visible : Visibility.Hidden;
        ClearSearchBtn.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        if (reset) return;
        CloseAllModals();
        CloseDetails(restoreUnderlying: false);
        searchKindFilter = null;
        searchResultLimit = SearchResultPageSize;
        debounce.Stop();
        debounce.Start();
    }

    void ClearSearchClick(object sender, RoutedEventArgs e)
    {
        Search.Clear();
        Search.Focus();
    }

    void SearchShowMoreClick(object sender, RoutedEventArgs e)
    {
        searchResultLimit += SearchResultPageSize;
        ApplyGroup();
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
        var map = items.Concat(episodes.Values).Concat(m3uSeriesEpisodes.Values.SelectMany(x => x))
            .DistinctBy(x => x.Id).ToDictionary(x => x.Id);
        return db.Ids(fav)
            .Where(map.ContainsKey)
            .Select(id => map[id])
            .DistinctBy(m => m.SeriesId.Length > 0 ? m.SeriesId : m.Id)
            .Select(m => m.SeriesId.Length > 0 && map.TryGetValue(m.SeriesId, out var parent) && fav ? parent : m)
            .DistinctBy(m => m.Id)
            .ToList();
    }

    double ProgressRatio(Media m)
    {
        if (m.Kind == Kind.Live) return 0;
        if (progressSnapshot.TryGetValue(m.Id, out var pr) && pr.Position > 0 && pr.Duration > 0)
            return Math.Clamp((double)pr.Position / pr.Duration, 0.04, 1.0);
        if (demo && m.DemoProgressSeconds > 0 && m.DurationSeconds > 0)
            return Math.Clamp((double)m.DemoProgressSeconds / m.DurationSeconds, 0.05, 1.0);
        return 0;
    }

    bool IsCompletedFast(Media m) =>
        m.Kind != Kind.Live && progressSnapshot.TryGetValue(m.Id, out var pr) && Library.IsCompleted(pr);

    string ResumeSubtitle(Media m)
    {
        if (m.Kind == Kind.Live) return !string.IsNullOrWhiteSpace(m.Show) ? m.Show : m.Group;
        if (progressSnapshot.TryGetValue(m.Id, out var pr))
        {
            if (Library.IsCompleted(pr)) return Strings.Get("common.watched_badge");
            if (pr.Position > 0 && pr.Duration > pr.Position)
            {
                int leftMin = Math.Max(1, (int)Math.Ceiling((pr.Duration - pr.Position) / 60000.0));
                return m.Episode > 0
                    ? $"{Strings.Format("common.season_episode_short", m.Season, m.Episode)} · {Strings.Format("common.min_left", leftMin)}"
                    : Strings.Format("common.min_left", leftMin);
            }
            if (pr.Position > 0)
                return Strings.Format("common.watched_suffix", $"{TimeSpan.FromMilliseconds(pr.Position):hh\\:mm\\:ss}");
        }
        if (demo && Demo.DemoProgress.TryGetValue(m.Id, out var dp) && m.DurationSeconds > 0)
        {
            int leftMin = Math.Max(1, (int)Math.Ceiling((m.DurationSeconds - dp.PosSec) / 60.0));
            return dp.Season > 0
                ? $"{Strings.Format("common.season_episode_short", dp.Season, dp.Episode)} · {Strings.Format("common.min_left", leftMin)}"
                : Strings.Format("common.min_left", leftMin);
        }
        return m.Caption;
    }

    void Redraw(bool preserveScroll = false, double scrollOffset = 0, bool animatePage = true, bool heroAnimated = false)
    {
        version++;
        activeHero = null;
        RefreshSnapshots();
        if (IsDetailsOpen) CloseDetails(restoreUnderlying: false);
        lastLayoutCols = ComputeGridCols();
        if (!preserveScroll) Scroll.ScrollToTop();
        ContentStack.Children.Clear();
        var q = Library.Normalize(Search.Text.Trim());
        bool isSearch = q.Length > 0;
        UpdateHeadingChrome();
        UpdateNavHighlights();

        subset = isSearch
            ? Catalog.SearchAndRank(items, q, searchIndex)
            : tab == 0 ? items
            : tab >= 4 ? Stored(tab == 4)
            : items.Where(x => (int)x.Kind == tab - 1).ToList();

        bool browse = subset.Count > 0 && (isSearch || tab == 1);
        Browse.Visibility = browse ? Visibility.Visible : Visibility.Collapsed;
        Scroll.Visibility = browse ? Visibility.Collapsed : Visibility.Visible;

        if (browse)
        {
            SetupBrowse(isSearch);
            if (animatePage) Motion.AnimatePageEnter(Browse);
            return;
        }

        if (subset.Count == 0)
        {
            ContentStack.Children.Add(EmptyState(
                isSearch ? IconKind.Search : tab == 4 ? IconKind.Bookmark : tab == 5 ? IconKind.History : IconKind.Film,
                isSearch ? Theme.Cyan : Theme.TabAccent(tab),
                isSearch ? Strings.Get("empty.search") :
                tab == 4 ? Strings.Get("empty.list") :
                tab == 5 ? Strings.Get("empty.history") : Strings.Get("empty.source"),
                !isSearch && tab is 4 or 5 ? (Strings.CleanLabel("empty.browse_movies"), () => Go(2)) : null));
            if (animatePage) Motion.AnimatePageEnter(ContentStack);
            return;
        }

        if (tab == 0)
            DrawHome(heroAnimated);
        else if (tab is 2 or 3)
            DrawCinema(heroAnimated);
        else if (tab == 4)
            DrawFavorites();
        else if (tab == 5)
            DrawHistory();
        else
            DrawCollectionPage(subset, 0, goldAccent: false, hideHeader: true);

        if (animatePage) Motion.AnimatePageEnter(ContentStack);

        if (preserveScroll && scrollOffset > 0)
            Dispatcher.BeginInvoke(() => Scroll.ScrollToVerticalOffset(scrollOffset), DispatcherPriority.Loaded);
    }

    void DrawHome(bool heroAnimated = false)
    {
        if (demo)
        {
            ContentStack.Children.Add(BuildWelcomeStrip());
        }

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

        var hero = new HeroShowcase(
            banners,
            slide,
            cinemaAccent: false,
            demoMode: demo,
            createArtHost: CreateArtHost,
            hasProgress: m => ProgressRatio(m) > 0,
            isFavorite: m => favSnapshot.Contains(m.Id),
            onPlay: Open,
            onDetails: ShowDetails,
            onToggleFav: ToggleCardFavorite,
            onAmbientColor: ApplyAmbientColor,
            primaryStyle: (Style)FindResource("Primary"),
            outlineStyle: (Style)FindResource("Outline"),
            onSlideChanged: i => slide = i);
        activeHero = hero;
        ContentStack.Children.Add(hero);
        if (heroAnimated) Motion.AnimateHeroSwap(hero);

        var liveItems = items.Where(x => x.Kind == Kind.Live).ToList();
        if (liveItems.Count > 0)
            LiveShelf(liveItems, Math.Clamp((int)(Math.Max(600, ActualWidth) - (RailCol.Width.Value + 54)) / 176, 3, 6));

        var history = Stored(false)
            .Where(m => m.Kind == Kind.Live || !IsCompletedFast(m))
            .ToList();
        if (history.Count == 0 && demo)
            history = new[] { "m1", "s2", "s1", "m3" }.Select(id => items.FirstOrDefault(x => x.Id == id)).OfType<Media>().ToList();
        if (history.Count > 0)
            Shelf(Strings.Get("home.continue_watching"), history, 5, Math.Clamp((int)(Math.Max(600, ActualWidth) - (RailCol.Width.Value + 54)) / 245, 2, 4), sectionIcon: IconKind.Clock, sectionAccent: Theme.Cyan);

        int posterCols = ComputeGridCols();
        Shelf(TabName(2), items.Where(x => x.Kind == Kind.Movie), 2, posterCols, sectionIcon: IconKind.Film, sectionAccent: Gold);
        Shelf(TabName(3), items.Where(x => x.Kind == Kind.Series), 3, posterCols, sectionIcon: IconKind.Clapperboard, sectionAccent: Theme.Paint("#EC4899"));
    }

    Border BuildWelcomeStrip()
    {
        var strip = new Border
        {
            Background = Theme.Paint("#92121824"),
            BorderBrush = Theme.SpecularBorder,
            BorderThickness = new(1),
            CornerRadius = new(14),
            Padding = new(18, 13, 18, 13),
            Margin = new(0, 0, 0, 14)
        };
        var dock = new DockPanel();
        var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var m3uBtn = Btn(Icons.Label(IconKind.Link, Strings.Get("welcome.m3u"), 13.5, 12.5, Theme.LimeInk, Theme.LimeInk, bold: true, gap: 6), () => _ = OpenSourceForm(xtreamMode: false), "Primary");
        m3uBtn.Padding = new(14, 7, 16, 7);
        btns.Children.Add(m3uBtn);
        var xtBtn = Btn(Icons.Label(IconKind.Server, Strings.Get("welcome.xtream"), 13.5, 12.5, Brushes.White, Brushes.White, bold: true, gap: 6), () => _ = OpenSourceForm(xtreamMode: true), "Outline");
        xtBtn.Padding = new(14, 7, 16, 7);
        xtBtn.Margin = new(8, 0, 0, 0);
        btns.Children.Add(xtBtn);
        DockPanel.SetDock(btns, Dock.Right);
        dock.Children.Add(btns);

        var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 14, 0) };
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
        var sp = Icons.Create(IconKind.Sparkles, 15, Lime);
        sp.Margin = new(0, 0, 8, 0);
        titleRow.Children.Add(sp);
        titleRow.Children.Add(Text(Strings.Get("welcome.title"), 14.5, Brushes.White, bold: true));
        textStack.Children.Add(titleRow);
        var sub = Text(Strings.Get("welcome.subtitle"), 12, Paint("#B8C0D0"));
        sub.Margin = new(23, 2, 0, 0);
        textStack.Children.Add(sub);
        dock.Children.Add(textStack);
        strip.Child = dock;
        return strip;
    }

    void ToggleCardFavorite(Media m, Action<bool> updateUi)
    {
        string targetId = m.SeriesId.Length > 0 ? m.SeriesId : m.Id;
        db.Toggle(targetId);
        bool nowFav = db.Ids(true).Contains(targetId);
        if (nowFav) favSnapshot.Add(targetId);
        else favSnapshot.Remove(targetId);
        updateUi(nowFav);
        ShowToast(Strings.Get(nowFav ? "toast.added_list" : "toast.removed_list"),
            nowFav ? IconKind.HeartFilled : IconKind.Heart,
            nowFav ? Theme.Coral : Theme.Dim);
        if (tab == 4 && !IsDetailsOpen)
            Redraw(preserveScroll: true, scrollOffset: Scroll.VerticalOffset, animatePage: false);
    }

    void DrawFavorites()
    {
        var toolbar = new WrapPanel { Margin = new(0, 6, 0, 16) };
        (Kind? Kind, string Key, IconKind Icon)[] chips =
        [
            (null, "list.filter_all", IconKind.Layers),
            (Kind.Live, "list.filter_live", IconKind.LiveTv),
            (Kind.Movie, "list.filter_movies", IconKind.Film),
            (Kind.Series, "list.filter_series", IconKind.Clapperboard)
        ];

        foreach (var (kind, key, icon) in chips)
        {
            var k = kind;
            int count = k == null ? subset.Count : subset.Count(m => m.Kind == k.Value);
            bool active = listKindFilter == k;
            var btn = Btn(Icons.Label(icon, $"{Strings.Get(key)} ({count})", 13, 12.5,
                active ? Theme.GoldInk : Theme.Dim, active ? Theme.GoldInk : Paint("#C4C8D4"), bold: active, gap: 6), () =>
            {
                listKindFilter = k;
                Redraw();
            });
            btn.Padding = new(11, 6, 11, 6);
            btn.Margin = new(0, 0, 8, 6);
            btn.Background = active ? Theme.Amber : Theme.BgElevated;
            btn.BorderBrush = active ? Theme.Amber : Paint("#2CFFFFFF");
            toolbar.Children.Add(btn);
        }
        ContentStack.Children.Add(toolbar);

        var filtered = listKindFilter == null ? subset : subset.Where(m => m.Kind == listKindFilter.Value).ToList();
        if (filtered.Count == 0)
        {
            ContentStack.Children.Add(Text(Strings.Get("cinema.no_filter_match"), 14.5, Dim));
            return;
        }

        var liveFavs = filtered.Where(m => m.Kind == Kind.Live).ToList();
        var vodFavs = filtered.Where(m => m.Kind != Kind.Live).ToList();

        if (liveFavs.Count > 0)
            LiveShelf(liveFavs, Math.Clamp((int)(Math.Max(600, ActualWidth) - 270) / 184, 2, 6), showAll: true, customTitle: Strings.Get("nav.live"));

        if (vodFavs.Count > 0)
        {
            if (liveFavs.Count > 0)
            {
                var vodHead = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 22, 0, 12) };
                var ic = Icons.Create(IconKind.Film, 17, Gold);
                ic.Margin = new(0, 0, 8, 0);
                vodHead.Children.Add(ic);
                vodHead.Children.Add(Text($"{Strings.Get("nav.movies")} & {Strings.Get("nav.series")}", 17.5, Brushes.White, bold: true));
                ContentStack.Children.Add(vodHead);
            }
            DrawCollectionPage(vodFavs, favoritesPage, goldAccent: false, hideHeader: true);
        }
    }

    void DrawHistory()
    {
        var head = new DockPanel { Margin = new(0, 4, 0, 14) };
        var clearBtn = Btn(Icons.Label(IconKind.Trash, Strings.Get("history.clear"), 13, 12.5, Theme.Coral, Paint("#FF9BA3"), bold: true, gap: 6), async () =>
        {
            if (await ShowConfirmAsync(Strings.Get("history.clear"), Strings.Get("history.clear_confirm"), Strings.Get("common.confirm")))
            {
                db.ClearHistory();
                ShowToast(Strings.Get("toast.history_cleared"), IconKind.Trash, Theme.Cyan);
                Redraw();
            }
        }, "DangerOutline");
        clearBtn.Padding = new(12, 6, 12, 6);
        DockPanel.SetDock(clearBtn, Dock.Right);
        head.Children.Add(clearBtn);

        var countLbl = Text(Strings.Format("common.items_count", subset.Count), 13, Theme.Cyan, bold: true);
        countLbl.VerticalAlignment = VerticalAlignment.Center;
        head.Children.Add(countLbl);
        ContentStack.Children.Add(head);

        int cols = Math.Clamp((int)(Math.Max(600, ActualWidth) - 270) / 255, 2, 4);
        Shelf(TabName(5), subset, 5, cols, all: true, hideHeader: true, allowRemoveHistory: true);
    }

    void DrawCinema(bool heroAnimated = false)
    {
        var st = cinemaState[tab];
        var slides = subset.Take(4).ToList();
        int idx = slides.Count > 0 ? ((st.Slide % slides.Count) + slides.Count) % slides.Count : 0;
        if (slides.Count > 0)
        {
            var hero = CinemaHero(slides, idx);
            ContentStack.Children.Add(hero);
            if (heroAnimated) Motion.AnimateHeroSwap(hero);
        }

        var filtered = Catalog.FilterAndSort(subset, st.Genre, st.Sort);
        var allGenresLabel = Strings.Get("common.all_genres");
        var genreCounts = subset
            .Select(x => x.Group)
            .Where(g => !string.IsNullOrWhiteSpace(g))
            .GroupBy(g => g, StringComparer.OrdinalIgnoreCase)
            .Select(g => (Name: g.Key, Count: g.Count()))
            .OrderByDescending(g => g.Count)
            .ThenBy(g => g.Name, Strings.CurrentCulture.CompareInfo.GetStringComparer(CompareOptions.IgnoreCase))
            .ToList();
        bool isAllSelected = Catalog.IsAllGroup(st.Genre) || !genreCounts.Any(g => string.Equals(g.Name, st.Genre, StringComparison.OrdinalIgnoreCase));
        string selectedGenreKey = isAllSelected ? Catalog.AllGroupToken : genreCounts.First(g => string.Equals(g.Name, st.Genre, StringComparison.OrdinalIgnoreCase)).Name;

        // Row 1: Section heading + count + active genre clear pill (left) | Sort ONLY (right)
        var toolbar = new DockPanel { Margin = new(0, 24, 0, 12) };

        var sortOptions = new (string Key, string Label)[]
        {
            ("featured", Strings.Get("cinema.sort_featured")),
            ("newest", Strings.Get("cinema.sort_newest")),
            ("rating", Strings.Get("cinema.sort_rating")),
            ("title", Strings.Get("cinema.sort_title"))
        };
        var sortHost = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(sortHost, Dock.Right);
        var sortIc = Icons.Create(IconKind.Sort, 14, Gold);
        sortIc.Margin = new(0, 0, 6, 0);
        sortHost.Children.Add(sortIc);
        var sortLbl = Text(Strings.Get("cinema.sort_label"), 12, Dim, bold: true);
        sortLbl.VerticalAlignment = VerticalAlignment.Center;
        sortLbl.Margin = new(0, 0, 8, 0);
        sortHost.Children.Add(sortLbl);
        var sortBox = new ComboBox
        {
            Width = 152,
            Height = 34,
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
        sortHost.Children.Add(sortBox);
        toolbar.Children.Add(sortHost);

        var headingRow = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        var titleBlock = Text(tab == 2 ? Strings.Get("cinema.all_movies") : Strings.Get("cinema.all_series"), 26, Paint("#F7F0E9"), bold: false);
        titleBlock.FontFamily = new("Georgia");
        headingRow.Children.Add(titleBlock);
        var countPill = new Border
        {
            Background = Paint("#2B231A"),
            BorderBrush = Paint("#4F3E2A"),
            BorderThickness = new(1),
            CornerRadius = new(99),
            Padding = new(9, 2, 9, 2),
            Margin = new(12, 2, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = Text(Strings.Format("common.items_count", filtered.Count), 11.5, Gold, bold: true)
        };
        headingRow.Children.Add(countPill);

        if (!isAllSelected)
        {
            var clearGenreBtn = Btn(
                Icons.Label(IconKind.Close, selectedGenreKey, 10.5, 11.5, Theme.GoldInk, Theme.GoldInk, bold: true, gap: 5),
                () =>
                {
                    var cur = cinemaState[tab];
                    cinemaState[tab] = (Catalog.AllGroupToken, cur.Sort, cur.Slide, 0);
                    Redraw();
                });
            clearGenreBtn.ToolTip = Strings.Get("cinema.clear_genre");
            clearGenreBtn.Background = Gold;
            clearGenreBtn.BorderBrush = Gold;
            clearGenreBtn.Padding = new(10, 3, 9, 3);
            clearGenreBtn.Margin = new(10, 2, 0, 0);
            clearGenreBtn.VerticalAlignment = VerticalAlignment.Center;
            headingRow.Children.Add(clearGenreBtn);
        }
        toolbar.Children.Add(headingRow);
        ContentStack.Children.Add(toolbar);

        // Row 2: Dedicated full-width Genre Filter Card (visually separated from Sort)
        if (genreCounts.Count > 0)
        {
            var genrePanel = new Border
            {
                Background = Paint("#6B151821"),
                BorderBrush = Paint("#36EDC58E"),
                BorderThickness = new(1),
                CornerRadius = new(14),
                Padding = new(16, 12, 16, 10),
                Margin = new(0, 0, 0, 18)
            };
            var genreStack = new StackPanel();
            var genreHeader = new DockPanel { Margin = new(0, 0, 0, 10) };
            var chipsWrap = new WrapPanel();

            bool expanded = cinemaGenresExpanded.GetValueOrDefault(tab, false);
            string filterText = cinemaGenreFilterText.GetValueOrDefault(tab, "");

            Button? toggleExpandBtn = null;
            void PopulateGenreChips(string queryText, bool isExpanded)
            {
                chipsWrap.Children.Clear();
                var normQ = Library.Normalize(queryText.Trim());

                // "All genres" chip always first when filter empty or matches
                if (normQ.Length == 0 || Library.Normalize(allGenresLabel).Contains(normQ, StringComparison.Ordinal))
                {
                    bool allActive = isAllSelected;
                    var allChip = Btn($"{allGenresLabel} ({subset.Count})", () =>
                    {
                        var cur = cinemaState[tab];
                        cinemaState[tab] = (Catalog.AllGroupToken, cur.Sort, cur.Slide, 0);
                        Redraw();
                    });
                    allChip.FontSize = 12;
                    allChip.FontWeight = allActive ? FontWeights.Bold : FontWeights.SemiBold;
                    allChip.Padding = new(12, 5.5, 12, 5.5);
                    allChip.Margin = new(0, 0, 7, 7);
                    allChip.Background = allActive ? Gold : Paint("#1B1F2A");
                    allChip.Foreground = allActive ? Theme.GoldInk : Paint("#D8DCE6");
                    allChip.BorderBrush = allActive ? Gold : Paint("#2CFFFFFF");
                    chipsWrap.Children.Add(allChip);
                }

                var matching = normQ.Length == 0
                    ? genreCounts
                    : genreCounts.Where(g => Library.Normalize(g.Name).Contains(normQ, StringComparison.Ordinal)).ToList();

                const int CollapsedLimit = 12;
                bool truncate = normQ.Length == 0 && !isExpanded && matching.Count > CollapsedLimit;
                var visible = truncate ? matching.Take(CollapsedLimit).ToList() : matching;
                if (truncate && !isAllSelected && !visible.Any(g => string.Equals(g.Name, selectedGenreKey, StringComparison.OrdinalIgnoreCase)))
                {
                    var selEntry = matching.FirstOrDefault(g => string.Equals(g.Name, selectedGenreKey, StringComparison.OrdinalIgnoreCase));
                    if (!string.IsNullOrEmpty(selEntry.Name)) visible.Add(selEntry);
                }

                foreach (var (name, count) in visible)
                {
                    string gName = name;
                    bool active = !isAllSelected && string.Equals(selectedGenreKey, gName, StringComparison.OrdinalIgnoreCase);
                    var chip = Btn($"{gName} ({count})", () =>
                    {
                        var cur = cinemaState[tab];
                        cinemaState[tab] = (gName, cur.Sort, cur.Slide, 0);
                        Redraw();
                    });
                    chip.FontSize = 12;
                    chip.FontWeight = active ? FontWeights.Bold : FontWeights.Normal;
                    chip.Padding = new(11, 5.5, 11, 5.5);
                    chip.Margin = new(0, 0, 7, 7);
                    chip.Background = active ? Gold : Paint("#1B1F2A");
                    chip.Foreground = active ? Theme.GoldInk : Paint("#CFD4E0");
                    chip.BorderBrush = active ? Gold : Paint("#2CFFFFFF");
                    chipsWrap.Children.Add(chip);
                }

                if (truncate)
                {
                    int hidden = Math.Max(0, matching.Count - visible.Count);
                    if (hidden > 0)
                    {
                        var moreBtn = Btn(Strings.Format("cinema.show_all_genres", hidden), () =>
                        {
                            cinemaGenresExpanded[tab] = true;
                            PopulateGenreChips(cinemaGenreFilterText.GetValueOrDefault(tab, ""), true);
                            if (toggleExpandBtn != null) toggleExpandBtn.Visibility = Visibility.Visible;
                        });
                        moreBtn.FontSize = 11.5;
                        moreBtn.FontWeight = FontWeights.SemiBold;
                        moreBtn.Padding = new(11, 5.5, 11, 5.5);
                        moreBtn.Margin = new(0, 0, 7, 7);
                        moreBtn.Background = Paint("#2B231A");
                        moreBtn.Foreground = Gold;
                        moreBtn.BorderBrush = Paint("#55EDC58E");
                        chipsWrap.Children.Add(moreBtn);
                    }
                }
            }

            var headerRight = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(headerRight, Dock.Right);

            if (genreCounts.Count > 10)
            {
                var gSearchBox = new Border
                {
                    Width = 176,
                    Height = 28,
                    Background = Paint("#800D1017"),
                    BorderBrush = Paint("#33FFFFFF"),
                    BorderThickness = new(1),
                    CornerRadius = new(8),
                    Margin = new(0, 0, 8, 0)
                };
                var gSearchGrid = new Grid { Margin = new(8, 0, 6, 0) };
                var gHint = Text(Strings.Get("cinema.genre_search_hint"), 11.5, Theme.DimSoft);
                gHint.VerticalAlignment = VerticalAlignment.Center;
                gHint.IsHitTestVisible = false;
                gHint.Visibility = string.IsNullOrEmpty(filterText) ? Visibility.Visible : Visibility.Collapsed;
                var gInput = new TextBox
                {
                    Text = filterText,
                    Background = Brushes.Transparent,
                    BorderThickness = new(0),
                    FontSize = 11.5,
                    Padding = new(0),
                    VerticalContentAlignment = VerticalAlignment.Center
                };
                gInput.TextChanged += (_, _) =>
                {
                    var val = gInput.Text;
                    cinemaGenreFilterText[tab] = val;
                    gHint.Visibility = string.IsNullOrEmpty(val) ? Visibility.Visible : Visibility.Collapsed;
                    PopulateGenreChips(val, cinemaGenresExpanded.GetValueOrDefault(tab, false));
                };
                gSearchGrid.Children.Add(gHint);
                gSearchGrid.Children.Add(gInput);
                gSearchBox.Child = gSearchGrid;
                headerRight.Children.Add(gSearchBox);
            }

            if (genreCounts.Count > 12)
            {
                toggleExpandBtn = Btn(Strings.Get("cinema.collapse_genres"), () =>
                {
                    cinemaGenresExpanded[tab] = false;
                    PopulateGenreChips(cinemaGenreFilterText.GetValueOrDefault(tab, ""), false);
                    toggleExpandBtn!.Visibility = Visibility.Collapsed;
                }, "Outline");
                toggleExpandBtn.FontSize = 11;
                toggleExpandBtn.Padding = new(9, 3, 9, 3);
                toggleExpandBtn.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
                headerRight.Children.Add(toggleExpandBtn);
            }
            genreHeader.Children.Add(headerRight);

            var genreTitleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var filterIc = Icons.Create(IconKind.Filter, 14, Gold);
            filterIc.Margin = new(0, 0, 7, 0);
            genreTitleRow.Children.Add(filterIc);
            genreTitleRow.Children.Add(Text(Strings.Get("cinema.genres_title"), 13, Gold, bold: true));
            var gCountBadge = new Border
            {
                Background = Paint("#28FFFFFF"),
                CornerRadius = new(99),
                Padding = new(7, 1, 7, 1),
                Margin = new(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = Text(genreCounts.Count.ToString(), 10.5, Paint("#E0E4EE"), bold: true)
            };
            genreTitleRow.Children.Add(gCountBadge);
            genreHeader.Children.Add(genreTitleRow);

            PopulateGenreChips(filterText, expanded);
            genreStack.Children.Add(genreHeader);
            genreStack.Children.Add(chipsWrap);
            genrePanel.Child = genreStack;
            ContentStack.Children.Add(genrePanel);
        }

        if (filtered.Count == 0)
        {
            ContentStack.Children.Add(Text(Strings.Get("cinema.no_filter_match"), 15, Dim));
            return;
        }
        DrawCollectionPage(filtered, st.Page, goldAccent: true, hideHeader: true);
    }

    void DrawCollectionPage(List<Media> source, int start, bool goldAccent, bool hideHeader = false)
    {
        int cols = ComputeGridCols();
        int limit = cols * 5;
        if (start >= source.Count) start = 0;
        Shelf(TabName(tab), source.Skip(start).Take(limit), tab, cols, all: true, goldAccent: goldAccent, hideHeader: hideHeader);

        if (source.Count > limit)
        {
            var arrows = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 18, 0, 22) };
            void Jump(int offset)
            {
                if (tab is 2 or 3)
                {
                    var cur = cinemaState[tab];
                    cinemaState[tab] = (cur.Genre, cur.Sort, cur.Slide, offset);
                    Redraw();
                }
                else if (tab == 4)
                {
                    favoritesPage = offset;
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
                var prev = Btn(Icons.Label(IconKind.ChevronLeft, Strings.CleanLabel("common.prev"), 14, 12.5, goldAccent ? Gold : Lime, Brushes.White, gap: 6), () => Jump(Math.Max(0, start - limit)), "Outline");
                prev.Margin = new(0, 0, 10, 0);
                arrows.Children.Add(prev);
            }
            var pageInfo = new Border
            {
                Background = Theme.BgElevated,
                BorderBrush = Theme.LineSubtle,
                BorderThickness = new(1),
                CornerRadius = new(7),
                Padding = new(12, 6, 12, 6),
                VerticalAlignment = VerticalAlignment.Center,
                Child = Text($"{start / limit + 1} / {(source.Count + limit - 1) / limit}", 12.5, goldAccent ? Gold : Brushes.White, bold: true)
            };
            arrows.Children.Add(pageInfo);
            if (start + limit < source.Count)
            {
                var nextLabel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                nextLabel.Children.Add(Text(Strings.CleanLabel("common.next"), 12.5, Brushes.White, bold: true));
                var rIc = Icons.Create(IconKind.ChevronRight, 14, goldAccent ? Gold : Lime);
                rIc.Margin = new(6, 0, 0, 0);
                nextLabel.Children.Add(rIc);
                var next = Btn(nextLabel, () => Jump(start + limit), "Outline");
                next.Margin = new(10, 0, 0, 0);
                arrows.Children.Add(next);
            }
            ContentStack.Children.Add(arrows);
        }
    }

    FrameworkElement EmptyState(IconKind icon, Brush accent, string message, (string Label, Action Action)? cta)
    {
        var box = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 104, 0, 0) };
        var c = ((SolidColorBrush)accent).Color;
        var iconPill = new Border
        {
            Width = 76,
            Height = 76,
            CornerRadius = new(22),
            Background = new SolidColorBrush(Color.FromArgb(26, c.R, c.G, c.B)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(72, c.R, c.G, c.B)),
            BorderThickness = new(1),
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = Icons.Create(icon, 34, accent)
        };
        box.Children.Add(iconPill);
        var heading = Text(message, 20, Paint("#D6DAE4"), bold: true);
        heading.HorizontalAlignment = HorizontalAlignment.Center;
        heading.Margin = new(0, 18, 0, 16);
        box.Children.Add(heading);
        if (cta != null)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            p.Children.Add(Text(cta.Value.Label, 13.5, accent, bold: true));
            var arr = Icons.Create(IconKind.ChevronRight, 14, accent);
            arr.Margin = new(5, 1, 0, 0);
            p.Children.Add(arr);
            var b = Btn(p, cta.Value.Action, "Outline");
            b.HorizontalAlignment = HorizontalAlignment.Center;
            box.Children.Add(b);
        }
        return box;
    }

    void LiveShelf(List<Media> channels, int cols, bool showAll = false, string? customTitle = null)
    {
        var list = (showAll ? channels : channels.Take(cols)).ToList();
        if (list.Count == 0) return;

        var header = new DockPanel { Margin = new(0, showAll ? 4 : 22, 0, 12) };
        if (!showAll)
        {
            var seeAll = new StackPanel { Orientation = Orientation.Horizontal };
            seeAll.Children.Add(Text(Strings.CleanLabel("common.see_all"), 12.5, Dim, bold: true));
            var ch = Icons.Create(IconKind.ChevronRight, 14, Dim);
            ch.Margin = new(3, 1, 0, 0);
            seeAll.Children.Add(ch);
            var link = Btn(seeAll, () => Go(1));
            link.Background = Brushes.Transparent;
            link.BorderThickness = new(0);
            link.Padding = new(8, 2, 4, 2);
            DockPanel.SetDock(link, Dock.Right);
            header.Children.Add(link);
        }

        var titleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        titleRow.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = Theme.Coral, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 1, 9, 0) });
        titleRow.Children.Add(Text(customTitle ?? Strings.Get("home.live_tv"), 18.5, Brushes.White, bold: true));
        header.Children.Add(titleRow);
        ContentStack.Children.Add(header);

        var grid = new Grid { Margin = new(-5, 0, -5, 0) };
        for (int j = 0; j < cols; j++) grid.ColumnDefinitions.Add(new());
        for (int i = 0; i < list.Count; i++)
        {
            if (i % cols == 0) grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
            var m = list[i];
            var (bg, tag, logoUrl) = StationBadgeSpec(m);
            var catBrush = Theme.CategoryBrush(m.Group, Kind.Live);

            var badge = new Border { Width = 48, Height = 36, CornerRadius = new(8), Background = bg, ClipToBounds = true, VerticalAlignment = VerticalAlignment.Center, BorderBrush = Paint("#28FFFFFF"), BorderThickness = new(1) };
            var badgeGrid = new Grid();
            var fallbackTag = new TextBlock { Text = tag, Foreground = Brushes.White, FontSize = 10, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new(3, 0, 3, 0) };
            badgeGrid.Children.Add(fallbackTag);
            if (!string.IsNullOrWhiteSpace(logoUrl))
            {
                var logoImg = new Image { Stretch = Stretch.Uniform, Margin = new(3) };
                badgeGrid.Children.Add(logoImg);
                ArtworkLoader.AttachImage(logoImg, logoUrl, 96,
                    onSuccess: _ => { fallbackTag.Visibility = Visibility.Collapsed; badge.Background = Paint("#20242C"); },
                    onFallback: () => { fallbackTag.Visibility = Visibility.Visible; badge.Background = bg; });
            }
            badge.Child = badgeGrid;

            var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(10, 0, 0, 0) };
            textStack.Children.Add(Text(m.Title, 13, Brushes.White, bold: true));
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
                BorderBrush = Paint("#1CFFFFFF"),
                BorderThickness = new(1),
                CornerRadius = new(10),
                Padding = new(8, 11, 8, 11),
                Child = new DockPanel
                {
                    Children =
                    {
                        new Border { Width = 3, Height = 22, CornerRadius = new(2), Background = catBrush, Margin = new(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center },
                        row
                    }
                }
            };

            var b = Btn(card, () => OpenLiveFromHome(m), "CardButton");
            b.Margin = new(4, 0, 4, 8);
            b.ToolTip = m.Title;
            Motion.AttachCardHover(b);
            Grid.SetColumn(b, i % cols);
            Grid.SetRow(b, i / cols);
            grid.Children.Add(b);
        }
        ContentStack.Children.Add(grid);
    }

    void OpenLiveFromHome(Media m)
    {
        Go(1, m.Id);
        if (!demo) Start(m);
    }

    void EpgGuideClick(object s, RoutedEventArgs e) => OpenEpgTimeline();

    internal void OpenEpgTimeline()
    {
        CloseAllModals();
        CloseDetails(restoreUnderlying: false);
        if (!miniPlayer && current != null) StopVideo();
        Scroll.Visibility = Visibility.Hidden;
        Browse.Visibility = Visibility.Hidden;

        if (epgTimelineView == null)
        {
            epgTimelineView = new Reyvu.UI.Controls.EpgTimelineView(
                getLiveChannels: () => items.Where(x => x.Kind == Kind.Live).ToList(),
                getGuide: () => epgGuide,
                isDemoMode: () => demo,
                hasEpgSource: () => activeEpgSources.Count > 0,
                onClose: () => CloseEpgTimeline(),
                onTune: ch =>
                {
                    CloseEpgTimeline(restoreUnderlying: false);
                    OpenLiveFromHome(ch);
                },
                onRefreshEpg: () => RefreshEpgClick(this, new()),
                pillStyle: (Style)FindResource("M3PillButton"),
                primaryStyle: (Style)FindResource("Primary"),
                outlineStyle: (Style)FindResource("Outline"));
            EpgGuideLayer.Children.Add(epgTimelineView);
        }

        vm.Heading = Strings.Get("epg_grid.open_btn");
        epgTimelineView.Refresh();
        EpgGuideLayer.Visibility = Visibility.Visible;
        Motion.FadeIn(EpgGuideLayer, 170);
    }

    internal void CloseEpgTimeline(bool restoreUnderlying = true)
    {
        if (EpgGuideLayer.Visibility != Visibility.Visible) return;
        EpgGuideLayer.Visibility = Visibility.Collapsed;
        if (restoreUnderlying)
        {
            UpdateHeadingChrome();
            if (tab == 1 || Search.Text.Trim().Length > 0)
            {
                Browse.Visibility = Visibility.Visible;
                Scroll.Visibility = Visibility.Collapsed;
            }
            else
            {
                Browse.Visibility = Visibility.Collapsed;
                Scroll.Visibility = Visibility.Visible;
            }
        }
    }

    void Shelf(
        string title,
        IEnumerable<Media> source,
        int target,
        int cols,
        bool all = false,
        bool goldAccent = false,
        bool hideHeader = false,
        IconKind? sectionIcon = null,
        Brush? sectionAccent = null,
        bool allowRemoveHistory = false)
    {
        var list = (all ? source : source.Take(cols)).ToList();
        if (list.Count == 0) return;

        var accent = sectionAccent ?? (goldAccent ? Gold : Lime);

        if (!hideHeader)
        {
            var header = new DockPanel { Margin = new(0, 22, 0, 12) };
            if (!all)
            {
                var seeAll = new StackPanel { Orientation = Orientation.Horizontal };
                seeAll.Children.Add(Text(Strings.CleanLabel("common.see_all"), 12.5, Dim, bold: true));
                var ch = Icons.Create(IconKind.ChevronRight, 14, accent);
                ch.Margin = new(3, 1, 0, 0);
                seeAll.Children.Add(ch);
                var link = Btn(seeAll, () => Go(target));
                link.Background = Brushes.Transparent;
                link.BorderThickness = new(0);
                link.Padding = new(8, 2, 4, 2);
                DockPanel.SetDock(link, Dock.Right);
                header.Children.Add(link);
            }
            var hRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (sectionIcon.HasValue)
            {
                var ic = Icons.Create(sectionIcon.Value, 17, accent);
                ic.Margin = new(0, 0, 8, 0);
                hRow.Children.Add(ic);
            }
            hRow.Children.Add(Text(title, 18.5, Brushes.White, bold: true));
            header.Children.Add(hRow);
            ContentStack.Children.Add(header);
        }

        var grid = new Grid { Margin = new(-5, 0, -5, 0) };
        for (int j = 0; j < cols; j++) grid.ColumnDefinitions.Add(new());
        double availWidth = Math.Max(600, ActualWidth - (RailCol.Width.Value + 54));
        double cardW = availWidth / cols - 14;
        var staggerTargets = new List<FrameworkElement>(Math.Min(list.Count, 12));

        for (int i = 0; i < list.Count; i++)
        {
            if (i % cols == 0) grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
            var m = list[i];
            bool resumeCard = target == 5;
            bool live = m.Kind == Kind.Live;
            bool wide = resumeCard || live;

            var cardContainer = PosterCard.Build(new PosterCard.Options(
                Media: m,
                Wide: wide,
                GoldAccent: goldAccent,
                ResumeCard: resumeCard,
                IsFavorite: favSnapshot.Contains(m.SeriesId.Length > 0 ? m.SeriesId : m.Id),
                IsCompleted: resumeCard && IsCompletedFast(m),
                ProgressRatio: resumeCard ? ProgressRatio(m) : 0,
                Subtitle: resumeCard ? ResumeSubtitle(m) : m.Caption,
                AllowRemoveHistory: allowRemoveHistory,
                CreateArtHost: CreateArtHost,
                CardButtonStyle: (Style)FindResource(goldAccent ? "CinemaCardButton" : "CardButton"),
                IconButtonStyle: (Style)FindResource("IconButton"),
                OnPrimary: item =>
                {
                    if (item.Kind == Kind.Live) OpenLiveFromHome(item);
                    else if (resumeCard) Open(item);
                    else ShowDetails(item);
                },
                OnPlay: item =>
                {
                    if (item.Kind == Kind.Live) OpenLiveFromHome(item);
                    else Open(item);
                },
                OnDetails: ShowDetails,
                OnToggleFavorite: ToggleCardFavorite,
                OnRemoveHistory: allowRemoveHistory ? item =>
                {
                    if (item.Kind == Kind.Series)
                    {
                        string parent = item.SeriesId.Length > 0 ? item.SeriesId : item.Id;
                        db.RemoveSeriesHistory(parent, episodes.Values.Concat(m3uSeriesEpisodes.Values.SelectMany(x => x))
                            .Concat(items).Where(x => x.SeriesId == parent).Select(x => x.Id));
                    }
                    else db.RemoveFromHistory(item.Id);
                    Redraw(preserveScroll: true, scrollOffset: Scroll.VerticalOffset, animatePage: false);
                } : null));

            cardContainer.Margin = new(6, 0, 6, 12);
            Grid.SetColumn(cardContainer, i % cols);
            Grid.SetRow(cardContainer, i / cols);
            grid.Children.Add(cardContainer);
            if (staggerTargets.Count < 12) staggerTargets.Add(cardContainer);
        }
        ContentStack.Children.Add(grid);
        Motion.AnimateStaggerCards(staggerTargets, 12);
    }

    FrameworkElement CinemaHero(List<Media> slides, int idx)
    {
        var hero = new HeroShowcase(
            slides,
            idx,
            cinemaAccent: true,
            demoMode: demo,
            createArtHost: CreateArtHost,
            hasProgress: m => ProgressRatio(m) > 0,
            isFavorite: m => favSnapshot.Contains(m.Id),
            onPlay: Open,
            onDetails: ShowDetails,
            onToggleFav: ToggleCardFavorite,
            onAmbientColor: ApplyAmbientColor,
            primaryStyle: (Style)FindResource("GoldPrimary"),
            outlineStyle: (Style)FindResource("Outline"),
            onSlideChanged: i =>
            {
                var cur = cinemaState[tab];
                cinemaState[tab] = (cur.Genre, cur.Sort, i, cur.Page);
            });
        activeHero = hero;
        return hero;
    }

    void SetupBrowse(bool isSearch)
    {
        BrowseTitle.Text = isSearch ? Strings.Get("browse.results") : Strings.Get("browse.channels");
        ChannelSearchBox.Visibility = isSearch ? Visibility.Collapsed : Visibility.Visible;
        SearchKindChips.Visibility = isSearch ? Visibility.Visible : Visibility.Collapsed;
        if (isSearch) RenderSearchKindChips();
        UpdateEpgIndicators();

        var allLabel = Strings.Get("common.all");
        var kindFiltered = isSearch && searchKindFilter != null
            ? subset.Where(x => x.Kind == searchKindFilter.Value).ToList()
            : subset;
        var groupNames = kindFiltered.Select(x => x.Group).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().Order(Strings.CurrentCulture.CompareInfo.GetStringComparer(CompareOptions.IgnoreCase)).ToList();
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

    void RenderSearchKindChips()
    {
        SearchKindChips.Children.Clear();
        (Kind? Kind, string LabelKey, Brush ActiveBg, Brush ActiveFg)[] defs =
        [
            (null, "list.filter_all", Theme.Cyan, Paint("#0B1620")),
            (Kind.Live, "list.filter_live", Theme.Lime, Theme.LimeInk),
            (Kind.Movie, "list.filter_movies", Gold, Theme.GoldInk),
            (Kind.Series, "list.filter_series", Paint("#EC4899"), Brushes.White)
        ];
        foreach (var (kind, key, activeBg, activeFg) in defs)
        {
            var k = kind;
            int cnt = k == null ? subset.Count : subset.Count(m => m.Kind == k.Value);
            bool selected = searchKindFilter == k;
            var chip = Btn($"{Strings.Get(key)} ({cnt})", () =>
            {
                searchKindFilter = k;
                searchResultLimit = SearchResultPageSize;
                SetupBrowse(isSearch: true);
            });
            chip.FontSize = 11;
            chip.FontWeight = selected ? FontWeights.Bold : FontWeights.SemiBold;
            chip.Padding = new(8, 4, 8, 4);
            chip.Margin = new(0, 0, 5, 5);
            chip.IsEnabled = k == null || cnt > 0;
            chip.Opacity = chip.IsEnabled ? 1.0 : 0.45;
            chip.Background = selected ? activeBg : Paint("#171A21");
            chip.Foreground = selected ? activeFg : Paint("#B6BCC8");
            chip.BorderBrush = selected ? activeBg : Paint("#333845");
            SearchKindChips.Children.Add(chip);
        }
    }

    void RenderGroupChips(List<string> groups, string allLabel)
    {
        GroupChips.Children.Clear();
        bool isLive = Search.Text.Trim().Length == 0 && tab == 1;
        if (isLive)
        {
            (string Token, string Label, IconKind Icon, Brush ActiveBg)[] quick =
            [
                ("favorites", Strings.Get("live.filter_favorites"), IconKind.HeartFilled, Theme.Coral),
                ("recent", Strings.Get("live.filter_recent"), IconKind.Clock, Theme.Cyan)
            ];
            foreach (var q in quick)
            {
                string token = q.Token;
                bool selected = liveQuickFilter == token;
                var qChip = Btn(Icons.Label(q.Icon, q.Label, 11, 11,
                    selected ? Brushes.White : Theme.DimSoft,
                    selected ? Brushes.White : Paint("#B8BDC9"),
                    bold: selected, gap: 4), () =>
                {
                    liveQuickFilter = selected ? "all" : token;
                    RenderGroupChips(groups, allLabel);
                    ApplyGroup();
                });
                qChip.Padding = new(8, 4.5, 9, 4.5);
                qChip.Margin = new(0, 0, 5, 5);
                qChip.Background = selected ? q.ActiveBg : Paint("#171A21");
                qChip.BorderBrush = selected ? q.ActiveBg : Paint("#333845");
                GroupChips.Children.Add(qChip);
            }
        }
        foreach (var g in groups)
        {
            string cat = g;
            bool selected = liveQuickFilter == "all" && string.Equals(activeChannelGroup, cat, StringComparison.OrdinalIgnoreCase);
            var chip = Btn(cat == Catalog.AllGroupToken ? allLabel : cat, () =>
            {
                liveQuickFilter = "all";
                activeChannelGroup = cat;
                RenderGroupChips(groups, allLabel);
                ApplyGroup();
            });
            chip.FontSize = 11.5;
            chip.Padding = new(9, 5, 9, 5);
            chip.Margin = new(0, 0, 5, 5);
            chip.Background = selected ? Lime : Paint("#171A21");
            chip.Foreground = selected ? Theme.LimeInk : Paint("#B8BDC9");
            chip.BorderBrush = selected ? Lime : Paint("#333845");
            GroupChips.Children.Add(chip);
        }
    }

    void RowFavClick(object s, RoutedEventArgs e)
    {
        e.Handled = true;
        if (s is not FrameworkElement fe || fe.Tag is not string id) return;
        db.Toggle(id);
        bool nowFav = db.Ids(true).Contains(id);
        if (nowFav) favSnapshot.Add(id);
        else favSnapshot.Remove(id);
        var row = currentRows.FirstOrDefault(r => r.Media.Id == id);
        if (row != null) row.IsFavorite = nowFav;
        ShowToast(Strings.Get(nowFav ? "toast.added_list" : "toast.removed_list"),
            nowFav ? IconKind.HeartFilled : IconKind.Heart,
            nowFav ? Theme.Coral : Theme.Dim);
    }

    void ApplyGroup()
    {
        channelSearchDebounce.Stop();
        bool isSearch = Search.Text.Trim().Length > 0;
        var allLabel = Strings.Get("common.all");
        string group = Groups.Visibility == Visibility.Visible && Groups.SelectedItem is string s
            ? (s == allLabel ? Catalog.AllGroupToken : s)
            : activeChannelGroup;

        List<Media> filtered;
        if (isSearch)
        {
            var baseList = searchKindFilter == null ? subset : subset.Where(x => x.Kind == searchKindFilter.Value);
            filtered = Catalog.IsAllGroup(group)
                ? baseList.ToList()
                : baseList.Where(x => string.Equals(x.Group, group, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        else if (liveQuickFilter == "favorites")
        {
            filtered = Catalog.FilterChannels(subset.Where(m => favSnapshot.Contains(m.Id)), Catalog.AllGroupToken, ChannelSearch.Text, m => CurrentProgramTitle(m), searchIndex);
        }
        else if (liveQuickFilter == "recent")
        {
            var recentIds = db.Ids(false);
            var map = subset.DistinctBy(m => m.Id).ToDictionary(m => m.Id);
            filtered = Catalog.FilterChannels(recentIds.Where(map.ContainsKey).Select(id => map[id]),
                Catalog.AllGroupToken, ChannelSearch.Text, m => CurrentProgramTitle(m), searchIndex);
        }
        else
        {
            filtered = Catalog.FilterChannels(subset, group, ChannelSearch.Text, m => CurrentProgramTitle(m), searchIndex);
        }

        int totalCount = filtered.Count;
        ChannelCount.Text = totalCount.ToString("N0", Strings.CurrentCulture);

        int renderCount = isSearch ? Math.Min(totalCount, searchResultLimit) : totalCount;
        bool capped = isSearch && totalCount > renderCount;
        if (isSearch && searchKindFilter == null && totalCount > renderCount)
            filtered = Catalog.SelectBalancedPage(filtered, renderCount);
        SearchCapNote.Visibility = capped ? Visibility.Visible : Visibility.Collapsed;
        SearchShowMoreBtn.Visibility = capped ? Visibility.Visible : Visibility.Collapsed;
        if (capped)
            SearchCapNote.Text = Strings.Format("search.results_capped", renderCount, totalCount);

        var nowUtc = DateTimeOffset.UtcNow;
        var rows = new List<ChannelRow>(renderCount);
        ChannelRow? playingRow = null;
        string? curId = current?.Id;
        bool useEpg = !demo && epgGuide.HasData;
        bool animEq = !Motion.ReducedMotion;
        for (int i = 0; i < renderCount; i++)
        {
            var m = filtered[i];
            var (bg, tag, logoUrl) = StationBadgeSpec(m);
            string caption = m.Kind == Kind.Live ? LiveRowSubtitle(m, nowUtc, useEpg) : m.Caption;
            string kindName = m.Kind == Kind.Live ? Strings.Get("common.live_name") : m.Kind == Kind.Movie ? Strings.Get("common.movie_name") : Strings.Get("common.series_name");
            string sub = isSearch
                ? $"{kindName}{(string.IsNullOrWhiteSpace(caption) ? "" : " · " + caption)}"
                : caption;
            bool isPlaying = curId != null && curId == m.Id;
            var (progVis, progLen, remLen, remTxt) = ComputeEpgRowProgress(m, nowUtc, useEpg);
            var row = new ChannelRow
            {
                Media = m,
                IndexLabel = (i + 1).ToString("D2"),
                Subtitle = sub,
                BadgeBg = bg,
                BadgeText = tag,
                LogoUrl = logoUrl,
                PlayingVisibility = isPlaying ? Visibility.Visible : Visibility.Collapsed,
                EpgProgressVisibility = progVis,
                EpgProgressLength = progLen,
                EpgRemainingLength = remLen,
                RemainingText = remTxt,
                IsFavorite = favSnapshot.Contains(m.Id),
                AnimateEqualizer = animEq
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

    (Visibility Vis, GridLength Prog, GridLength Rem, string Txt) ComputeEpgRowProgress(Media m, DateTimeOffset nowUtc, bool useEpg)
    {
        if (!useEpg || m.Kind != Kind.Live)
            return (Visibility.Collapsed, new(0, GridUnitType.Star), new(1, GridUnitType.Star), "");
        var nn = epgGuide.GetNowNext(m, nowUtc);
        if (nn.Now is null)
            return (Visibility.Collapsed, new(0, GridUnitType.Star), new(1, GridUnitType.Star), "");
        double total = Math.Max(1, (nn.Now.StopUtc - nn.Now.StartUtc).TotalSeconds);
        double elapsed = Math.Clamp((nowUtc - nn.Now.StartUtc).TotalSeconds, 0, total);
        double ratio = Math.Clamp(elapsed / total, 0.03, 0.99);
        int leftMin = Math.Max(1, (int)Math.Ceiling((nn.Now.StopUtc - nowUtc).TotalMinutes));
        return (Visibility.Visible, new(ratio, GridUnitType.Star), new(Math.Max(0.01, 1.0 - ratio), GridUnitType.Star), Strings.Format("live.min_left_fmt", leftMin));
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
            var (vis, pLen, rLen, rTxt) = ComputeEpgRowProgress(r.Media, nowUtc, useEpg);
            if (r.EpgProgressVisibility != vis) r.EpgProgressVisibility = vis;
            if (vis == Visibility.Visible)
            {
                r.EpgProgressLength = pLen;
                r.EpgRemainingLength = rLen;
                if (!string.Equals(r.RemainingText, rTxt, StringComparison.Ordinal)) r.RemainingText = rTxt;
            }
        }
    }

    Media? SelectedBrowseMedia() => Rows.SelectedItem is ChannelRow row ? row.Media : null;

    void Filter(object sender, SelectionChangedEventArgs e)
    {
        if (!reset)
        {
            var allLabel = Strings.Get("common.all");
            activeChannelGroup = Groups.SelectedItem is string s && s != allLabel ? s : Catalog.AllGroupToken;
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
            else if (current == null)
            {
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
        rightBtns.Children.Add(Btn(Icons.Label(demo ? IconKind.Plus : IconKind.PlayFilled,
            Strings.CleanLabel(demo ? "rail.add_source" : "common.watch"), 14, 13, Theme.LimeInk, Theme.LimeInk, bold: true, filled: !demo, gap: 7),
            () => Open(m), "Primary"));
        bool isFav = db.Ids(true).Contains(m.Id);
        var favBtn = Btn(Icons.Label(isFav ? IconKind.BookmarkFilled : IconKind.Bookmark,
            Strings.CleanLabel(isFav ? "common.in_list" : "common.add_list"), 14, 13,
            isFav ? Theme.Amber : Brushes.White, isFav ? Theme.Amber : Brushes.White, gap: 7),
            () =>
            {
                db.Toggle(m.Id);
                bool nowFav = db.Ids(true).Contains(m.Id);
                ShowToast(Strings.Get(nowFav ? "toast.added_list" : "toast.removed_list"),
                    nowFav ? IconKind.BookmarkFilled : IconKind.Bookmark,
                    nowFav ? Theme.Amber : Theme.Dim);
                Preview(m);
            }, "Outline");
        favBtn.Margin = new(10, 0, 0, 0);
        rightBtns.Children.Add(favBtn);
        head.Children.Add(rightBtns);

        var nowUtc = DateTimeOffset.UtcNow;
        var nowNext = !demo && epgGuide.HasData ? epgGuide.GetNowNext(m, nowUtc) : new EpgNowNext(null, null);
        var epgNow = nowNext.Now;
        var epgNext = nowNext.Next;

        var leftHead = new StackPanel();
        var onAirKicker = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        onAirKicker.Children.Add(new Ellipse { Width = 7, Height = 7, Fill = Theme.Coral, Margin = new(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center });
        onAirKicker.Children.Add(Text(epgNow != null || demo ? Strings.Get("live.on_air") : Strings.Get("live.live_channel"), 11, Theme.Coral, bold: true));
        leftHead.Children.Add(onAirKicker);

        string mainTitle = epgNow?.Title ?? (!string.IsNullOrWhiteSpace(m.Show) ? m.Show : m.Title);
        var big = Text(mainTitle, 32, Brushes.White, bold: true);
        big.Margin = new(0, 4, 0, 5);
        leftHead.Children.Add(big);
        string timeMeta = epgNow != null ? EpgGuide.FormatRange(epgNow) : (demo ? "20.00–21.00" : "");
        string meta = string.Join("  ·  ", new[] { m.Title, m.Group, timeMeta, epgNow?.Category ?? "" }.Where(x => !string.IsNullOrWhiteSpace(x)));
        leftHead.Children.Add(Text(meta, 13, Paint("#B0B5C0")));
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

        var stageGrid = CreateArtHost(m, 370, 1280, wide: true, cinemaAccent: false, radius: 11, showCenterMark: false);
        var screen = new Border
        {
            Height = 370,
            CornerRadius = new(11),
            BorderBrush = Paint("#38FFFFFF"),
            BorderThickness = new(1),
            ClipToBounds = true,
            Cursor = Cursors.Hand,
            Child = stageGrid
        };
        screen.MouseLeftButtonUp += (_, _) => Open(m);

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
            BorderBrush = Paint("#55FF5A67"),
            BorderThickness = new(1),
            CornerRadius = new(5),
            Padding = new(9, 4, 9, 4),
            VerticalAlignment = VerticalAlignment.Center
        };
        var onAirRow = new StackPanel { Orientation = Orientation.Horizontal };
        var previewPulse = new Ellipse { Width = 6, Height = 6, Fill = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 6, 0) };
        Motion.StartPulse(previewPulse);
        onAirRow.Children.Add(previewPulse);
        onAirRow.Children.Add(Text(Strings.Get("common.live_badge"), 10.5, Brushes.White, bold: true));
        onAir.Child = onAirRow;
        DockPanel.SetDock(onAir, Dock.Right);
        topDock.Children.Add(onAir);

        var (bg, tag, logoUrl) = StationBadgeSpec(m);
        var bugRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var bugBadge = new Border { Width = 32, Height = 24, CornerRadius = new(5), Background = bg, Margin = new(0, 0, 9, 0), ClipToBounds = true };
        var bugGrid = new Grid();
        var bugTag = new TextBlock { Text = tag, Foreground = Brushes.White, FontSize = 8.5, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        bugGrid.Children.Add(bugTag);
        if (!string.IsNullOrWhiteSpace(logoUrl))
        {
            var bugImg = new Image { Stretch = Stretch.Uniform, Margin = new(2) };
            bugGrid.Children.Add(bugImg);
            ArtworkLoader.AttachImage(bugImg, logoUrl, 96,
                onSuccess: _ => { bugTag.Visibility = Visibility.Collapsed; bugBadge.Background = Paint("#20242C"); },
                onFallback: () => { bugTag.Visibility = Visibility.Visible; bugBadge.Background = bg; });
        }
        bugBadge.Child = bugGrid;
        bugRow.Children.Add(bugBadge);
        bugRow.Children.Add(Text(m.Title, 13.5, Brushes.White, bold: true));
        topDock.Children.Add(bugRow);
        topBar.Child = topDock;
        stageGrid.Children.Add(topBar);

        var playCircle = new Border
        {
            Width = 68,
            Height = 68,
            CornerRadius = new(34),
            Background = Paint("#B814171E"),
            BorderBrush = Lime,
            BorderThickness = new(2),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = Icons.Create(IconKind.PlayFilled, 24, Lime, filled: true)
        };
        ((FrameworkElement)playCircle.Child).Margin = new(3, 0, 0, 0);
        Motion.AttachCardHover(playCircle);
        stageGrid.Children.Add(playCircle);

        var bottomBar = new Border
        {
            VerticalAlignment = VerticalAlignment.Bottom,
            Padding = new(16, 22, 16, 12),
            Background = new LinearGradientBrush(Color.FromArgb(0, 9, 10, 12), Color.FromArgb(228, 9, 10, 12), 90)
        };
        bottomBar.Child = Text(demo ? Strings.Get("live.preview_demo_banner") : Strings.Get("live.preview_play_banner"), 11, Paint("#D0D5E0"), bold: true);
        stageGrid.Children.Add(bottomBar);
        root.Children.Add(screen);

        if (demo && Demo.UpcomingShows.TryGetValue(m.Group, out var next))
        {
            var guideHead = new DockPanel { Margin = new(0, 22, 0, 12) };
            var dateRow = Icons.Label(IconKind.Calendar, Strings.Get("live.today_demo"), 13, 12, Theme.DimSoft, Paint("#B0B5C0"), bold: false, gap: 6);
            DockPanel.SetDock(dateRow, Dock.Right);
            guideHead.Children.Add(dateRow);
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
                    Background = Paint(sl.Current ? "#222E1E" : "#181C23"),
                    BorderBrush = Paint(sl.Current ? "#446036" : "#282D38"),
                    BorderThickness = new(1),
                    CornerRadius = new(8),
                    Padding = new(13, 11, 13, 13),
                    Margin = new(i == 0 ? 0 : 4, 0, i == 2 ? 0 : 4, 0)
                };
                var sp = new StackPanel();
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 0, 0, 6) };
                row.Children.Add(Text(sl.Time, 12, sl.Current ? Lime : Paint("#B0B5C0"), bold: true));
                if (sl.Badge != null)
                {
                    var bText = Text("   " + sl.Badge, 10, Theme.Coral, bold: true);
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
                var st = Text(epgStatusText, 12, !string.IsNullOrWhiteSpace(epgErrorText) && !epgGuide.HasData ? Theme.Coral : Paint("#B0B5C0"));
                st.VerticalAlignment = VerticalAlignment.Center;
                st.Margin = new(0, 0, 10, 0);
                rightTools.Children.Add(st);
            }
            else
            {
                var tzText = Text(tzLabel, 12, Paint("#B0B5C0"));
                tzText.VerticalAlignment = VerticalAlignment.Center;
                tzText.Margin = new(0, 0, 10, 0);
                rightTools.Children.Add(tzText);
            }

            bool hasEpgSrc = activeEpgSources.Count > 0;
            var guideBtn = Btn(Icons.Label(IconKind.Calendar, Strings.Get("epg_grid.open_btn"), 13, 12, Theme.Cyan, Brushes.White, bold: true, gap: 6),
                () => OpenEpgTimeline(), "Outline");
            guideBtn.Padding = new(10, 5, 10, 5);
            guideBtn.Margin = new(0, 0, 8, 0);
            rightTools.Children.Add(guideBtn);

            var refreshBtn = Btn(Icons.Label(hasEpgSrc ? IconKind.Refresh : IconKind.Plus,
                Strings.CleanLabel(hasEpgSrc ? "live.refresh_guide" : "live.add_epg"), 13, 12, Gold, Brushes.White, bold: true, gap: 6),
                () => RefreshEpgClick(this, new()), "Outline");
            refreshBtn.Padding = new(10, 5, 10, 5);
            refreshBtn.IsEnabled = !epgLoading;
            rightTools.Children.Add(refreshBtn);

            guideHead.Children.Add(rightTools);
            var gTitle = Icons.Label(IconKind.Calendar, Strings.Get("live.schedule_title"), 16, 17, Theme.Cyan, Brushes.White, bold: true, gap: 8);
            guideHead.Children.Add(gTitle);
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
                        Background = Paint(isNow ? "#222E1E" : "#181C23"),
                        BorderBrush = Paint(isNow ? "#446036" : "#262B36"),
                        BorderThickness = new(1),
                        CornerRadius = new(8),
                        Padding = new(14, 10, 14, 11),
                        Margin = new(0, 0, 0, 7)
                    };
                    var sp = new StackPanel();
                    var topRow = new DockPanel { Margin = new(0, 0, 0, 4) };
                    if (isNow)
                    {
                        var liveTag = Text(Strings.Get("live.on_air_tag"), 10, Theme.Coral, bold: true);
                        liveTag.VerticalAlignment = VerticalAlignment.Center;
                        DockPanel.SetDock(liveTag, Dock.Right);
                        topRow.Children.Add(liveTag);
                    }
                    else if (!string.IsNullOrWhiteSpace(p.Category))
                    {
                        var catTag = Text(p.Category, 11, Theme.CategoryBrush(p.Category, Kind.Live));
                        catTag.VerticalAlignment = VerticalAlignment.Center;
                        DockPanel.SetDock(catTag, Dock.Right);
                        topRow.Children.Add(catTag);
                    }
                    topRow.Children.Add(Text(EpgGuide.FormatRange(p), 12, isNow ? Lime : Paint("#B0B5C0"), bold: true));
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
                    Background = Paint("#171A21"),
                    BorderBrush = Paint("#282D38"),
                    BorderThickness = new(1),
                    CornerRadius = new(8),
                    Padding = new(14, 11, 14, 11),
                    Child = Icons.Label(IconKind.Info, msg, 14, 12.5, Theme.Cyan, Dim, bold: false, gap: 9)
                };
                root.Children.Add(hintBar);
            }
        }

        return root;
    }

    FrameworkElement NonLivePreview(Media m)
    {
        bool isSeriesGroup = m.Kind == Kind.Series && !demo &&
            (m.Url.Contains("action=get_series_info", StringComparison.OrdinalIgnoreCase) || m3uSeriesEpisodes.ContainsKey(m.Id));
        var artHost = CreateArtHost(m, 350, 1280, wide: true, cinemaAccent: true, radius: 15, showCenterMark: false);
        var outer = new Border
        {
            Height = 350,
            CornerRadius = new(15),
            BorderBrush = Paint("#36EDC58E"),
            BorderThickness = new(1),
            ClipToBounds = true,
            VerticalAlignment = VerticalAlignment.Top
        };
        var panel = new Grid();
        ApplyRoundedClip(panel, 17);
        panel.Children.Add(artHost);
        panel.Children.Add(new Border
        {
            Background = new LinearGradientBrush(Color.FromArgb(242, 16, 14, 18), Color.FromArgb(28, 16, 14, 18), 0),
            IsHitTestVisible = false
        });
        var box = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(32) };
        box.Children.Add(Text(m.Kind == Kind.Series ? Strings.Get("common.series_label") : Strings.Get("common.movie_label"), 11.5, Gold, bold: true));
        var h = Text(m.Title, 38, Brushes.White, bold: true);
        h.Margin = new(0, 6, 0, 6);
        box.Children.Add(h);
        var metaStrip = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        if (m.HasRating)
        {
            var imdbRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var star = Icons.Create(IconKind.StarFilled, 11, Paint("#F5C518"), filled: true);
            star.Margin = new(0, 0, 4, 0);
            imdbRow.Children.Add(star);
            imdbRow.Children.Add(Text(Strings.Format("common.imdb_badge", m.RatingText), 11.5, Paint("#FFF4CC"), bold: true));
            metaStrip.Children.Add(new Border
            {
                Background = Paint("#D9181510"),
                BorderBrush = Paint("#77F5C518"),
                BorderThickness = new(1),
                CornerRadius = new(99),
                Padding = new(9, 2.5, 10, 2.5),
                Margin = new(0, 0, 10, 0),
                Child = imdbRow
            });
        }
        var metaTxt = Text(!string.IsNullOrWhiteSpace(m.MetaLine) ? m.MetaLine : m.Caption, 14, Paint("#E2E4EA"));
        metaTxt.VerticalAlignment = VerticalAlignment.Center;
        metaStrip.Children.Add(metaTxt);
        box.Children.Add(metaStrip);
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
        actions.Children.Add(Btn(Icons.Label(isSeriesGroup ? IconKind.Layers : IconKind.PlayFilled,
            Strings.CleanLabel(isSeriesGroup ? "common.episodes" : "common.watch"), 14, 13, Theme.GoldInk, Theme.GoldInk, bold: true, filled: !isSeriesGroup, gap: 7),
            () => Open(m), "GoldPrimary"));
        var detail = Btn(Icons.Label(IconKind.Info, Strings.CleanLabel("common.details"), 14, 13, Brushes.White, Brushes.White, gap: 7), () => ShowDetails(m), "Outline");
        detail.Margin = new(10, 0, 0, 0);
        actions.Children.Add(detail);
        bool isFav = db.Ids(true).Contains(m.Id);
        var fav = Btn(Icons.Label(isFav ? IconKind.BookmarkFilled : IconKind.Bookmark,
            Strings.CleanLabel(isFav ? "common.in_list" : "common.add_list"), 14, 13,
            isFav ? Theme.Amber : Brushes.White, isFav ? Theme.Amber : Brushes.White, gap: 7),
            () => { db.Toggle(m.Id); Preview(m); });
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
