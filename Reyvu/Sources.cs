using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Microsoft.Win32;
using Reyvu.Core;
using Reyvu.UI;
using Media = Reyvu.Core.Media;

namespace Reyvu;

public partial class MainWindow
{
    string Config => System.IO.Path.Combine(folder, "source.dat");
    CancellationTokenSource? load;
    CancellationTokenSource? epgLoad;
    EpgGuide epgGuide = EpgGuide.Empty;
    List<string> activeEpgSources = [];
    Dictionary<string, List<Media>> m3uSeriesEpisodes = [];
    SourceConfig? activeSourceConfig;
    bool activeSourceRemembered;
    Uri? activeSourceOrigin;
    int epgVersion;
    int detailsVersion;
    bool epgLoading;
    string epgStatusText = "";
    string? epgErrorText;

    sealed record ModalEntry(string? Tag, Border Card, TaskCompletionSource<bool> Tcs, bool DismissOnScrim);
    readonly List<ModalEntry> modalStack = [];
    bool videoHiddenForModal;
    Media? activeDetailMedia;
    bool detailReturnToBrowse;
    bool detailFavoritesChanged;

    internal bool IsModalOpen => modalStack.Count > 0;
    internal bool IsDetailsOpen => InlineDetailLayer.Visibility == Visibility.Visible;

    static bool IsNonBlockingModalTag(string? tag) => tag is "settings" or "source" or "shortcuts" or "epg" or "quick_setup";

    Border? quickSetupCard;
    readonly Dictionary<VideoEnhancementFeature, CheckBox> quickSetupChecks = [];
    readonly Dictionary<VideoEnhancementFeature, TextBlock> quickSetupReasons = [];
    Button? quickSetupSaveBtn;
    Action<bool>? quickSetupCloseAction;

    internal Border? QuickSetupCardForTest => quickSetupCard;
    internal IReadOnlyDictionary<VideoEnhancementFeature, CheckBox> QuickSetupChecksForTest => quickSetupChecks;
    internal IReadOnlyDictionary<VideoEnhancementFeature, TextBlock> QuickSetupReasonsForTest => quickSetupReasons;
    internal void ConfirmQuickSetupForTest() => quickSetupCloseAction?.Invoke(true);
    internal void CancelQuickSetupForTest() => quickSetupCloseAction?.Invoke(false);

    void UpdateModalBounds()
    {
        double maxW = Math.Max(360, ActualWidth - 48);
        double maxH = Math.Max(260, ActualHeight - 96);
        foreach (var entry in modalStack)
        {
            entry.Card.MaxWidth = maxW;
            entry.Card.MaxHeight = maxH;
        }
    }

    Task<bool> ShowModalAsync(
        string title,
        UIElement body,
        double width = 540,
        IconKind titleIcon = IconKind.Sparkles,
        Brush? accent = null,
        string? tag = null,
        bool dismissOnScrim = true,
        bool toggleIfSame = true,
        Action<Action<bool>>? wireClose = null,
        Func<bool>? onEnter = null)
    {
        if (IsNonBlockingModalTag(tag) && modalStack.Count > 0)
        {
            var top = modalStack[^1];
            if (toggleIfSame && top.Tag == tag)
            {
                CloseTopModal(false);
                return Task.FromResult(false);
            }
            if (IsNonBlockingModalTag(top.Tag))
                CloseTopModal(false);
        }

        var acc = accent ?? Lime;
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        var card = new Border
        {
            Width = width,
            MaxWidth = Math.Max(360, ActualWidth - 48),
            MaxHeight = Math.Max(260, ActualHeight - 96),
            CornerRadius = new CornerRadius(18),
            Background = Paint("#F2121621"),
            BorderBrush = Theme.SpecularBorder,
            BorderThickness = new Thickness(1),
            ClipToBounds = true,
            Effect = new DropShadowEffect
            {
                BlurRadius = 36,
                ShadowDepth = 10,
                Opacity = 0.55,
                Color = Colors.Black
            }
        };
        ApplyRoundedClip(card, 18);

        var shell = new Grid();
        shell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(46) });
        shell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var entry = new ModalEntry(tag, card, tcs, dismissOnScrim);

        var bar = new Border
        {
            Background = Paint("#78161B28"),
            BorderBrush = Theme.LineSubtle,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(18, 0, 10, 0)
        };
        var barDock = new DockPanel();
        var closeBtn = new Button
        {
            Style = (Style)FindResource("TitleBarCloseButton"),
            Width = 34,
            Height = 28,
            Content = Icons.Create(IconKind.Close, 12, Paint("#F0F2F8")),
            ToolTip = Strings.Get("titlebar.close")
        };
        closeBtn.Click += (_, _) => CloseModalEntry(entry, false);
        DockPanel.SetDock(closeBtn, Dock.Right);
        barDock.Children.Add(closeBtn);

        var titleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var iconEl = Icons.Create(titleIcon, 15, acc);
        iconEl.Margin = new Thickness(0, 0, 9, 0);
        titleStack.Children.Add(iconEl);
        titleStack.Children.Add(Text(title, 13.5, Paint("#EEF1F8"), bold: true));
        barDock.Children.Add(titleStack);
        bar.Child = barDock;
        Grid.SetRow(bar, 0);
        shell.Children.Add(bar);

        var contentHost = new Border { Child = body };
        Grid.SetRow(contentHost, 1);
        shell.Children.Add(contentHost);

        card.Child = shell;

        card.PreviewKeyDown += (_, ke) =>
        {
            if (ke.Key != Key.Enter || onEnter == null) return;
            if (ke.OriginalSource is DependencyObject dep)
            {
                var cur = dep;
                while (cur != null && cur != card)
                {
                    if (cur is ButtonBase or ComboBox or ComboBoxItem) return;
                    cur = VisualTreeHelper.GetParent(cur);
                }
            }
            if (onEnter()) ke.Handled = true;
        };

        wireClose?.Invoke(result => CloseModalEntry(entry, result));

        if (modalStack.Count == 0 && Playback.Visibility == Visibility.Visible && VideoSurface.Visibility == Visibility.Visible)
        {
            videoHiddenForModal = true;
            SetVideoSurfaceVisibleForModal(false);
        }
        else if (modalStack.Count > 0)
        {
            modalStack[^1].Card.Visibility = Visibility.Collapsed;
        }

        modalStack.Add(entry);
        ModalCardHost.Children.Add(card);
        ModalLayer.Visibility = Visibility.Visible;
        Motion.AnimateDialogOpen(card);
        return tcs.Task;
    }

    internal void CloseTopModal(bool result = false)
    {
        if (modalStack.Count == 0) return;
        CloseModalEntry(modalStack[^1], result);
    }

    void CloseModalEntry(ModalEntry entry, bool result)
    {
        int idx = modalStack.IndexOf(entry);
        if (idx < 0) return;
        modalStack.RemoveAt(idx);
        ModalCardHost.Children.Remove(entry.Card);
        entry.Tcs.TrySetResult(result);

        if (modalStack.Count > 0)
        {
            modalStack[^1].Card.Visibility = Visibility.Visible;
        }
        else
        {
            ModalLayer.Visibility = Visibility.Collapsed;
            if (videoHiddenForModal)
            {
                videoHiddenForModal = false;
                SetVideoSurfaceVisibleForModal(true);
            }
        }
    }

    internal void CloseAllModals()
    {
        while (modalStack.Count > 0)
            CloseModalEntry(modalStack[^1], false);
    }

    void ModalBackdropMouseDown(object s, MouseButtonEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, ModalLayer)) return;
        if (modalStack.Count > 0 && modalStack[^1].DismissOnScrim)
        {
            CloseTopModal(false);
            e.Handled = true;
        }
    }

    async void SettingsClick(object s, RoutedEventArgs e) => await ShowSettingsModalAsync();

    async Task ShowSettingsModalAsync(bool toggleIfSame = true)
    {
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var panel = new StackPanel { Margin = new(24, 18, 24, 24) };
        scroll.Content = panel;

        Action<bool>? closeModal = null;

        var subBlock = Text(Strings.Get("settings.subtitle"), 12.5, Dim);
        subBlock.Margin = new(0, 0, 0, 14);
        panel.Children.Add(subBlock);

        // Section 1: Appearance & 3D
        var secApp = Text(Strings.Get("settings.section_appearance"), 11, Lime, bold: true);
        secApp.Margin = new(0, 0, 0, 10);
        panel.Children.Add(secApp);

        // Glass Material selector with mini visual preview swatches
        var bdLbl = Text(Strings.Get("settings.backdrop_label"), 12.5, Paint("#CBD0DC"), bold: true);
        bdLbl.Margin = new(0, 0, 0, 8);
        panel.Children.Add(bdLbl);

        var bdGrid = new Grid { Margin = new(0, 0, 0, 16) };
        for (int i = 0; i < 3; i++) bdGrid.ColumnDefinitions.Add(new());
        (BackdropStyle Style, string Key, IconKind Icon, string SwatchHex)[] bdOptions =
        [
            (BackdropStyle.Acrylic, "settings.backdrop_acrylic", IconKind.Sparkles, "#8838BDF8"),
            (BackdropStyle.Mica, "settings.backdrop_mica", IconKind.Layers, "#88A78BFA"),
            (BackdropStyle.Solid, "settings.backdrop_solid", IconKind.Palette, "#FF171B24")
        ];
        var bdButtons = new List<(BackdropStyle Style, Button Btn)>();
        void RefreshBackdropButtons()
        {
            foreach (var (st, b) in bdButtons)
            {
                bool active = st == currentBackdrop;
                b.Background = active ? Lime : Paint("#80181D28");
                b.BorderBrush = active ? Lime : Theme.SpecularBorder;
                var opt = bdOptions.First(x => x.Style == st);
                var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                stack.Children.Add(new Border
                {
                    Height = 16,
                    Width = 54,
                    CornerRadius = new(5),
                    Background = Paint(opt.SwatchHex),
                    BorderBrush = active ? Theme.Paint("#66000000") : Theme.Paint("#44FFFFFF"),
                    BorderThickness = new(1),
                    Margin = new(0, 0, 0, 6)
                });
                stack.Children.Add(Icons.Label(opt.Icon, Strings.Get(opt.Key), 12.5, 11.5,
                    active ? Theme.LimeInk : Theme.Dim, active ? Theme.LimeInk : Paint("#D6DCE8"), bold: true, gap: 5));
                b.Content = stack;
            }
        }
        for (int i = 0; i < bdOptions.Length; i++)
        {
            var opt = bdOptions[i];
            var b = new Button { Style = (Style)FindResource("M3PillButton"), Padding = new(8, 10, 8, 9), Margin = new(i == 0 ? 0 : 4, 0, i == 2 ? 0 : 4, 0) };
            b.Click += (_, _) =>
            {
                ApplyBackdropStyle(opt.Style);
                RefreshBackdropButtons();
                ShowToast(Strings.Get("toast.appearance_saved"), IconKind.Sparkles, Lime);
            };
            Grid.SetColumn(b, i);
            bdGrid.Children.Add(b);
            bdButtons.Add((opt.Style, b));
        }
        RefreshBackdropButtons();
        panel.Children.Add(bdGrid);

        // Motion selector
        var motLbl = Text(Strings.Get("settings.motion_label"), 12.5, Paint("#CBD0DC"), bold: true);
        motLbl.Margin = new(0, 0, 0, 8);
        panel.Children.Add(motLbl);

        var motGrid = new Grid { Margin = new(0, 0, 0, 14) };
        motGrid.ColumnDefinitions.Add(new());
        motGrid.ColumnDefinitions.Add(new());
        var fullMotBtn = new Button { Style = (Style)FindResource("M3PillButton"), Padding = new(10, 9, 10, 9), Margin = new(0, 0, 5, 0) };
        var redMotBtn = new Button { Style = (Style)FindResource("M3PillButton"), Padding = new(10, 9, 10, 9), Margin = new(5, 0, 0, 0) };
        void RefreshMotionButtons()
        {
            bool fullOn = !Motion.ReducedMotion;
            fullMotBtn.Background = fullOn ? Theme.Cyan : Paint("#80181D28");
            fullMotBtn.BorderBrush = fullOn ? Theme.Cyan : Theme.SpecularBorder;
            fullMotBtn.Content = Icons.Label(IconKind.Sparkles, Strings.Get("settings.motion_full"), 13.5, 12.5,
                fullOn ? Paint("#0B1620") : Theme.Dim, fullOn ? Paint("#0B1620") : Paint("#D6DCE8"), bold: true, gap: 6);

            redMotBtn.Background = !fullOn ? Theme.Cyan : Paint("#80181D28");
            redMotBtn.BorderBrush = !fullOn ? Theme.Cyan : Theme.SpecularBorder;
            redMotBtn.Content = Icons.Label(IconKind.Check, Strings.Get("settings.motion_reduced"), 13.5, 12.5,
                !fullOn ? Paint("#0B1620") : Theme.Dim, !fullOn ? Paint("#0B1620") : Paint("#D6DCE8"), bold: true, gap: 6);
        }
        fullMotBtn.Click += (_, _) => { ApplyMotionPreference(false); RefreshMotionButtons(); ShowToast(Strings.Get("toast.appearance_saved"), IconKind.CheckCircle, Theme.Cyan); };
        redMotBtn.Click += (_, _) => { ApplyMotionPreference(true); RefreshMotionButtons(); ShowToast(Strings.Get("toast.appearance_saved"), IconKind.CheckCircle, Theme.Cyan); };
        Grid.SetColumn(fullMotBtn, 0);
        Grid.SetColumn(redMotBtn, 1);
        motGrid.Children.Add(fullMotBtn);
        motGrid.Children.Add(redMotBtn);
        RefreshMotionButtons();
        panel.Children.Add(motGrid);

        var effects3dChk = new CheckBox { Content = Strings.Get("settings.effects_3d"), IsChecked = HeroStage3D.Effects3DEnabled, Margin = new(0, 2, 0, 14) };
        effects3dChk.Checked += (_, _) => ApplyEffects3DPreference(true);
        effects3dChk.Unchecked += (_, _) => ApplyEffects3DPreference(false);
        panel.Children.Add(effects3dChk);

        // Section 2: Catalog & Playback
        var secPlay = Text(Strings.Get("settings.section_player"), 11, Gold, bold: true);
        secPlay.Margin = new(0, 2, 0, 10);
        panel.Children.Add(secPlay);

        var heroChk = new CheckBox { Content = Strings.Get("settings.hero_autoplay"), IsChecked = heroAutoPlay, Margin = new(0, 0, 0, 10) };
        heroChk.Checked += (_, _) => ApplyHeroAutoPlay(true);
        heroChk.Unchecked += (_, _) => ApplyHeroAutoPlay(false);
        panel.Children.Add(heroChk);

        var denseChk = new CheckBox { Content = Strings.Get("settings.dense_grid"), IsChecked = denseGrid, Margin = new(0, 0, 0, 10) };
        denseChk.Checked += (_, _) => ApplyDenseGridPreference(true);
        denseChk.Unchecked += (_, _) => ApplyDenseGridPreference(false);
        panel.Children.Add(denseChk);

        var railChk = new CheckBox { Content = Strings.Get("settings.rail_compact"), IsChecked = railCollapsed, Margin = new(0, 0, 0, 12) };
        railChk.Checked += (_, _) => ToggleRail(true);
        railChk.Unchecked += (_, _) => ToggleRail(false);
        panel.Children.Add(railChk);

        var reopenSetupBtn = Btn(
            Icons.Label(IconKind.Sparkles, Strings.Get("enh.settings_reopen_quick_setup"), 13.5, 12.5, Lime, Brushes.White, bold: true, gap: 7),
            () =>
            {
                closeModal?.Invoke(false);
                _ = ShowQuickSetupModalAsync(isRerun: true);
            },
            "Outline");
        reopenSetupBtn.HorizontalAlignment = HorizontalAlignment.Left;
        reopenSetupBtn.Padding = new(13, 8, 15, 8);
        reopenSetupBtn.Margin = new(0, 0, 0, 16);
        panel.Children.Add(reopenSetupBtn);

        // 4. Language quick selector
        var langLbl = Text(Strings.Get("settings.language_label"), 12.5, Paint("#CBD0DC"), bold: true);
        langLbl.Margin = new(0, 0, 0, 8);
        panel.Children.Add(langLbl);

        var langBox = new ComboBox
        {
            Height = 36,
            ItemsSource = Strings.Supported,
            SelectedItem = Strings.Supported.FirstOrDefault(l => l.Code == Strings.CurrentLanguage) ?? Strings.Supported[0]
        };
        langBox.SelectionChanged += (_, _) =>
        {
            if (langBox.SelectedItem is LanguageOption opt && opt.Code != Strings.CurrentLanguage)
            {
                ApplyLanguage(opt.Code, persist: Environment.GetEnvironmentVariable("REYVU_TEST") == null);
                closeModal?.Invoke(false);
                _ = ShowSettingsModalAsync(toggleIfSame: false);
            }
        };
        panel.Children.Add(langBox);

        await ShowModalAsync(
            Strings.Get("settings.win_title"),
            scroll,
            width: 510,
            titleIcon: IconKind.Sliders,
            accent: Theme.Cyan,
            tag: "settings",
            toggleIfSame: toggleIfSame,
            wireClose: c => closeModal = c);
    }

    internal async Task<bool> ShowQuickSetupModalAsync(bool isRerun = false)
    {
        RefreshMonitorDisplayTarget(force: true);
        var saved = isRerun ? enhancementPrefs.GetForKind(ActiveEnhancementKind) : new VideoEnhancementSettings();
        var states = VideoEnhancementPlanner.EvaluateUiStates(
            saved,
            backendSupported: IsEnhancementBackendAvailable(),
            fsrShaderAvailable: IsFsrShaderAvailable(),
            displayHdr: lastMonitorHdrStatus,
            sourceAlreadyHdr: false,
            motionTemporarilyPaused: false,
            motionTier: motionControl.EffectiveTier,
            targetDisplayHz: motionControl.TargetDisplayHz,
            sourceFps: motionControl.SourceFps);

        quickSetupChecks.Clear();
        quickSetupReasons.Clear();

        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        KeyboardNavigation.SetTabNavigation(scroll, KeyboardNavigationMode.Cycle);

        var root = new StackPanel { Margin = new(24, 18, 24, 20) };
        scroll.Content = root;

        var titleBlock = Text(Strings.Get("enh.setup.title"), 20, Brushes.White, bold: true);
        titleBlock.TextWrapping = TextWrapping.Wrap;
        titleBlock.Margin = new(0, 0, 0, 6);
        root.Children.Add(titleBlock);

        var subBlock = Text(Strings.Get("enh.setup.subtitle"), 12.5, Paint("#B8C0D0"));
        subBlock.TextWrapping = TextWrapping.Wrap;
        subBlock.LineHeight = 18;
        subBlock.Margin = new(0, 0, 0, 14);
        root.Children.Add(subBlock);

        (string TitleKey, string DescKey, IconKind Icon, Brush Accent) FeatureMeta(VideoEnhancementFeature f) => f switch
        {
            VideoEnhancementFeature.Motion => ("enh.motion.title", "enh.motion.desc", IconKind.Gauge, Theme.Cyan),
            VideoEnhancementFeature.Upscaling => ("enh.upscale.title", "enh.upscale.desc", IconKind.Maximize, Lime),
            VideoEnhancementFeature.Deblocking => ("enh.deblock.title", "enh.deblock.desc", IconKind.Layers, Gold),
            _ => ("enh.hdr.title", "enh.hdr.desc", IconKind.Sparkles, Theme.Amber)
        };

        foreach (var state in states)
        {
            var meta = FeatureMeta(state.Feature);
            var titleText = Strings.Get(meta.TitleKey);
            var descText = Strings.Get(meta.DescKey);
            string? reasonText = state.ReasonLocalizationKey != null ? Strings.Get(state.ReasonLocalizationKey) : null;

            var cardBorder = new Border
            {
                Background = Paint(state.IsInteractive ? "#8C171C28" : "#62131722"),
                BorderBrush = Paint(state.IsInteractive ? "#2CFFFFFF" : "#1FFFFFFF"),
                BorderThickness = new(1),
                CornerRadius = new(12),
                Padding = new(14, 11, 14, 11),
                Margin = new(0, 0, 0, 9)
            };

            var cardStack = new StackPanel();
            var topRow = new DockPanel();

            string? badgeKey = state.StatusKind == EnhancementStatusKind.HardwareBlocked
                ? "enh.badge.unavailable"
                : state.Feature == VideoEnhancementFeature.Motion
                    ? "enh.badge.experimental"
                    : null;
            if (badgeKey != null)
            {
                bool blocked = state.StatusKind == EnhancementStatusKind.HardwareBlocked;
                var badge = new Border
                {
                    CornerRadius = new(6),
                    Padding = new(7, 2, 7, 2),
                    Margin = new(8, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Background = Paint(blocked ? "#24FF5A67" : "#22F6C453"),
                    BorderBrush = Paint(blocked ? "#50FF5A67" : "#4CF6C453"),
                    BorderThickness = new(1),
                    Child = Text(Strings.Get(badgeKey), 10, Paint(blocked ? "#F3A6AE" : "#F6C453"), bold: true)
                };
                DockPanel.SetDock(badge, Dock.Right);
                topRow.Children.Add(badge);
            }

            var chkLabel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var ic = Icons.Create(meta.Icon, 14.5, state.IsInteractive ? meta.Accent : Theme.DimSoft);
            ic.Margin = new(0, 0, 7, 0);
            chkLabel.Children.Add(ic);
            var chkTitle = Text(titleText, 13.5, state.IsInteractive ? Brushes.White : Paint("#AEB5C4"), bold: true);
            chkTitle.TextWrapping = TextWrapping.Wrap;
            chkLabel.Children.Add(chkTitle);

            var chk = new CheckBox
            {
                Content = chkLabel,
                IsChecked = state.IsInteractive && state.SavedEnabled,
                IsEnabled = state.IsInteractive,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = reasonText ?? descText
            };
            ToolTipService.SetShowOnDisabled(chk, true);
            System.Windows.Automation.AutomationProperties.SetName(chk, titleText);
            topRow.Children.Add(chk);
            cardStack.Children.Add(topRow);

            var descBlock = Text(descText, 12, Paint("#9CA4B5"));
            descBlock.TextWrapping = TextWrapping.Wrap;
            descBlock.Margin = new(27, 4, 0, 0);
            cardStack.Children.Add(descBlock);

            var reasonBlock = new TextBlock
            {
                Text = reasonText ?? "",
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap,
                Foreground = Paint(state.StatusKind == EnhancementStatusKind.HardwareBlocked ? "#F3A6AE" : "#C9D0DE")
            };
            if (reasonText != null)
            {
                bool blocked = state.StatusKind == EnhancementStatusKind.HardwareBlocked;
                var reasonBox = new Border
                {
                    Margin = new(27, 6, 0, 0),
                    CornerRadius = new(6),
                    Padding = new(8, 4, 8, 4),
                    Background = Paint(blocked ? "#1EFF5A67" : "#1838BDF8"),
                    BorderBrush = Paint(blocked ? "#44FF5A67" : "#3438BDF8"),
                    BorderThickness = new(1),
                    Child = reasonBlock
                };
                cardStack.Children.Add(reasonBox);
            }

            quickSetupChecks[state.Feature] = chk;
            quickSetupReasons[state.Feature] = reasonBlock;
            cardBorder.Child = cardStack;
            root.Children.Add(cardBorder);
        }

        Action<bool>? closeModal = null;
        var footer = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new(0, 8, 0, 0) };
        var skipBtn = Btn(Strings.Get(isRerun ? "common.cancel" : "enh.setup.skip"), () => closeModal?.Invoke(false), "Outline");
        skipBtn.Margin = new(0, 0, 10, 0);
        skipBtn.Padding = new(14, 9, 14, 9);
        var saveBtn = Btn(
            Icons.Label(IconKind.Check, Strings.Get("enh.setup.save"), 14, 13, Theme.LimeInk, Theme.LimeInk, bold: true, gap: 6),
            () => closeModal?.Invoke(true),
            "Primary");
        saveBtn.Padding = new(16, 9, 18, 9);
        footer.Children.Add(skipBtn);
        footer.Children.Add(saveBtn);
        root.Children.Add(footer);
        quickSetupSaveBtn = saveBtn;

        try
        {
            var modalTask = ShowModalAsync(
                Strings.Get("enh.setup.win_title"),
                scroll,
                width: 560,
                titleIcon: IconKind.Sparkles,
                accent: Lime,
                tag: "quick_setup",
                dismissOnScrim: isRerun,
                toggleIfSame: false,
                wireClose: c =>
                {
                    closeModal = c;
                    quickSetupCloseAction = c;
                },
                onEnter: () => { closeModal?.Invoke(true); return true; });

            quickSetupCard = modalStack.LastOrDefault(e => e.Tag == "quick_setup")?.Card;
            _ = Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () =>
            {
                UIElement? focusTarget = quickSetupChecks.Values.FirstOrDefault(c => c.IsEnabled) ?? (UIElement?)saveBtn;
                focusTarget?.Focus();
            });

            bool confirmed = await modalTask;
            if (confirmed)
            {
                bool GetChecked(VideoEnhancementFeature f) =>
                    quickSetupChecks.TryGetValue(f, out var c) && c.IsEnabled && c.IsChecked == true;
                var chosen = new VideoEnhancementSettings(
                    Motion: GetChecked(VideoEnhancementFeature.Motion),
                    Upscaling: GetChecked(VideoEnhancementFeature.Upscaling),
                    Deblocking: GetChecked(VideoEnhancementFeature.Deblocking),
                    SdrToHdr: GetChecked(VideoEnhancementFeature.SdrToHdr));
                enhancementPrefs.ApplyQuickSetup(chosen, db);
                if (current != null)
                    ApplyActiveKindEnhancementsToPlayback(force: true);
                else
                    videoEnhancements = enhancementPrefs.GetForKind(ActiveEnhancementKind);
                UpdatePlayerEnhancementsUi();
                ShowToast(Strings.Get("enh.setup.saved_toast"), IconKind.Sparkles, Lime);
            }
            else if (!isRerun && !enhancementPrefs.IsSetupCompleted)
            {
                enhancementPrefs.ApplyQuickSetup(new VideoEnhancementSettings(), db);
                videoEnhancements = enhancementPrefs.GetForKind(ActiveEnhancementKind);
                UpdatePlayerEnhancementsUi();
            }
            return confirmed;
        }
        finally
        {
            quickSetupCard = null;
            quickSetupSaveBtn = null;
            quickSetupCloseAction = null;
            quickSetupChecks.Clear();
            quickSetupReasons.Clear();
        }
    }

    void ShowNotice(string title, string message, IconKind icon = IconKind.Alert, Brush? accent = null)
        => _ = ShowNoticeAsync(title, message, icon, accent);

    async Task ShowNoticeAsync(string title, string message, IconKind icon = IconKind.Alert, Brush? accent = null)
    {
        var acc = accent ?? Theme.Coral;
        var accColor = ((SolidColorBrush)acc).Color;
        var root = new StackPanel { Margin = new(24, 22, 24, 20) };
        var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 0, 0, 12) };
        var pill = new Border
        {
            Width = 36,
            Height = 36,
            CornerRadius = new(9),
            Background = new SolidColorBrush(Color.FromArgb(36, accColor.R, accColor.G, accColor.B)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(90, accColor.R, accColor.G, accColor.B)),
            BorderThickness = new(1),
            Margin = new(0, 0, 12, 0),
            Child = Icons.Create(icon, 18, acc)
        };
        head.Children.Add(pill);
        var titleBlock = Text(title, 18, Brushes.White, bold: true);
        titleBlock.VerticalAlignment = VerticalAlignment.Center;
        head.Children.Add(titleBlock);
        root.Children.Add(head);

        var msgBlock = Text(message, 13.5, Paint("#D4D8E2"));
        msgBlock.TextWrapping = TextWrapping.Wrap;
        msgBlock.LineHeight = 20;
        msgBlock.Margin = new(0, 0, 0, 20);
        root.Children.Add(msgBlock);

        Action<bool>? closeModal = null;
        var okBtn = Btn(Strings.Get("common.ok"), () => closeModal?.Invoke(true), "Primary");
        okBtn.HorizontalAlignment = HorizontalAlignment.Right;
        okBtn.MinWidth = 100;
        root.Children.Add(okBtn);

        await ShowModalAsync(
            $"Reyvu · {title}",
            root,
            width: 440,
            titleIcon: icon,
            accent: acc,
            tag: "notice",
            wireClose: c => closeModal = c,
            onEnter: () => { closeModal?.Invoke(true); return true; });
    }

    Task<bool> ShowConfirmAsync(string title, string message, string confirmText, IconKind icon = IconKind.Trash)
    {
        var acc = Theme.Coral;
        var root = new StackPanel { Margin = new(24, 22, 24, 20) };
        var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 0, 0, 12) };
        var pill = new Border
        {
            Width = 36,
            Height = 36,
            CornerRadius = new(9),
            Background = Paint("#28FF5A67"),
            BorderBrush = Paint("#55FF5A67"),
            BorderThickness = new(1),
            Margin = new(0, 0, 12, 0),
            Child = Icons.Create(icon, 18, acc)
        };
        head.Children.Add(pill);
        var titleBlock = Text(title, 18, Brushes.White, bold: true);
        titleBlock.VerticalAlignment = VerticalAlignment.Center;
        head.Children.Add(titleBlock);
        root.Children.Add(head);

        var msgBlock = Text(message, 13.5, Paint("#D4D8E2"));
        msgBlock.TextWrapping = TextWrapping.Wrap;
        msgBlock.LineHeight = 20;
        msgBlock.Margin = new(0, 0, 0, 20);
        root.Children.Add(msgBlock);

        Action<bool>? closeModal = null;
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancelBtn = Btn(Strings.Get("common.cancel"), () => closeModal?.Invoke(false), "Outline");
        cancelBtn.Margin = new(0, 0, 10, 0);
        var confirmBtn = Btn(confirmText, () => closeModal?.Invoke(true), "DangerOutline");
        actions.Children.Add(cancelBtn);
        actions.Children.Add(confirmBtn);
        root.Children.Add(actions);

        return ShowModalAsync(
            $"Reyvu · {title}",
            root,
            width: 450,
            titleIcon: icon,
            accent: acc,
            tag: "confirm",
            wireClose: c => closeModal = c,
            onEnter: () => { closeModal?.Invoke(true); return true; });
    }

    void SourceStatusClick(object s, RoutedEventArgs e)
    {
        if (load != null) { load.Cancel(); return; }
        SourceClick(s, e);
    }

    async void ShortcutsClick(object s, RoutedEventArgs e)
    {
        var panel = new StackPanel { Margin = new(24, 20, 24, 22) };
        var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 0, 0, 14) };
        var iconPill = new Border
        {
            Width = 34,
            Height = 34,
            CornerRadius = new(8),
            Background = Theme.TabAccentBg(0),
            BorderBrush = Theme.TabAccentBorder(0),
            BorderThickness = new(1),
            Margin = new(0, 0, 10, 0),
            Child = Icons.Create(IconKind.Keyboard, 17, Lime)
        };
        head.Children.Add(iconPill);
        var title = Text(Strings.Get("shortcuts.title"), 21, Brushes.White, bold: true);
        title.VerticalAlignment = VerticalAlignment.Center;
        head.Children.Add(title);
        panel.Children.Add(head);

        (IconKind Icon, string Action, string Keys)[] shortcuts =
        [
            (IconKind.Search, Strings.Get("shortcuts.search"), "Ctrl K   /"),
            (IconKind.Play, Strings.Get("shortcuts.play_pause"), Strings.Get("shortcuts.space_key")),
            (IconKind.Maximize, Strings.Get("shortcuts.fullscreen"), "F"),
            (IconKind.VolumeMute, Strings.Get("shortcuts.mute"), "M"),
            (IconKind.SkipForward10, Strings.Get("shortcuts.seek"), "←   →"),
            (IconKind.LiveTv, Strings.Get("shortcuts.switch_channel"), "↑   ↓"),
            (IconKind.PictureInPicture, Strings.Get("shortcuts.pip"), "P"),
            (IconKind.Activity, Strings.Get("shortcuts.hud"), "I"),
            (IconKind.Calendar, Strings.Get("shortcuts.epg_guide"), "G"),
            (IconKind.ChevronLeft, Strings.Get("shortcuts.back"), "Esc")
        ];

        foreach (var (icon, action, keys) in shortcuts)
        {
            var row = new Border { BorderBrush = Paint("#1AFFFFFF"), BorderThickness = new(0, 0, 0, 1), Padding = new(0, 11, 0, 11) };
            var dock = new DockPanel();
            var kbd = new Border
            {
                Background = Paint("#1F242E"),
                BorderBrush = Paint("#36FFFFFF"),
                BorderThickness = new(1),
                CornerRadius = new(6),
                Padding = new(9, 3, 9, 3),
                Child = Text(keys, 12, Lime, bold: true)
            };
            DockPanel.SetDock(kbd, Dock.Right);
            dock.Children.Add(kbd);
            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var ic = Icons.Create(icon, 15, Theme.DimSoft);
            ic.Margin = new(0, 0, 10, 0);
            left.Children.Add(ic);
            var lbl = Text(action, 13.5, Paint("#E8EBF0"));
            lbl.VerticalAlignment = VerticalAlignment.Center;
            left.Children.Add(lbl);
            dock.Children.Add(left);
            row.Child = dock;
            panel.Children.Add(row);
        }

        await ShowModalAsync(
            Strings.Get("shortcuts.win_title"),
            panel,
            width: 490,
            titleIcon: IconKind.Keyboard,
            accent: Lime,
            tag: "shortcuts");
    }

    internal void CloseDetails(bool restoreUnderlying = true)
    {
        detailsVersion++;
        bool wasFavTab = tab == 4 && !detailReturnToBrowse;
        bool refreshFavs = detailFavoritesChanged;
        detailFavoritesChanged = false;
        activeDetailMedia = null;
        InlineDetailLayer.Visibility = Visibility.Collapsed;
        InlineDetailHost.Children.Clear();

        if (restoreUnderlying)
        {
            UpdateHeadingChrome();
            if (detailReturnToBrowse)
            {
                Browse.Visibility = Visibility.Visible;
                Scroll.Visibility = Visibility.Collapsed;
            }
            else
            {
                Browse.Visibility = Visibility.Collapsed;
                Scroll.Visibility = Visibility.Visible;
                if (wasFavTab && refreshFavs)
                    Redraw(preserveScroll: true, scrollOffset: Scroll.VerticalOffset, animatePage: false);
            }
        }
    }

    void ShowDetails(Media m)
    {
        CloseAllModals();
        CloseEpgTimeline(restoreUnderlying: false);
        if (!miniPlayer && current != null) StopVideo();
        detailReturnToBrowse = IsDetailsOpen ? detailReturnToBrowse : Browse.IsVisible;
        Scroll.Visibility = Visibility.Hidden;
        Browse.Visibility = Visibility.Hidden;
        activeDetailMedia = m;
        InlineDetailHost.Children.Clear();

        bool isSeries = m.Kind == Kind.Series;
        bool hasXtreamEpisodes = isSeries && m.Url.Contains("action=get_series_info", StringComparison.OrdinalIgnoreCase);
        bool hasM3uEpisodes = isSeries && m3uSeriesEpisodes.TryGetValue(m.Id, out var m3uEpList) && m3uEpList.Count > 0;
        var accent = isSeries || m.Kind == Kind.Movie ? Gold : Lime;
        var accentColor = ((SolidColorBrush)accent).Color;

        // Dynamic sub-header heading & ambient light matching this item
        vm.Heading = m.Kind switch
        {
            Kind.Series => Strings.Get("nav.series"),
            Kind.Movie => Strings.Get("nav.movies"),
            _ => Strings.Get("nav.live")
        };
        var itemAmbient = FallbackArtwork.AmbientColor(m, m.Kind != Kind.Live);
        ApplyAmbientColor(itemAmbient);

        // Top Back Bar
        var backBar = new DockPanel { Margin = new(0, 2, 0, 14) };
        var backBtn = Btn(
            Icons.Label(IconKind.ChevronLeft, Strings.Get("common.back"), 15, 13, Brushes.White, Brushes.White, bold: true, gap: 6),
            () => CloseDetails(),
            "M3PillButton");
        backBtn.Padding = new(13, 7, 16, 7);
        DockPanel.SetDock(backBtn, Dock.Left);
        backBar.Children.Add(backBtn);

        if (!string.IsNullOrWhiteSpace(m.Group))
        {
            var groupPill = GlassBadge.Create(m.Group, accent, fontSize: 11);
            groupPill.Margin = new(12, 0, 0, 0);
            groupPill.HorizontalAlignment = HorizontalAlignment.Left;
            backBar.Children.Add(groupPill);
        }
        InlineDetailHost.Children.Add(backBar);

        // Split Cinematic Hero Banner with real 3D vertical poster on the left
        var heroBorder = new Border
        {
            CornerRadius = new(20),
            BorderBrush = Theme.SpecularBorder,
            BorderThickness = new(1),
            ClipToBounds = true,
            Background = Paint("#10141F"),
            MinHeight = 326
        };
        var heroGrid = new Grid();
        ApplyRoundedClip(heroGrid, 19);

        var cover = CreateArtHost(m, 340, 1280, wide: true, cinemaAccent: m.Kind != Kind.Live, radius: 19, showCenterMark: false);
        heroGrid.Children.Add(cover);

        // Dual vignette scrim
        heroGrid.Children.Add(new Border
        {
            Background = new LinearGradientBrush(Color.FromArgb(40, 9, 12, 20), Color.FromArgb(245, 9, 12, 20), 90),
            IsHitTestVisible = false
        });
        heroGrid.Children.Add(new Border
        {
            Background = new LinearGradientBrush(Color.FromArgb(210, 9, 12, 20), Color.FromArgb(70, 9, 12, 20), 0),
            IsHitTestVisible = false
        });

        var split = new Grid { Margin = new(28, 22, 32, 22) };
        split.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        split.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });

        var detailPoster3D = new HeroStage3D(width: 170, height: 252, restYawDeg: 8.0, restPitchDeg: 1.5)
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new(0, 0, 26, 0)
        };
        detailPoster3D.SetPosterContent(CreateArtHost(m, 252, 360, wide: false, cinemaAccent: m.Kind != Kind.Live, radius: 13, showCenterMark: true));
        detailPoster3D.SetAmbientColor(itemAmbient);
        detailPoster3D.AttachTrackingSurface(heroBorder);
        Grid.SetColumn(detailPoster3D, 0);
        split.Children.Add(detailPoster3D);

        // Asynchronously extract dominant color from real poster when available
        if (!string.IsNullOrWhiteSpace(m.PosterUrl) && (!m.PosterUrl.StartsWith(Demo.Folder, StringComparison.OrdinalIgnoreCase) || File.Exists(m.PosterUrl)))
        {
            var expectedId = m.Id;
            _ = Task.Run(async () =>
            {
                var bmp = await ArtworkLoader.LoadAsync(m.PosterUrl, 160).ConfigureAwait(false);
                if (bmp == null) return;
                _ = Dispatcher.BeginInvoke(() =>
                {
                    if (!IsDetailsOpen || activeDetailMedia?.Id != expectedId) return;
                    var dom = ArtworkPalette.Extract(bmp, m.PosterUrl, itemAmbient);
                    detailPoster3D.SetAmbientColor(dom);
                    ApplyAmbientColor(dom);
                });
            });
        }

        var heroContent = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center
        };

        var kickerRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var kickerIcon = Icons.Create(m.Kind switch { Kind.Series => IconKind.Clapperboard, Kind.Movie => IconKind.Film, _ => IconKind.Radio }, 13, accent);
        kickerIcon.Margin = new(0, 0, 6, 0);
        kickerRow.Children.Add(kickerIcon);
        kickerRow.Children.Add(Text(m.Kind switch { Kind.Series => Strings.Get("common.series_label"), Kind.Movie => Strings.Get("common.movie_label"), _ => Strings.Get("common.live_label") }, 11, accent, bold: true));
        heroContent.Children.Add(kickerRow);

        var heading = Text(m.Title, 34, Brushes.White, bold: m.Kind != Kind.Movie);
        if (m.Kind != Kind.Live) heading.FontFamily = new FontFamily("Georgia");
        heading.TextWrapping = TextWrapping.Wrap;
        heading.Margin = new(0, 6, 0, 8);
        heroContent.Children.Add(heading);

        var badgesRow = new WrapPanel { Margin = new(0, 0, 0, 2) };
        if (m.HasRating)
        {
            var imdbBadge = GlassBadge.Create(Strings.Format("common.imdb_badge", m.RatingText), Paint("#F5C518"), IconKind.StarFilled, fontSize: 10.5);
            imdbBadge.Margin = new(0, 0, 7, 4);
            badgesRow.Children.Add(imdbBadge);
        }
        if (m.Year > 0)
        {
            var y = GlassBadge.Create(m.Year.ToString(), Paint("#E6EAF4"), fontSize: 10.5);
            y.Margin = new(0, 0, 7, 4);
            badgesRow.Children.Add(y);
        }
        if (!string.IsNullOrWhiteSpace(m.LocalizedDurationText))
        {
            var d = GlassBadge.Create(m.LocalizedDurationText, accent, m.Kind == Kind.Series ? IconKind.Layers : IconKind.Clock, fontSize: 10.5);
            d.Margin = new(0, 0, 7, 4);
            badgesRow.Children.Add(d);
        }
        if (hasM3uEpisodes && m3uSeriesEpisodes.TryGetValue(m.Id, out var epCountList))
        {
            var ec = GlassBadge.Create(Strings.Format("common.episodes_count", epCountList.Count), Theme.Cyan, IconKind.Clapperboard, fontSize: 10.5);
            ec.Margin = new(0, 0, 7, 4);
            badgesRow.Children.Add(ec);
        }
        if (badgesRow.Children.Count > 0) heroContent.Children.Add(badgesRow);

        if (!string.IsNullOrWhiteSpace(m.Description))
        {
            var desc = Text(m.Description, 14, Paint("#DFE3EC"));
            desc.TextWrapping = TextWrapping.Wrap;
            desc.LineHeight = 21;
            desc.MaxWidth = 680;
            desc.HorizontalAlignment = HorizontalAlignment.Left;
            desc.Margin = new(0, 12, 0, 0);
            heroContent.Children.Add(desc);
        }

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 20, 0, 0) };
        bool hasProgress = ProgressRatio(m) > 0;
        var primaryLabel = demo
            ? Strings.CleanLabel("rail.add_source")
            : (hasProgress ? Strings.CleanLabel("common.resume") : Strings.CleanLabel("common.watch"));
        var primaryIcon = demo ? IconKind.Plus : IconKind.PlayFilled;
        var primaryStyle = m.Kind == Kind.Live || demo ? "Primary" : "GoldPrimary";
        var primaryInk = m.Kind == Kind.Live || demo ? Theme.LimeInk : Theme.GoldInk;

        if (!(hasXtreamEpisodes || hasM3uEpisodes))
        {
            if (demo && isSeries && Demo.DemoProgress.TryGetValue(m.Id, out var dp) && dp.Season > 0)
                primaryLabel = Strings.Format("details.continue_ep_fmt", dp.Season, dp.Episode);

            var watchBtn = Btn(Icons.Label(primaryIcon, primaryLabel, 14, 13.5, primaryInk, primaryInk, bold: true, filled: !demo), () =>
            {
                if (demo) { SourceClick(this, new()); return; }
                CloseDetails(restoreUnderlying: true);
                if (m.Kind == Kind.Live) OpenLiveFromHome(m);
                else Open(m);
            }, primaryStyle);
            watchBtn.Padding = new(20, 10, 22, 10);
            actions.Children.Add(watchBtn);
        }

        bool isFav = db.Ids(true).Contains(m.Id);
        Button? favBtn = null;
        void UpdateFavContent(bool saved)
        {
            favBtn!.Content = Icons.Label(
                saved ? IconKind.HeartFilled : IconKind.Heart,
                Strings.CleanLabel(saved ? "common.in_list" : "common.add_list"),
                14, 13.5,
                saved ? Theme.Coral : Brushes.White,
                saved ? Theme.Coral : Brushes.White);
        }
        favBtn = Btn("", () =>
        {
            db.Toggle(m.Id);
            if (db.Ids(true).Contains(m.Id)) favSnapshot.Add(m.Id);
            else favSnapshot.Remove(m.Id);
            detailFavoritesChanged = true;
            bool nowFav = favSnapshot.Contains(m.Id);
            UpdateFavContent(nowFav);
            ShowToast(Strings.Get(nowFav ? "toast.added_list" : "toast.removed_list"),
                nowFav ? IconKind.HeartFilled : IconKind.Heart,
                nowFav ? Theme.Coral : Theme.Dim);
        }, "Outline");
        favBtn.Padding = new(16, 10, 18, 10);
        UpdateFavContent(isFav);
        if (actions.Children.Count > 0) favBtn.Margin = new(10, 0, 0, 0);
        actions.Children.Add(favBtn);
        heroContent.Children.Add(actions);

        Grid.SetColumn(heroContent, 1);
        split.Children.Add(heroContent);
        heroGrid.Children.Add(split);
        heroBorder.Child = heroGrid;
        InlineDetailHost.Children.Add(heroBorder);

        // Episodes Section Helper with rich 16:9 episode cards
        void RenderEpisodesUi(StackPanel epHost, List<Media> list)
        {
            var seasonNumbers = list.Select(x => x.Season).Distinct().Order().ToList();
            var epHeader = new DockPanel { Margin = new(0, 0, 0, 14) };
            var seasons = new ComboBox
            {
                Height = 34,
                Width = 172,
                ItemsSource = seasonNumbers,
                ItemStringFormat = Strings.Get("details.season_fmt")
            };
            DockPanel.SetDock(seasons, Dock.Right);
            epHeader.Children.Add(seasons);

            var epTitleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var epIc = Icons.Create(IconKind.Clapperboard, 17, Gold);
            epIc.Margin = new(0, 0, 9, 0);
            epTitleRow.Children.Add(epIc);
            epTitleRow.Children.Add(Text(Strings.Get("details.episodes_title"), 17.5, Brushes.White, bold: true));
            epHeader.Children.Add(epTitleRow);

            var epListPanel = new StackPanel();
            void PopulateSeason(int sNum)
            {
                epListPanel.Children.Clear();
                foreach (var ep in list.Where(x => x.Season == sNum))
                {
                    var targetEp = ep;
                    var rowGrid = new Grid();
                    rowGrid.ColumnDefinitions.Add(new() { Width = new GridLength(132) });
                    rowGrid.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
                    rowGrid.ColumnDefinitions.Add(new() { Width = GridLength.Auto });

                    var thumb = CreateArtHost(ep, 74, 240, wide: true, cinemaAccent: true, radius: 8, showCenterMark: false);
                    var thumbBorder = new Border
                    {
                        CornerRadius = new(8),
                        BorderBrush = Paint("#28FFFFFF"),
                        BorderThickness = new(1),
                        ClipToBounds = true,
                        Child = thumb
                    };
                    var epBadge = new Border
                    {
                        Background = Paint("#CC10141F"),
                        BorderBrush = Paint("#55EDC58E"),
                        BorderThickness = new(1),
                        CornerRadius = new(5),
                        Padding = new(6, 1.5, 6, 1.5),
                        HorizontalAlignment = HorizontalAlignment.Left,
                        VerticalAlignment = VerticalAlignment.Top,
                        Margin = new(6),
                        Child = Text(Strings.Format("common.season_episode_short", ep.Season, ep.Episode), 10, Gold, bold: true)
                    };
                    thumb.Children.Add(epBadge);

                    bool epDone = db.IsCompleted(ep.Id);
                    long epPos = db.Position(ep.Id);
                    long epDur = db.Duration(ep.Id);
                    if (epPos > 0 && epDur > 0)
                    {
                        var bar = new Grid { Height = 3, VerticalAlignment = VerticalAlignment.Bottom, Background = Paint("#66000000") };
                        double ratio = Math.Clamp((double)epPos / epDur, 0.04, 1.0);
                        bar.ColumnDefinitions.Add(new() { Width = new GridLength(ratio, GridUnitType.Star) });
                        bar.ColumnDefinitions.Add(new() { Width = new GridLength(Math.Max(0.01, 1 - ratio), GridUnitType.Star) });
                        bar.Children.Add(new Border { Background = epDone ? Theme.Emerald : Gold });
                        thumb.Children.Add(bar);
                    }
                    Grid.SetColumn(thumbBorder, 0);
                    rowGrid.Children.Add(thumbBorder);

                    var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(16, 0, 12, 0) };
                    info.Children.Add(Text(ep.Title, 14, Brushes.White, bold: true));
                    if (!string.IsNullOrWhiteSpace(ep.Description))
                    {
                        var d = Text(ep.Description, 12, Dim);
                        d.TextWrapping = TextWrapping.Wrap;
                        d.MaxHeight = 36;
                        d.Margin = new(0, 4, 0, 0);
                        info.Children.Add(d);
                    }
                    else if (ep.DurationSeconds > 0)
                    {
                        var dm = Text(Strings.Format("details.min_short_fmt", Math.Max(1, ep.DurationSeconds / 60)), 11.5, Dim);
                        dm.Margin = new(0, 4, 0, 0);
                        info.Children.Add(dm);
                    }
                    Grid.SetColumn(info, 1);
                    rowGrid.Children.Add(info);

                    FrameworkElement rightEl;
                    if (epDone)
                        rightEl = GlassBadge.Create(Strings.Get("common.watched_badge"), Theme.Emerald, IconKind.Check, 10.5);
                    else if (epPos > 0)
                        rightEl = GlassBadge.Create(Strings.Get("common.resume_short"), Lime, IconKind.PlayFilled, 10.5);
                    else
                        rightEl = Icons.Create(IconKind.PlayFilled, 14, Gold, filled: true);
                    rightEl.VerticalAlignment = VerticalAlignment.Center;
                    rightEl.Margin = new(8, 0, 4, 0);
                    Grid.SetColumn(rightEl, 2);
                    rowGrid.Children.Add(rightEl);

                    var epBtn = Btn(rowGrid, () =>
                    {
                        episodes[targetEp.Id] = targetEp;
                        CloseDetails(restoreUnderlying: true);
                        Start(targetEp);
                    });
                    epBtn.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                    epBtn.Background = Paint("#881A1F2B");
                    epBtn.BorderBrush = Paint("#24FFFFFF");
                    epBtn.Padding = new(9, 8, 14, 8);
                    epBtn.Margin = new(0, 0, 0, 8);
                    epListPanel.Children.Add(epBtn);
                }
            }

            seasons.SelectionChanged += (_, _) =>
            {
                if (seasons.SelectedItem is int sNum) PopulateSeason(sNum);
            };

            var last = db.Ids().FirstOrDefault(id => list.Any(ep => ep.Id == id));
            var recent = list.FirstOrDefault(ep => ep.Id == last);
            seasons.SelectedItem = recent?.Season ?? seasonNumbers[0];
            PopulateSeason((int)seasons.SelectedItem);

            epHost.Children.Add(epHeader);
            epHost.Children.Add(epListPanel);
        }

        if (isSeries)
        {
            var epSection = new Border
            {
                Background = Theme.GlassCard,
                BorderBrush = Theme.SpecularBorder,
                BorderThickness = new(1),
                CornerRadius = new(16),
                Padding = new(20, 18, 20, 12),
                Margin = new(0, 18, 0, 0)
            };
            var epHost = new StackPanel();
            epSection.Child = epHost;

            if (demo)
            {
                int seasonsCount = Math.Max(1, m.Season);
                var epHeader = new DockPanel { Margin = new(0, 0, 0, 14) };
                var seasons = new ComboBox
                {
                    Height = 34,
                    Width = 160,
                    ItemsSource = Enumerable.Range(1, seasonsCount).Select(n => Strings.Format("details.demo_season_fmt", n)).ToList(),
                    SelectedIndex = 0
                };
                DockPanel.SetDock(seasons, Dock.Right);
                epHeader.Children.Add(seasons);

                var epTitleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                var epIc = Icons.Create(IconKind.Clapperboard, 17, Gold);
                epIc.Margin = new(0, 0, 9, 0);
                epTitleRow.Children.Add(epIc);
                epTitleRow.Children.Add(Text(Strings.Get("details.episodes_title"), 17.5, Brushes.White, bold: true));
                epHeader.Children.Add(epTitleRow);

                var epList = new StackPanel();
                void BuildDemoEpisodes(int seasonNum)
                {
                    epList.Children.Clear();
                    Demo.DemoProgress.TryGetValue(m.Id, out var dp);
                    for (int ep = 1; ep <= 8; ep++)
                    {
                        bool resumeEp = dp.Season == seasonNum && dp.Episode == ep;
                        var rowGrid = new Grid();
                        rowGrid.ColumnDefinitions.Add(new() { Width = new GridLength(132) });
                        rowGrid.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
                        rowGrid.ColumnDefinitions.Add(new() { Width = GridLength.Auto });

                        var fakeEp = m with { Id = $"{m.Id}-s{seasonNum}e{ep}", Season = seasonNum, Episode = ep };
                        var thumb = CreateArtHost(fakeEp, 74, 240, wide: true, cinemaAccent: true, radius: 8, showCenterMark: false);
                        var thumbBorder = new Border
                        {
                            CornerRadius = new(8),
                            BorderBrush = resumeEp ? Paint("#66BDF574") : Paint("#26FFFFFF"),
                            BorderThickness = new(1),
                            ClipToBounds = true,
                            Child = thumb
                        };
                        var badge = new Border
                        {
                            Background = Paint("#CC10141F"),
                            BorderBrush = Paint("#55EDC58E"),
                            BorderThickness = new(1),
                            CornerRadius = new(5),
                            Padding = new(6, 1.5, 6, 1.5),
                            HorizontalAlignment = HorizontalAlignment.Left,
                            VerticalAlignment = VerticalAlignment.Top,
                            Margin = new(6),
                            Child = Text(Strings.Format("common.season_episode_short", seasonNum, ep), 10, resumeEp ? Lime : Gold, bold: true)
                        };
                        thumb.Children.Add(badge);
                        if (resumeEp)
                        {
                            var bar = new Grid { Height = 3, VerticalAlignment = VerticalAlignment.Bottom, Background = Paint("#66000000") };
                            bar.ColumnDefinitions.Add(new() { Width = new GridLength(0.45, GridUnitType.Star) });
                            bar.ColumnDefinitions.Add(new() { Width = new GridLength(0.55, GridUnitType.Star) });
                            bar.Children.Add(new Border { Background = Lime });
                            thumb.Children.Add(bar);
                        }
                        Grid.SetColumn(thumbBorder, 0);
                        rowGrid.Children.Add(thumbBorder);

                        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(16, 0, 12, 0) };
                        var epText = Strings.CleanLabel(Strings.Format("details.demo_episode_fmt", ep)).Length > 0
                            ? Strings.Format("details.demo_episode_fmt", ep).TrimStart('▶', ' ')
                            : $"{ep}";
                        info.Children.Add(Text(epText, 14, Brushes.White, bold: true));
                        info.Children.Add(Text(Strings.Format("details.min_short_fmt", 50), 11.5, Dim));
                        Grid.SetColumn(info, 1);
                        rowGrid.Children.Add(info);

                        var rightEl = resumeEp
                            ? (FrameworkElement)GlassBadge.Create(Strings.Get("common.resume_short"), Lime, IconKind.PlayFilled, 10.5)
                            : Icons.Create(IconKind.PlayFilled, 13.5, Gold, filled: true);
                        rightEl.VerticalAlignment = VerticalAlignment.Center;
                        rightEl.Margin = new(8, 0, 6, 0);
                        Grid.SetColumn(rightEl, 2);
                        rowGrid.Children.Add(rightEl);

                        var rowBtn = Btn(rowGrid, () => SourceClick(this, new()));
                        rowBtn.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                        rowBtn.Background = resumeEp ? Paint("#202A1D") : Paint("#881A1F2B");
                        rowBtn.BorderBrush = resumeEp ? Paint("#445E34") : Paint("#22FFFFFF");
                        rowBtn.Padding = new(9, 8, 14, 8);
                        rowBtn.Margin = new(0, 0, 0, 8);
                        epList.Children.Add(rowBtn);
                    }
                }
                seasons.SelectionChanged += (_, _) => BuildDemoEpisodes(seasons.SelectedIndex + 1);
                BuildDemoEpisodes(1);
                epHost.Children.Add(epHeader);
                epHost.Children.Add(epList);
                InlineDetailHost.Children.Add(epSection);
            }
            else if (hasM3uEpisodes && m3uSeriesEpisodes.TryGetValue(m.Id, out var cachedEps))
            {
                RenderEpisodesUi(epHost, cachedEps);
                InlineDetailHost.Children.Add(epSection);
            }
            else if (hasXtreamEpisodes)
            {
                var statusText = Text(Strings.Get("details.episodes_loading"), 13.5, Dim);
                statusText.Margin = new(0, 4, 0, 8);
                epHost.Children.Add(statusText);
                var asyncHost = new StackPanel();
                epHost.Children.Add(asyncHost);
                InlineDetailHost.Children.Add(epSection);

                var stamp = ++detailsVersion;
                _ = LoadXtreamEpisodesAsync(m, statusText, asyncHost, RenderEpisodesUi, stamp);
            }
        }

        // Similar items shelf
        var similar = items.Where(x => x.Kind == m.Kind && x.Id != m.Id)
            .OrderByDescending(x => string.Equals(x.Group, m.Group, StringComparison.OrdinalIgnoreCase))
            .Take(5)
            .ToList();
        if (similar.Count > 0)
        {
            var simHead = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 24, 0, 12) };
            var simIc = Icons.Create(IconKind.Sparkles, 16, accent);
            simIc.Margin = new(0, 0, 8, 0);
            simHead.Children.Add(simIc);
            simHead.Children.Add(Text(Strings.Get("details.similar_title"), 17.5, Brushes.White, bold: true));
            InlineDetailHost.Children.Add(simHead);

            var simGrid = new Grid();
            for (int i = 0; i < similar.Count; i++) simGrid.ColumnDefinitions.Add(new());
            for (int i = 0; i < similar.Count; i++)
            {
                var sim = similar[i];
                var card = PosterCard.Build(new PosterCard.Options(
                    Media: sim,
                    Wide: sim.Kind == Kind.Live,
                    GoldAccent: sim.Kind != Kind.Live,
                    ResumeCard: false,
                    IsFavorite: favSnapshot.Contains(sim.Id),
                    IsCompleted: IsCompletedFast(sim),
                    ProgressRatio: ProgressRatio(sim),
                    Subtitle: sim.Caption,
                    AllowRemoveHistory: false,
                    CreateArtHost: CreateArtHost,
                    CardButtonStyle: (Style)FindResource(sim.Kind != Kind.Live ? "CinemaCardButton" : "CardButton"),
                    IconButtonStyle: (Style)FindResource("IconButton"),
                    OnPrimary: ShowDetails,
                    OnPlay: Open,
                    OnDetails: ShowDetails,
                    OnToggleFavorite: ToggleCardFavorite));
                card.Margin = new(0, 0, i == similar.Count - 1 ? 0 : 12, 0);
                Grid.SetColumn(card, i);
                simGrid.Children.Add(card);
            }
            InlineDetailHost.Children.Add(simGrid);
        }

        InlineDetailLayer.Visibility = Visibility.Visible;
        InlineDetailScroll.ScrollToTop();
        Motion.AnimatePageEnter(InlineDetailHost);
    }

    async Task LoadXtreamEpisodesAsync(Media m, TextBlock statusText, StackPanel epHost, Action<StackPanel, List<Media>> render, int stamp)
    {
        try
        {
            using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            var list = await Playlist.EpisodesAsync(m, cancel.Token);
            if (stamp != detailsVersion || !IsDetailsOpen) return;
            if (list.Count == 0) { statusText.Text = Strings.Get("details.episodes_none"); return; }
            statusText.Visibility = Visibility.Collapsed;
            render(epHost, list);
        }
        catch
        {
            if (stamp == detailsVersion && IsDetailsOpen)
                statusText.Text = Strings.Get("details.episodes_failed");
        }
    }

    async void SourceClick(object s, RoutedEventArgs e) =>
        await OpenSourceForm(activeSourceConfig?.IsXtream == true);

    internal async Task OpenSourceForm(bool xtreamMode)
    {
        if (load != null) { load.Cancel(); return; }
        var previous = activeSourceConfig;
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var form = new StackPanel { Margin = new(24, 18, 24, 22) };
        scroll.Content = form;

        var modeBar = new Grid { Margin = new(0, 0, 0, 14) };
        modeBar.ColumnDefinitions.Add(new());
        modeBar.ColumnDefinitions.Add(new());

        var m3uTabBtn = new Button { Padding = new(10, 9, 10, 9), Margin = new(0, 0, 5, 0) };
        var xtreamTabBtn = new Button { Padding = new(10, 9, 10, 9), Margin = new(5, 0, 0, 0) };
        Grid.SetColumn(m3uTabBtn, 0);
        Grid.SetColumn(xtreamTabBtn, 1);
        modeBar.Children.Add(m3uTabBtn);
        modeBar.Children.Add(xtreamTabBtn);
        form.Children.Add(modeBar);

        if (previous != null && !demo)
        {
            var infoLabel = Icons.Label(IconKind.Info, Strings.Get("source.current_loaded"), 14, 12, Theme.Cyan, Paint("#CBE6FF"), bold: false, gap: 8);
            infoLabel.HorizontalAlignment = HorizontalAlignment.Left;
            var infoBar = new Border
            {
                Background = Paint("#1C2836"),
                BorderBrush = Paint("#365678"),
                BorderThickness = new(1),
                CornerRadius = new(7),
                Padding = new(11, 8, 11, 8),
                Margin = new(0, 0, 0, 10),
                Child = infoLabel
            };
            form.Children.Add(infoBar);
        }

        var address = new TextBox();
        var user = new TextBox();
        var password = new PasswordBox();
        var passHint = Text(Strings.Get("source.pass_keep_hint"), 11, Theme.DimSoft);
        passHint.Margin = new(0, 3, 0, 0);
        var epgAddress = new TextBox();
        var remember = new CheckBox
        {
            Content = Strings.Get("source.remember"),
            IsChecked = activeSourceRemembered,
            Margin = new(0, 14, 0, 16)
        };

        Action<bool>? closeModal = null;
        SourceConfig? selectedSource = null;

        var authError = Text(Strings.Get("source.error_auth"), 12, Theme.Coral);
        authError.TextWrapping = TextWrapping.Wrap;
        authError.Margin = new(0, 0, 0, 10);
        authError.Visibility = Visibility.Collapsed;

        bool ConfirmSource()
        {
            if (string.IsNullOrWhiteSpace(address.Text)) return false;
            selectedSource = SourcePolicy.Resolve(previous, xtreamMode, address.Text, user.Text, password.Password, epgAddress.Text);
            if (selectedSource is null)
            {
                authError.Visibility = Visibility.Visible;
                if (string.IsNullOrWhiteSpace(user.Text)) user.Focus();
                else password.Focus();
                return true;
            }
            closeModal?.Invoke(true);
            return true;
        }

        void UpdateInheritedFields()
        {
            bool sameAccount = SourcePolicy.MatchesAccount(previous, xtreamMode, address.Text, user.Text);
            passHint.Visibility = sameAccount && xtreamMode && !string.IsNullOrEmpty(previous?.Password)
                ? Visibility.Visible
                : Visibility.Collapsed;

            if (!string.IsNullOrWhiteSpace(epgAddress.Text)
                && SourcePolicy.ResolveGuide(previous, sameAccount, xtreamMode ? password.Password : "", epgAddress.Text).Length == 0)
                epgAddress.Clear();

            authError.Visibility = Visibility.Collapsed;
        }

        void ResetSourceFields()
        {
            bool sameMode = previous?.IsXtream == xtreamMode;
            address.Text = sameMode ? previous!.Location : "";
            user.Text = sameMode ? previous!.User : "";
            password.Clear();
            epgAddress.Text = sameMode ? previous!.EpgLocation ?? "" : "";
            UpdateInheritedFields();
        }

        address.TextChanged += (_, _) => UpdateInheritedFields();
        user.TextChanged += (_, _) => UpdateInheritedFields();
        password.PasswordChanged += (_, _) => UpdateInheritedFields();
        ResetSourceFields();

        TextBlock Label(string text)
        {
            var label = Text(text, 12.5, Paint("#B8BDC9"), bold: true);
            label.Margin = new(0, 10, 0, 5);
            return label;
        }

        var addrLabel = Label(Strings.Get("source.addr_label"));
        form.Children.Add(addrLabel);
        form.Children.Add(address);

        var m3uPickRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 8, 0, 0) };
        var pick = Btn(Icons.Label(IconKind.Folder, Strings.Get("source.pick_m3u"), 14, 12.5, Lime, Brushes.White, bold: true, gap: 7), () =>
        {
            var file = new OpenFileDialog { Filter = Strings.Get("source.m3u_filter") };
            if (file.ShowDialog(this) == true) { address.Text = file.FileName; user.Clear(); password.Clear(); }
        }, "Outline");
        m3uPickRow.Children.Add(pick);
        var sample = Btn(Icons.Label(IconKind.Sparkles, Strings.Get("source.sample_btn"), 14, 12.5, Theme.Cyan, Paint("#DCE8F5"), bold: false, gap: 7), () =>
        {
            address.Text = System.IO.Path.Combine(AppContext.BaseDirectory, "Example", "Test.m3u");
            user.Clear();
            password.Clear();
            epgAddress.Clear();
            ConfirmSource();
        });
        sample.Margin = new(8, 0, 0, 0);
        m3uPickRow.Children.Add(sample);
        form.Children.Add(m3uPickRow);

        var xtreamPanel = new StackPanel();
        xtreamPanel.Children.Add(Label(Strings.Get("source.user_label")));
        xtreamPanel.Children.Add(user);
        xtreamPanel.Children.Add(Label(Strings.Get("source.pass_label")));
        xtreamPanel.Children.Add(password);
        xtreamPanel.Children.Add(passHint);
        form.Children.Add(xtreamPanel);

        form.Children.Add(Label(Strings.Get("source.epg_label")));
        form.Children.Add(epgAddress);
        var epgPickRow = new DockPanel { Margin = new(0, 8, 0, 0) };
        var pickEpg = Btn(Icons.Label(IconKind.Calendar, Strings.Get("source.pick_epg"), 14, 12.5, Gold, Brushes.White, bold: true, gap: 7), () =>
        {
            var file = new OpenFileDialog { Filter = Strings.Get("source.epg_filter") };
            if (file.ShowDialog(this) == true) epgAddress.Text = file.FileName;
        }, "Outline");
        DockPanel.SetDock(pickEpg, Dock.Left);
        epgPickRow.Children.Add(pickEpg);
        var epgNote = Text(Strings.Get("source.epg_note"), 11.5, Paint("#8F94A0"));
        epgNote.VerticalAlignment = VerticalAlignment.Center;
        epgNote.TextWrapping = TextWrapping.Wrap;
        epgNote.Margin = new(10, 0, 0, 0);
        epgPickRow.Children.Add(epgNote);
        form.Children.Add(epgPickRow);

        form.Children.Add(remember);

        void ApplyMode()
        {
            m3uTabBtn.Content = Icons.Label(IconKind.Link, Strings.Get("source.tab_m3u"), 14, 13,
                !xtreamMode ? Theme.LimeInk : Theme.Dim, !xtreamMode ? Theme.LimeInk : Paint("#C4C8D4"), bold: true, gap: 7);
            m3uTabBtn.Background = !xtreamMode ? Lime : Paint("#1B1F28");
            m3uTabBtn.BorderBrush = !xtreamMode ? Lime : Paint("#2CFFFFFF");

            xtreamTabBtn.Content = Icons.Label(IconKind.Server, Strings.Get("source.tab_xtream"), 14, 13,
                xtreamMode ? Theme.LimeInk : Theme.Dim, xtreamMode ? Theme.LimeInk : Paint("#C4C8D4"), bold: true, gap: 7);
            xtreamTabBtn.Background = xtreamMode ? Lime : Paint("#1B1F28");
            xtreamTabBtn.BorderBrush = xtreamMode ? Lime : Paint("#2CFFFFFF");

            m3uPickRow.Visibility = xtreamMode ? Visibility.Collapsed : Visibility.Visible;
            xtreamPanel.Visibility = xtreamMode ? Visibility.Visible : Visibility.Collapsed;
        }
        m3uTabBtn.Click += (_, _) => { if (xtreamMode) { xtreamMode = false; ResetSourceFields(); ApplyMode(); } };
        xtreamTabBtn.Click += (_, _) => { if (!xtreamMode) { xtreamMode = true; ResetSourceFields(); ApplyMode(); } };
        ApplyMode();

        form.Children.Add(authError);
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        var openBtn = Btn(Icons.Label(IconKind.PlayFilled, Strings.Get("source.open_btn"), 13, 13, Theme.LimeInk, Theme.LimeInk, bold: true, filled: true, gap: 7),
            () => ConfirmSource(), "Primary");
        row.Children.Add(openBtn);

        var clear = Btn(Icons.Label(IconKind.Trash, Strings.Get("source.forget_btn"), 13, 12.5, Theme.Coral, Paint("#FF9BA3"), bold: true, gap: 7), () =>
        {
            try { WriteRememberedSource(null); }
            catch { ShowNotice(Strings.Get("source.win_title"), Strings.Get("source.forget_failed")); return; }
            load?.Cancel();
            closeModal?.Invoke(false);
            StopVideo();
            ResetEpg();
            activeSourceConfig = null;
            activeSourceRemembered = false;
            m3uSeriesEpisodes = [];
            items = Demo.Items();
            RebuildSearchIndex();
            episodes.Clear();
            demo = true;
            lastSourceSyncUtc = null;
            if (Environment.GetEnvironmentVariable("REYVU_TEST") == null)
                db.SetSetting("source.last_sync_utc", "");
            UpdateSourceStatusText();
            Go(0);
        }, "DangerOutline");
        clear.Margin = new(10, 0, 0, 0);
        row.Children.Add(clear);
        form.Children.Add(row);

        bool confirmed = await ShowModalAsync(
            Strings.Get("source.win_title"),
            scroll,
            width: 560,
            titleIcon: IconKind.Plus,
            accent: Lime,
            tag: "source",
            wireClose: c => closeModal = c,
            onEnter: ConfirmSource);

        if (confirmed && selectedSource is not null && ReferenceEquals(previous, activeSourceConfig))
            await LoadSource(selectedSource, remembered: remember.IsChecked == true, updateRemembered: true);
    }

    async Task RestoreSource()
    {
        var args = Environment.GetCommandLineArgs();
        if (args.Length > 1 && File.Exists(args[1]))
        {
            await LoadSource(new(System.IO.Path.GetFullPath(args[1]), "", ""), remembered: false);
            return;
        }
        if (!File.Exists(Config)) return;
        try
        {
            var data = ProtectedData.Unprotect(File.ReadAllBytes(Config), null, DataProtectionScope.CurrentUser);
            var stored = JsonSerializer.Deserialize<SourceConfig>(data);
            if (stored is null || string.IsNullOrWhiteSpace(stored.Location)) return;
            await LoadSource(stored with { EpgLocation = stored.EpgLocation ?? "" }, remembered: true);
        }
        catch { UpdateSourceStatusText(error: true); SourceStatus.Text = Strings.Get("rail.source_readd"); }
    }

    static string FriendlySourceError(Exception ex) => ex switch
    {
        FileNotFoundException => Strings.Get("source.error_not_found"),
        TimeoutException => Strings.Get("source.error_timeout"),
        TaskCanceledException => Strings.Get("source.error_timeout"),
        UnauthorizedAccessException => Strings.Get("source.error_auth"),
        InvalidDataException => Strings.Get("source.error_empty"),
        HttpRequestException hre when hre.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => Strings.Get("source.error_auth"),
        HttpRequestException => Strings.Get("source.error_network"),
        IOException => Strings.Get("source.error_network"),
        _ => Strings.Get("source.load_error_msg")
    };

    void WriteRememberedSource(SourceConfig? config)
    {
        var protectedConfig = config is null ? null
            : ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(config), null, DataProtectionScope.CurrentUser);
        SourcePolicy.UpdateRememberedFile(Config, protectedConfig);
    }

    async Task LoadSource(SourceConfig config, bool remembered, bool updateRemembered = false)
    {
        if (load != null) return;
        using var sourceLoad = new CancellationTokenSource(TimeSpan.FromSeconds(75));
        load = sourceLoad;
        var ct = sourceLoad.Token;
        UpdateSourceStatusText(loading: true);
        try
        {
            var result = await Task.Run(() => config.LoadAsync(ct), ct);
            ct.ThrowIfCancellationRequested();
            if (result.Items.Count == 0) throw new InvalidDataException();
            if (updateRemembered)
            {
                try { WriteRememberedSource(remembered ? config : null); }
                catch
                {
                    UpdateSourceStatusText(error: true);
                    if (Environment.GetEnvironmentVariable("REYVU_TEST") == null)
                        ShowNotice(Strings.Get("rail.source_failed"), Strings.Get(remembered ? "source.save_failed" : "source.forget_failed"));
                    return;
                }
            }

            StopVideo();
            ResetEpg();
            activeSourceConfig = config;
            activeSourceRemembered = remembered;
            m3uSeriesEpisodes = result.SeriesEpisodes ?? [];
            items = result.Items;
            RebuildSearchIndex();
            demo = false;
            episodes.Clear();
            cinemaState[2] = (Catalog.AllGroupToken, "featured", 0, 0);
            cinemaState[3] = (Catalog.AllGroupToken, "featured", 0, 0);
            lastSourceSyncUtc = DateTimeOffset.UtcNow;
            if (Environment.GetEnvironmentVariable("REYVU_TEST") == null)
                db.SetSetting("source.last_sync_utc", lastSourceSyncUtc.Value.ToString("O"));
            UpdateSourceStatusText();

            activeSourceOrigin = config.IsXtream && Uri.TryCreate(result.EpgUrls.FirstOrDefault(), UriKind.Absolute, out var xtreamOrigin)
                ? new Uri(xtreamOrigin.GetLeftPart(UriPartial.Path))
                : TryResolveOrigin(config.Location);
            var epgSources = new List<string>();
            if (!string.IsNullOrWhiteSpace(config.EpgLocation))
                epgSources.Add(config.EpgLocation.Trim());
            foreach (var autoUrl in result.EpgUrls)
                if (!epgSources.Contains(autoUrl, StringComparer.OrdinalIgnoreCase))
                    epgSources.Add(autoUrl);
            activeEpgSources = epgSources;

            Go(items.All(m => m.Kind == Kind.Live) ? 1 : 0);
            int nLive = items.Count(m => m.Kind == Kind.Live);
            int nMov = items.Count(m => m.Kind == Kind.Movie);
            int nSer = items.Count(m => m.Kind == Kind.Series);
            ShowToast(Strings.Format("welcome.source_summary_fmt", nLive, nMov, nSer), IconKind.CheckCircle, Lime);

            if (activeEpgSources.Count > 0)
                _ = LoadEpgAsync(activeEpgSources, activeSourceOrigin);
            else
                UpdateEpgIndicators();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            SourceStatus.Text = Strings.Get("rail.load_stopped");
            SourceDot.Fill = Theme.Amber;
        }
        catch (Exception ex)
        {
            UpdateSourceStatusText(error: true);
            if (Environment.GetEnvironmentVariable("REYVU_TEST") == null)
                ShowNotice(Strings.Get("rail.source_failed"), FriendlySourceError(ex));
        }
        finally
        {
            load = null;
            if (SourceStatus.Text == Strings.Get("rail.loading_cancel"))
                UpdateSourceStatusText();
        }
    }

    static Uri? TryResolveOrigin(string location)
    {
        if (string.IsNullOrWhiteSpace(location)) return null;
        if (Uri.TryCreate(location, UriKind.Absolute, out var abs)) return abs;
        try { return new Uri(System.IO.Path.GetFullPath(location)); }
        catch { return null; }
    }

    void ResetEpg()
    {
        epgVersion++;
        try { epgLoad?.Cancel(); } catch { }
        epgLoad?.Dispose();
        epgLoad = null;
        epgGuide = EpgGuide.Empty;
        activeEpgSources = [];
        activeSourceOrigin = null;
        epgLoading = false;
        epgStatusText = "";
        epgErrorText = null;
        UpdateEpgIndicators();
    }

    internal async Task LoadEpgAsync(IEnumerable<string> sources, Uri? origin = null, DateTimeOffset? referenceNowUtc = null)
    {
        var sourceList = sources.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (sourceList.Count == 0)
        {
            epgLoading = false;
            epgStatusText = "";
            epgErrorText = null;
            UpdateEpgIndicators();
            return;
        }

        var stamp = ++epgVersion;
        try { epgLoad?.Cancel(); } catch { }
        epgLoad?.Dispose();
        epgLoad = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        var ct = epgLoad.Token;

        epgLoading = true;
        epgErrorText = null;
        epgStatusText = Strings.Get("live.epg_loading");
        UpdateEpgIndicators();

        try
        {
            var now = referenceNowUtc ?? DateTimeOffset.UtcNow;
            var allowedKeys = BuildAllowedEpgKeys();
            var res = await Task.Run(() => Xmltv.LoadAsync(sourceList, origin, now, TimeSpan.FromHours(6), TimeSpan.FromHours(48), ct, allowedKeys), ct);
            if (stamp != epgVersion) return;

            epgLoading = false;
            if (res.SourcesLoaded > 0 && res.Guide.HasData)
            {
                epgGuide = res.Guide;
                epgErrorText = res.ErrorMessage;
                epgStatusText = Strings.Format("live.epg_updated", res.Guide.ChannelCount);
            }
            else if (res.SourcesLoaded > 0)
            {
                epgGuide = res.Guide;
                epgErrorText = null;
                epgStatusText = Strings.Get("live.epg_no_current");
            }
            else
            {
                epgErrorText = res.ErrorMessage ?? Strings.Get("live.epg_fetch_failed");
                epgStatusText = epgErrorText;
            }
        }
        catch (OperationCanceledException)
        {
            if (stamp != epgVersion) return;
            epgLoading = false;
            epgStatusText = Strings.Get("live.epg_cancelled");
        }
        catch
        {
            if (stamp != epgVersion) return;
            epgLoading = false;
            epgErrorText = Strings.Get("live.epg_read_failed");
            epgStatusText = epgErrorText;
        }

        if (stamp != epgVersion) return;
        RefreshEpgUi();
    }

    HashSet<string>? BuildAllowedEpgKeys()
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in items)
        {
            if (m.Kind != Kind.Live) continue;
            AddKey(m.EpgId);
            AddKey(m.TvgName);
            AddKey(m.Title);
        }
        return keys.Count > 0 ? keys : null;

        void AddKey(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return;
            var trimmed = raw.Trim();
            keys.Add(trimmed);
            var norm = Library.Normalize(trimmed);
            if (norm.Length > 0) keys.Add(norm);
        }
    }

    async void RefreshEpgClick(object s, RoutedEventArgs e)
    {
        if (demo) return;
        if (activeEpgSources.Count == 0)
        {
            await PromptManualEpgAsync();
            return;
        }
        await LoadEpgAsync(activeEpgSources, activeSourceOrigin);
    }

    async Task PromptManualEpgAsync()
    {
        if (activeSourceConfig is not SourceConfig source) return;
        var form = new StackPanel { Margin = new(24, 20, 24, 22) };
        var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 0, 0, 10) };
        var ic = Icons.Create(IconKind.Calendar, 20, Gold);
        ic.Margin = new(0, 0, 10, 0);
        head.Children.Add(ic);
        head.Children.Add(Text(Strings.Get("epg_dlg.title"), 19, Brushes.White, bold: true));
        form.Children.Add(head);

        var lbl = Text(Strings.Get("epg_dlg.label"), 13, Dim);
        lbl.Margin = new(0, 4, 0, 6);
        form.Children.Add(lbl);

        var epgInput = new TextBox { Text = source.EpgLocation };
        form.Children.Add(epgInput);

        Action<bool>? closeModal = null;
        var pick = Btn(Icons.Label(IconKind.Folder, Strings.Get("source.pick_epg"), 14, 12.5, Gold, Brushes.White, gap: 7), () =>
        {
            var file = new OpenFileDialog { Filter = Strings.Get("source.epg_filter") };
            if (file.ShowDialog(this) == true) epgInput.Text = file.FileName;
        }, "Outline");
        pick.HorizontalAlignment = HorizontalAlignment.Left;
        pick.Margin = new(0, 10, 0, 18);
        form.Children.Add(pick);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = Btn(Strings.Get("common.cancel"), () => closeModal?.Invoke(false), "Outline");
        cancel.Margin = new(0, 0, 10, 0);
        var loadBtn = Btn(Icons.Label(IconKind.Refresh, Strings.Get("epg_dlg.load_btn"), 13, 13, Theme.LimeInk, Theme.LimeInk, gap: 7), () =>
        {
            if (!string.IsNullOrWhiteSpace(epgInput.Text)) closeModal?.Invoke(true);
        }, "Primary");
        actions.Children.Add(cancel);
        actions.Children.Add(loadBtn);
        form.Children.Add(actions);

        bool confirmed = await ShowModalAsync(
            Strings.Get("epg_dlg.win_title"),
            form,
            width: 510,
            titleIcon: IconKind.Calendar,
            accent: Gold,
            tag: "epg",
            wireClose: c => closeModal = c,
            onEnter: () =>
            {
                if (!string.IsNullOrWhiteSpace(epgInput.Text)) { closeModal?.Invoke(true); return true; }
                return false;
            });

        if (confirmed && ReferenceEquals(source, activeSourceConfig))
        {
            var updated = source with { EpgLocation = epgInput.Text.Trim() };
            if (activeSourceRemembered)
            {
                try { WriteRememberedSource(updated); }
                catch
                {
                    ShowNotice(Strings.Get("epg_dlg.title"), Strings.Get("source.save_failed"));
                    return;
                }
            }
            activeSourceConfig = updated;
            activeEpgSources = [updated.EpgLocation];
            await LoadEpgAsync(activeEpgSources, activeSourceOrigin);
        }
    }

    void UpdateEpgIndicators()
    {
        bool onLive = tab == 1 && Search.Text.Trim().Length == 0;
        bool show = !demo && onLive;
        EpgGuideBtn.Visibility = onLive ? Visibility.Visible : Visibility.Collapsed;
        EpgRefreshBtn.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        EpgRefreshBtn.IsEnabled = !epgLoading;
        EpgStatusBar.Visibility = show && !string.IsNullOrWhiteSpace(epgStatusText) ? Visibility.Visible : Visibility.Collapsed;
        EpgStatusBar.Text = epgStatusText;
        EpgStatusBar.Foreground = !string.IsNullOrWhiteSpace(epgErrorText) && !epgGuide.HasData
            ? Theme.Coral
            : Paint("#959AA6");
        UpdateShimmerState();
    }

    void RefreshEpgUi()
    {
        UpdateEpgIndicators();
        if (IsEpgGuideOpen)
            epgTimelineView?.Refresh();
        if (Browse.IsVisible)
        {
            RefreshChannelRowSubtitles();
            if (current == null && SelectedBrowseMedia() is Media sel && sel.Kind == Kind.Live)
                Preview(sel);
        }
        else if (tab == 0 && current == null && !IsDetailsOpen)
        {
            Redraw();
        }
        UpdateNowPlayingSubtitle();
    }

    void Open(Media m)
    {
        if (demo) { SourceClick(this, new()); return; }
        if (m.Kind == Kind.Series && (m.Url.Contains("action=get_series_info", StringComparison.OrdinalIgnoreCase) || m3uSeriesEpisodes.ContainsKey(m.Id)))
        {
            ShowDetails(m);
            return;
        }
        if (m.Kind == Kind.Live && (!Browse.IsVisible || SelectedBrowseMedia()?.Id != m.Id))
        {
            Go(1, m.Id);
        }
        Start(m);
    }
}
