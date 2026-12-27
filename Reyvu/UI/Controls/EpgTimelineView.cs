using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Reyvu.Core;
using Reyvu.UI;
using Media = Reyvu.Core.Media;

namespace Reyvu.UI.Controls;

/// <summary>
/// Custom Panel that lays out EPG program blocks proportionally using attached (StartFraction, WidthFraction)
/// properties inside MeasureOverride/ArrangeOverride so virtualized ListBox recycling has zero SizeChanged churn.
/// </summary>
internal sealed class EpgTrackPanel : Panel
{
    public static readonly DependencyProperty StartFractionProperty =
        DependencyProperty.RegisterAttached("StartFraction", typeof(double), typeof(EpgTrackPanel),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsParentArrange));

    public static readonly DependencyProperty WidthFractionProperty =
        DependencyProperty.RegisterAttached("WidthFraction", typeof(double), typeof(EpgTrackPanel),
            new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsParentArrange));

    public static readonly DependencyProperty IsNowMarkerProperty =
        DependencyProperty.RegisterAttached("IsNowMarker", typeof(bool), typeof(EpgTrackPanel),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsParentArrange));

    public static void SetStartFraction(DependencyObject obj, double value) => obj.SetValue(StartFractionProperty, value);
    public static double GetStartFraction(DependencyObject obj) => (double)obj.GetValue(StartFractionProperty);
    public static void SetWidthFraction(DependencyObject obj, double value) => obj.SetValue(WidthFractionProperty, value);
    public static double GetWidthFraction(DependencyObject obj) => (double)obj.GetValue(WidthFractionProperty);
    public static void SetIsNowMarker(DependencyObject obj, bool value) => obj.SetValue(IsNowMarkerProperty, value);
    public static bool GetIsNowMarker(DependencyObject obj) => (bool)obj.GetValue(IsNowMarkerProperty);

    protected override Size MeasureOverride(Size availableSize)
    {
        double w = double.IsInfinity(availableSize.Width) ? 600 : availableSize.Width;
        double h = double.IsInfinity(availableSize.Height) ? 50 : availableSize.Height;
        foreach (UIElement child in InternalChildren)
        {
            if (GetIsNowMarker(child))
            {
                child.Measure(new Size(2, h));
            }
            else
            {
                double wf = Math.Clamp(GetWidthFraction(child), 0.01, 1.0);
                double cw = Math.Max(12, Math.Floor(w * wf) - 3);
                child.Measure(new Size(cw, Math.Max(0, h - 6)));
            }
        }
        return new Size(w, h);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double w = finalSize.Width;
        double h = finalSize.Height;
        foreach (UIElement child in InternalChildren)
        {
            if (GetIsNowMarker(child))
            {
                double sf = Math.Clamp(GetStartFraction(child), 0.0, 1.0);
                double x = Math.Round(w * sf);
                child.Arrange(new Rect(x - 1, 0, 2, h));
            }
            else
            {
                double sf = Math.Clamp(GetStartFraction(child), 0.0, 0.99);
                double wf = Math.Clamp(GetWidthFraction(child), 0.01, 1.0 - sf);
                double x = Math.Round(w * sf) + 1.5;
                double cw = Math.Max(8, Math.Round(w * wf) - 3);
                child.Arrange(new Rect(x, 3, cw, Math.Max(0, h - 6)));
            }
        }
        return finalSize;
    }
}

public sealed class EpgTimelineView : Grid
{
    readonly Func<IReadOnlyList<Media>> _getLiveChannels;
    readonly Func<EpgGuide> _getGuide;
    readonly Func<bool> _isDemoMode;
    readonly Func<bool> _hasEpgSource;
    readonly Action _onClose;
    readonly Action<Media> _onTune;
    readonly Action _onRefreshEpg;
    readonly Style _pillStyle;
    readonly Style _primaryStyle;
    readonly Style _outlineStyle;

    readonly TextBlock _titleText;
    readonly TextBlock _summaryBadge;
    readonly TextBox _searchBox;
    readonly TextBlock _searchHint;
    readonly Button _onlyEpgBtn;
    readonly Button _refreshEpgBtn;
    readonly Border _demoBanner;
    readonly TextBlock _demoBannerText;
    readonly Border _timeHeaderChannelCol;
    readonly Grid _timeSlotsGrid;
    readonly ListBox _rowsList;
    readonly TextBlock _emptyText;
    readonly TextBlock _selChannelText;
    readonly TextBlock _selTitleText;
    readonly TextBlock _selMetaText;
    readonly Button _watchSelectedBtn;
    readonly DispatcherTimer _searchDebounce = new() { Interval = TimeSpan.FromMilliseconds(140) };

    DateTimeOffset _windowStartUtc;
    bool _onlyWithEpg;
    bool _suppressSearch;
    Media? _selectedChannel;
    EpgTimelineSnapshot? _lastSnapshot;

    public EpgTimelineView(
        Func<IReadOnlyList<Media>> getLiveChannels,
        Func<EpgGuide> getGuide,
        Func<bool> isDemoMode,
        Func<bool> hasEpgSource,
        Action onClose,
        Action<Media> onTune,
        Action onRefreshEpg,
        Style pillStyle,
        Style primaryStyle,
        Style outlineStyle)
    {
        _getLiveChannels = getLiveChannels;
        _getGuide = getGuide;
        _isDemoMode = isDemoMode;
        _hasEpgSource = hasEpgSource;
        _onClose = onClose;
        _onTune = onTune;
        _onRefreshEpg = onRefreshEpg;
        _pillStyle = pillStyle;
        _primaryStyle = primaryStyle;
        _outlineStyle = outlineStyle;

        _windowStartUtc = EpgTimelineBuilder.AlignWindowStart(DateTimeOffset.UtcNow);
        Margin = new Thickness(20, 4, 20, 16);

        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // toolbar
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // demo banner
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // time header
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // virtualized list
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // bottom detail bar

        // === Row 0: Responsive Toolbar (2-line compact stack avoids clipping at 880 DIP) ===
        var toolbar = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };

        var topLineHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var leftGroup = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var backBtn = new Button
        {
            Style = _pillStyle,
            Padding = new Thickness(12, 6, 14, 6),
            Margin = new Thickness(0, 0, 12, 0),
            Content = Icons.Label(IconKind.ChevronLeft, Strings.Get("common.back"), 14, 12.5, Brushes.White, Brushes.White, bold: true, gap: 5)
        };
        backBtn.Click += (_, _) => _onClose();
        leftGroup.Children.Add(backBtn);

        _titleText = new TextBlock { FontSize = 16.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        leftGroup.Children.Add(_titleText);

        var sumPill = new Border
        {
            Background = Theme.Paint("#20FFFFFF"),
            BorderBrush = Theme.Paint("#2EFFFFFF"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(8, 2.5, 8, 2.5),
            Margin = new Thickness(10, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        _summaryBadge = new TextBlock { FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Theme.Paint("#D0D6E4") };
        sumPill.Child = _summaryBadge;
        DockPanel.SetDock(sumPill, Dock.Right);
        topLineHeader.Children.Add(sumPill);
        topLineHeader.Children.Add(leftGroup);
        toolbar.Children.Add(topLineHeader);

        var controlsWrap = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        var searchBorder = new Border
        {
            Width = 210,
            Height = 32,
            Background = Theme.Paint("#800D1017"),
            BorderBrush = Theme.SpecularBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Margin = new Thickness(0, 2, 8, 2)
        };
        var searchDock = new DockPanel { Margin = new Thickness(9, 0, 6, 0) };
        var searchIc = Icons.Create(IconKind.Search, 13, Theme.DimSoft);
        DockPanel.SetDock(searchIc, Dock.Left);
        searchDock.Children.Add(searchIc);
        var searchGrid = new Grid();
        _searchHint = new TextBlock
        {
            FontSize = 11.5,
            Foreground = Theme.Paint("#8A90A0"),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 0, 0),
            IsHitTestVisible = false
        };
        _searchBox = new TextBox
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(6, 0, 2, 0),
            FontSize = 11.5,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        _searchBox.TextChanged += (_, _) =>
        {
            _searchHint.Visibility = _searchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
            if (_suppressSearch) return;
            _searchDebounce.Stop();
            if (_searchBox.Text.Length == 0) Refresh();
            else _searchDebounce.Start();
        };
        searchGrid.Children.Add(_searchHint);
        searchGrid.Children.Add(_searchBox);
        searchDock.Children.Add(searchGrid);
        searchBorder.Child = searchDock;
        controlsWrap.Children.Add(searchBorder);

        _onlyEpgBtn = new Button
        {
            Style = _outlineStyle,
            Padding = new Thickness(10, 5, 10, 5),
            FontSize = 11.5,
            Margin = new Thickness(0, 2, 6, 2)
        };
        _onlyEpgBtn.Click += (_, _) =>
        {
            _onlyWithEpg = !_onlyWithEpg;
            Refresh();
        };
        controlsWrap.Children.Add(_onlyEpgBtn);

        var prevBtn = MakeTimeBtn(() => ShiftWindowHours(-2));
        prevBtn.Name = "PrevWinBtn";
        var nowBtn = MakeTimeBtn(JumpToNow);
        nowBtn.Name = "NowWinBtn";
        var nextBtn = MakeTimeBtn(() => ShiftWindowHours(2));
        nextBtn.Name = "NextWinBtn";
        controlsWrap.Children.Add(prevBtn);
        controlsWrap.Children.Add(nowBtn);
        controlsWrap.Children.Add(nextBtn);

        _refreshEpgBtn = new Button
        {
            Style = _outlineStyle,
            Padding = new Thickness(10, 5, 10, 5),
            FontSize = 11.5,
            Margin = new Thickness(4, 2, 0, 2)
        };
        _refreshEpgBtn.Click += (_, _) => _onRefreshEpg();
        controlsWrap.Children.Add(_refreshEpgBtn);

        toolbar.Children.Add(controlsWrap);
        SetRow(toolbar, 0);
        Children.Add(toolbar);

        // === Row 1: Demo Banner ===
        _demoBanner = new Border
        {
            Background = Theme.Paint("#22F6C453"),
            BorderBrush = Theme.Paint("#4CF6C453"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 6, 12, 6),
            Margin = new Thickness(0, 0, 0, 8),
            Visibility = Visibility.Collapsed
        };
        var bannerRow = new StackPanel { Orientation = Orientation.Horizontal };
        var bIcon = Icons.Create(IconKind.Info, 13.5, Theme.Amber);
        bIcon.Margin = new Thickness(0, 0, 7, 0);
        bannerRow.Children.Add(bIcon);
        _demoBannerText = new TextBlock { FontSize = 11.5, Foreground = Theme.Paint("#F6D993"), TextWrapping = TextWrapping.Wrap };
        bannerRow.Children.Add(_demoBannerText);
        _demoBanner.Child = bannerRow;
        SetRow(_demoBanner, 1);
        Children.Add(_demoBanner);

        // === Row 2: Time Header ===
        var timeHeader = new Border
        {
            Background = Theme.Paint("#B0131823"),
            BorderBrush = Theme.Paint("#26FFFFFF"),
            BorderThickness = new Thickness(1, 1, 1, 0),
            CornerRadius = new CornerRadius(10, 10, 0, 0),
            Height = 32
        };
        var thGrid = new Grid();
        thGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(196) });
        thGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        _timeHeaderChannelCol = new Border
        {
            BorderBrush = Theme.Paint("#1EFFFFFF"),
            BorderThickness = new Thickness(0, 0, 1, 0),
            Padding = new Thickness(12, 0, 8, 0)
        };
        _timeHeaderChannelCol.Child = new TextBlock
        {
            Text = Strings.Get("browse.channels"),
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = Theme.Paint("#AEB6C8"),
            VerticalAlignment = VerticalAlignment.Center
        };
        SetColumn(_timeHeaderChannelCol, 0);
        thGrid.Children.Add(_timeHeaderChannelCol);

        _timeSlotsGrid = new Grid();
        SetColumn(_timeSlotsGrid, 1);
        thGrid.Children.Add(_timeSlotsGrid);
        timeHeader.Child = thGrid;
        SetRow(timeHeader, 2);
        Children.Add(timeHeader);

        // === Row 3: Virtualized Channels/Programs ListBox ===
        var listBorder = new Border
        {
            Background = Theme.Paint("#8C0F131D"),
            BorderBrush = Theme.Paint("#26FFFFFF"),
            BorderThickness = new Thickness(1),
            ClipToBounds = true
        };
        var listHost = new Grid();

        _rowsList = new ListBox
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0)
        };
        ScrollViewer.SetCanContentScroll(_rowsList, true);
        ScrollViewer.SetHorizontalScrollBarVisibility(_rowsList, ScrollBarVisibility.Disabled);
        VirtualizingPanel.SetIsVirtualizing(_rowsList, true);
        VirtualizingPanel.SetVirtualizationMode(_rowsList, VirtualizationMode.Recycling);
        _rowsList.ItemContainerStyle = BuildRowContainerStyle();
        _rowsList.ItemTemplate = BuildRowDataTemplate();
        listHost.Children.Add(_rowsList);

        _emptyText = new TextBlock
        {
            FontSize = 14,
            Foreground = Theme.Dim,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed
        };
        listHost.Children.Add(_emptyText);
        listBorder.Child = listHost;
        SetRow(listBorder, 3);
        Children.Add(listBorder);

        // === Row 4: Selected Program Detail Bar ===
        var detailBar = new Border
        {
            Background = Theme.Paint("#CC131824"),
            BorderBrush = Theme.Paint("#26FFFFFF"),
            BorderThickness = new Thickness(1, 0, 1, 1),
            CornerRadius = new CornerRadius(0, 0, 10, 10),
            Padding = new Thickness(14, 10, 14, 10),
            MinHeight = 56
        };
        var detailDock = new DockPanel();
        _watchSelectedBtn = new Button
        {
            Style = _primaryStyle,
            Padding = new Thickness(16, 7, 18, 7),
            VerticalAlignment = VerticalAlignment.Center,
            IsEnabled = false,
            Content = Icons.Label(IconKind.PlayFilled, Strings.CleanLabel("common.watch"), 13, 12.5, Theme.LimeInk, Theme.LimeInk, bold: true, filled: true, gap: 6)
        };
        _watchSelectedBtn.Click += (_, _) =>
        {
            if (_selectedChannel != null) _onTune(_selectedChannel);
        };
        DockPanel.SetDock(_watchSelectedBtn, Dock.Right);
        detailDock.Children.Add(_watchSelectedBtn);

        var detailText = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
        var topLine = new StackPanel { Orientation = Orientation.Horizontal };
        _selChannelText = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.Bold, Foreground = Theme.Lime, Margin = new Thickness(0, 0, 10, 0) };
        _selMetaText = new TextBlock { FontSize = 11.5, Foreground = Theme.Paint("#AEB6C8") };
        topLine.Children.Add(_selChannelText);
        topLine.Children.Add(_selMetaText);
        _selTitleText = new TextBlock { FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) };
        detailText.Children.Add(topLine);
        detailText.Children.Add(_selTitleText);
        detailDock.Children.Add(detailText);
        detailBar.Child = detailDock;
        SetRow(detailBar, 4);
        Children.Add(detailBar);

        _searchDebounce.Tick += (_, _) => { _searchDebounce.Stop(); Refresh(); };
        SizeChanged += (_, _) =>
        {
            thGrid.ColumnDefinitions[0].Width = new GridLength(196);
        };

        void UpdateTimeButtonTexts()
        {
            prevBtn.Content = Strings.Get("epg_grid.prev_window");
            nowBtn.Content = Strings.Get("epg_grid.now_btn");
            nextBtn.Content = Strings.Get("epg_grid.next_window");
        }
        _prevBtn = prevBtn;
        _nowBtn = nowBtn;
        _nextBtn = nextBtn;
        _backBtn = backBtn;
        UpdateTimeButtonTexts();
        Refresh();
    }

    readonly Button _prevBtn;
    readonly Button _nowBtn;
    readonly Button _nextBtn;
    readonly Button _backBtn;

    Button MakeTimeBtn(Action onClick)
    {
        var b = new Button
        {
            Style = _outlineStyle,
            Padding = new Thickness(9, 5, 9, 5),
            FontSize = 11.5,
            Margin = new Thickness(0, 2, 4, 2)
        };
        b.Click += (_, _) => onClick();
        return b;
    }

    Style BuildRowContainerStyle()
    {
        var style = new Style(typeof(ListBoxItem));
        style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
        var tmpl = new ControlTemplate(typeof(ListBoxItem));
        var bd = new FrameworkElementFactory(typeof(Border));
        bd.SetValue(Border.BorderBrushProperty, Theme.Paint("#18FFFFFF"));
        bd.SetValue(Border.BorderThicknessProperty, new Thickness(0, 0, 0, 1));
        bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        bd.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        tmpl.VisualTree = bd;
        style.Setters.Add(new Setter(Control.TemplateProperty, tmpl));
        return style;
    }

    sealed class RowViewModel
    {
        public RowViewModel(EpgTimelineRow row, double? nowMarkerFraction, Action<Media, EpgTimelineBlock?> onSelect, Action<Media> onTune)
        {
            Row = row;
            NowMarkerFraction = nowMarkerFraction;
            OnSelect = onSelect;
            OnTune = onTune;
        }
        public EpgTimelineRow Row { get; }
        public Media Channel => Row.Channel;
        public double? NowMarkerFraction { get; }
        public Action<Media, EpgTimelineBlock?> OnSelect { get; }
        public Action<Media> OnTune { get; }
        public string IndexText => Row.Index.ToString("D2");
        public string ChannelTitle => Row.Channel.Title;
        public string ChannelGroup => Row.Channel.Group;
        public Brush AccentBrush => Theme.CategoryBrush(Row.Channel.Group, Kind.Live);
    }

    DataTemplate BuildRowDataTemplate()
    {
        var dt = new DataTemplate(typeof(RowViewModel));
        var root = new FrameworkElementFactory(typeof(EpgRowElement));
        root.SetBinding(EpgRowElement.ViewModelProperty, new System.Windows.Data.Binding());
        dt.VisualTree = root;
        return dt;
    }

    sealed class EpgRowElement : Grid
    {
        public static readonly DependencyProperty ViewModelProperty =
            DependencyProperty.Register(nameof(ViewModel), typeof(RowViewModel), typeof(EpgRowElement),
                new PropertyMetadata(null, (d, _) => ((EpgRowElement)d).BindRow()));

        public RowViewModel? ViewModel
        {
            get => (RowViewModel?)GetValue(ViewModelProperty);
            set => SetValue(ViewModelProperty, value);
        }

        readonly Border _accentBar;
        readonly TextBlock _idxText;
        readonly TextBlock _nameText;
        readonly TextBlock _grpText;
        readonly EpgTrackPanel _track;

        public EpgRowElement()
        {
            Height = 56;
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(196) });
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var chBorder = new Border
            {
                Background = Theme.Paint("#68121622"),
                BorderBrush = Theme.Paint("#1EFFFFFF"),
                BorderThickness = new Thickness(0, 0, 1, 0),
                Padding = new Thickness(10, 6, 8, 6),
                Cursor = Cursors.Hand
            };
            chBorder.MouseLeftButtonDown += (_, e) =>
            {
                if (ViewModel is not { } vm) return;
                if (e.ClickCount == 2) vm.OnTune(vm.Channel);
                else vm.OnSelect(vm.Channel, vm.Row.Blocks.FirstOrDefault(b => !b.IsGap));
            };

            var dock = new DockPanel();
            _accentBar = new Border { Width = 3, CornerRadius = new CornerRadius(1.5), Margin = new Thickness(0, 2, 8, 2) };
            DockPanel.SetDock(_accentBar, Dock.Left);
            dock.Children.Add(_accentBar);
            var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var line1 = new StackPanel { Orientation = Orientation.Horizontal };
            _idxText = new TextBlock { FontSize = 10, Foreground = Theme.Paint("#7F879A"), Margin = new Thickness(0, 1, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            _nameText = new TextBlock { FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 142 };
            line1.Children.Add(_idxText);
            line1.Children.Add(_nameText);
            _grpText = new TextBlock { FontSize = 10.5, Foreground = Theme.Paint("#8D95A8"), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(18, 1, 0, 0) };
            textStack.Children.Add(line1);
            textStack.Children.Add(_grpText);
            dock.Children.Add(textStack);
            chBorder.Child = dock;
            SetColumn(chBorder, 0);
            Children.Add(chBorder);

            _track = new EpgTrackPanel { Background = Brushes.Transparent, ClipToBounds = true };
            SetColumn(_track, 1);
            Children.Add(_track);
        }

        void BindRow()
        {
            if (ViewModel is not { } vm) return;
            _accentBar.Background = vm.AccentBrush;
            _idxText.Text = vm.IndexText;
            _nameText.Text = vm.ChannelTitle;
            _grpText.Text = vm.ChannelGroup;

            _track.Children.Clear();
            foreach (var b in vm.Row.Blocks)
            {
                var card = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(8, 4, 8, 4),
                    BorderThickness = new Thickness(1),
                    Cursor = Cursors.Hand,
                    ClipToBounds = true,
                    Background = b.IsOnAir ? Theme.Paint("#2A3B22") : b.IsGap ? Theme.Paint("#40121620") : Theme.Paint("#A6192030"),
                    BorderBrush = b.IsOnAir ? Theme.Lime : b.IsGap ? Theme.Paint("#18FFFFFF") : Theme.Paint("#28FFFFFF")
                };
                var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                if (!b.IsGap && !string.IsNullOrWhiteSpace(b.TimeRange))
                {
                    sp.Children.Add(new TextBlock
                    {
                        Text = b.TimeRange,
                        FontSize = 9.5,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = b.IsOnAir ? Theme.Lime : Theme.Paint("#909AB0"),
                        TextTrimming = TextTrimming.CharacterEllipsis
                    });
                }
                sp.Children.Add(new TextBlock
                {
                    Text = b.Title,
                    FontSize = b.IsGap ? 11 : 12,
                    FontWeight = b.IsOnAir ? FontWeights.Bold : b.IsGap ? FontWeights.Normal : FontWeights.SemiBold,
                    Foreground = b.IsGap ? Theme.Paint("#6E778B") : Brushes.White,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                card.Child = sp;
                card.ToolTip = string.IsNullOrWhiteSpace(b.TimeRange) ? b.Title : $"{b.TimeRange} · {b.Title}";
                var blockRef = b;
                card.MouseLeftButtonDown += (_, e) =>
                {
                    if (e.ClickCount == 2) vm.OnTune(vm.Channel);
                    else vm.OnSelect(vm.Channel, blockRef.IsGap ? null : blockRef);
                    e.Handled = true;
                };
                EpgTrackPanel.SetStartFraction(card, b.StartFraction);
                EpgTrackPanel.SetWidthFraction(card, b.WidthFraction);
                _track.Children.Add(card);
            }

            if (vm.NowMarkerFraction is double nf)
            {
                var nowLine = new Border
                {
                    Background = Theme.Coral,
                    IsHitTestVisible = false,
                    Opacity = 0.9
                };
                EpgTrackPanel.SetIsNowMarker(nowLine, true);
                EpgTrackPanel.SetStartFraction(nowLine, nf);
                _track.Children.Add(nowLine);
            }
        }
    }

    public int VisibleRowCount => _lastSnapshot?.Rows.Count ?? 0;
    public int MatchedWithEpgCount => _lastSnapshot?.MatchedWithEpgCount ?? 0;
    public DateTimeOffset WindowStartUtc => _windowStartUtc;

    public void ShiftWindowHours(int deltaHours)
    {
        _windowStartUtc = _windowStartUtc.AddHours(deltaHours);
        Refresh();
    }

    public void JumpToNow()
    {
        _windowStartUtc = EpgTimelineBuilder.AlignWindowStart(DateTimeOffset.UtcNow);
        Refresh();
    }

    public void SetSearchForTest(string query)
    {
        _suppressSearch = true;
        _searchBox.Text = query;
        _searchHint.Visibility = query.Length == 0 ? Visibility.Visible : Visibility.Hidden;
        _suppressSearch = false;
        Refresh();
    }

    public void SetOnlyWithEpgForTest(bool only)
    {
        _onlyWithEpg = only;
        Refresh();
    }

    public bool TuneFirstRowForTest()
    {
        if (_lastSnapshot == null || _lastSnapshot.Rows.Count == 0) return false;
        _onTune(_lastSnapshot.Rows[0].Channel);
        return true;
    }

    public void Refresh()
    {
        bool demo = _isDemoMode();
        var live = _getLiveChannels();
        var guide = _getGuide();
        var nowUtc = DateTimeOffset.UtcNow;

        _backBtn.Content = Icons.Label(IconKind.ChevronLeft, Strings.Get("common.back"), 14, 12.5, Brushes.White, Brushes.White, bold: true, gap: 5);
        _titleText.Text = Strings.Get("epg_grid.title");
        _searchHint.Text = Strings.Get("epg_grid.search_hint");
        _onlyEpgBtn.Content = Strings.Get("epg_grid.only_with_epg");
        _onlyEpgBtn.Background = _onlyWithEpg ? Theme.Lime : Theme.Paint("#CC181B22");
        _onlyEpgBtn.Foreground = _onlyWithEpg ? Theme.LimeInk : Brushes.White;
        _onlyEpgBtn.BorderBrush = _onlyWithEpg ? Theme.Lime : Theme.Paint("#42FFFFFF");
        _onlyEpgBtn.IsEnabled = !demo;
        _prevBtn.Content = Strings.Get("epg_grid.prev_window");
        _nowBtn.Content = Strings.Get("epg_grid.now_btn");
        _nextBtn.Content = Strings.Get("epg_grid.next_window");
        _refreshEpgBtn.Content = Strings.CleanLabel(_hasEpgSource() ? "live.refresh_guide" : "live.add_epg");
        _refreshEpgBtn.Visibility = demo ? Visibility.Collapsed : Visibility.Visible;
        _demoBanner.Visibility = demo ? Visibility.Visible : Visibility.Collapsed;
        _demoBannerText.Text = Strings.Get("epg_grid.demo_banner");
        _watchSelectedBtn.Content = Icons.Label(IconKind.PlayFilled, Strings.CleanLabel("common.watch"), 13, 12.5, Theme.LimeInk, Theme.LimeInk, bold: true, filled: true, gap: 6);
        if (_timeHeaderChannelCol.Child is TextBlock htb)
            htb.Text = Strings.Get("browse.channels");

        var snap = EpgTimelineBuilder.Build(
            live, guide, nowUtc, _windowStartUtc, EpgTimelineBuilder.DefaultWindowDuration,
            _searchBox.Text, _onlyWithEpg, demo);
        _lastSnapshot = snap;

        _summaryBadge.Text = Strings.Format("epg_grid.channels_summary_fmt", snap.TotalLiveCount, snap.MatchedWithEpgCount);

        _timeSlotsGrid.Children.Clear();
        _timeSlotsGrid.ColumnDefinitions.Clear();
        foreach (var slot in snap.SlotStartsUtc)
        {
            _timeSlotsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var cell = new Border
            {
                BorderBrush = Theme.Paint("#1AFFFFFF"),
                BorderThickness = new Thickness(0, 0, 1, 0),
                Padding = new Thickness(8, 0, 4, 0),
                Child = new TextBlock
                {
                    Text = EpgGuide.FormatTime(slot),
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Theme.Paint("#C2CADC"),
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            SetColumn(cell, _timeSlotsGrid.ColumnDefinitions.Count - 1);
            _timeSlotsGrid.Children.Add(cell);
        }

        var vms = snap.Rows.Select(r => new RowViewModel(r, snap.NowMarkerFraction, SelectProgram, _onTune)).ToList();
        _rowsList.ItemsSource = vms;
        _emptyText.Text = Strings.Get("epg_grid.empty_filter");
        _emptyText.Visibility = vms.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        if (_selectedChannel == null && vms.Count > 0)
            SelectProgram(vms[0].Channel, vms[0].Row.Blocks.FirstOrDefault(b => !b.IsGap));
        else if (_selectedChannel == null)
        {
            _selChannelText.Text = "";
            _selMetaText.Text = "";
            _selTitleText.Text = Strings.Get("epg_grid.select_hint");
            _watchSelectedBtn.IsEnabled = false;
        }
    }

    void SelectProgram(Media channel, EpgTimelineBlock? block)
    {
        _selectedChannel = channel;
        _selChannelText.Text = channel.Title;
        _selMetaText.Text = block != null ? block.TimeRange : "";
        _selTitleText.Text = block != null
            ? (!string.IsNullOrWhiteSpace(block.Program?.Description) ? $"{block.Title} — {block.Program.Description}" : block.Title)
            : Strings.Get("epg_grid.no_data");
        _watchSelectedBtn.IsEnabled = true;
    }
}
