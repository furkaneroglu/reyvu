using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Reyvu.Core;
using Media = Reyvu.Core.Media;

namespace Reyvu.UI;

/// <summary>
/// Two-column cinematic Hero showcase with a floating real WPF Viewport3D poster stage,
/// dominant-color ambient backlight, 3 action buttons (Watch, List, Details),
/// and smooth in-place slide swapping (no full-page Redraw).
/// </summary>
public sealed class HeroShowcase : Border
{
    readonly List<Media> slides;
    readonly bool cinemaAccent;
    readonly bool demoMode;
    readonly Func<Media, double, int, bool, bool, double, bool, Grid> createArtHost;
    readonly Func<Media, bool> hasProgress;
    readonly Func<Media, bool> isFavorite;
    readonly Action<Media> onPlay;
    readonly Action<Media> onDetails;
    readonly Action<Media, Action<bool>> onToggleFav;
    readonly Action<Color> onAmbientColor;
    readonly Action<int>? onSlideChanged;
    readonly Style primaryStyle;
    readonly Style outlineStyle;

    readonly Grid stageGrid;
    readonly Grid backdropHost;
    readonly StackPanel infoHost;
    readonly HeroStage3D stage3D;
    readonly StackPanel controlsHost;

    public int CurrentIndex { get; private set; }
    public bool IsHovered { get; private set; }
    public int SlideCount => slides.Count;

    public HeroShowcase(
        List<Media> slides,
        int initialIndex,
        bool cinemaAccent,
        bool demoMode,
        Func<Media, double, int, bool, bool, double, bool, Grid> createArtHost,
        Func<Media, bool> hasProgress,
        Func<Media, bool> isFavorite,
        Action<Media> onPlay,
        Action<Media> onDetails,
        Action<Media, Action<bool>> onToggleFav,
        Action<Color> onAmbientColor,
        Style primaryStyle,
        Style outlineStyle,
        Action<int>? onSlideChanged = null)
    {
        this.slides = slides;
        this.cinemaAccent = cinemaAccent;
        this.demoMode = demoMode;
        this.createArtHost = createArtHost;
        this.hasProgress = hasProgress;
        this.isFavorite = isFavorite;
        this.onPlay = onPlay;
        this.onDetails = onDetails;
        this.onToggleFav = onToggleFav;
        this.onAmbientColor = onAmbientColor;
        this.primaryStyle = primaryStyle;
        this.outlineStyle = outlineStyle;
        this.onSlideChanged = onSlideChanged;

        double h = cinemaAccent ? 350 : 336;
        Height = h;
        CornerRadius = new CornerRadius(20);
        BorderBrush = Theme.Paint("#24FFFFFF");
        BorderThickness = new Thickness(1);
        ClipToBounds = true;
        Background = Theme.Paint("#0E121B");

        void SyncPauseState() => IsHovered = IsMouseOver || IsKeyboardFocusWithin;
        MouseEnter += (_, _) => SyncPauseState();
        MouseLeave += (_, _) => SyncPauseState();
        IsKeyboardFocusWithinChanged += (_, _) => SyncPauseState();

        stageGrid = new Grid();
        ApplyRoundedClip(stageGrid, 19);

        backdropHost = new Grid { IsHitTestVisible = false };
        stageGrid.Children.Add(backdropHost);

        // Rich directional scrim for effortless typography contrast
        stageGrid.Children.Add(new Border
        {
            Background = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new(Color.FromArgb(245, 9, 12, 20), 0.0),
                    new(Color.FromArgb(215, 9, 12, 20), 0.42),
                    new(Color.FromArgb(110, 9, 12, 20), 0.72),
                    new(Color.FromArgb(80, 9, 12, 20), 1.0)
                }, 0),
            IsHitTestVisible = false
        });
        stageGrid.Children.Add(new Border
        {
            Background = new LinearGradientBrush(Color.FromArgb(10, 9, 12, 20), Color.FromArgb(185, 9, 12, 20), 90),
            IsHitTestVisible = false
        });

        var layout = new Grid { Margin = new Thickness(38, 18, 34, 18) };
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        infoHost = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 28, 8)
        };
        Grid.SetColumn(infoHost, 0);
        layout.Children.Add(infoHost);

        stage3D = new HeroStage3D(width: 174, height: 258, restYawDeg: -4.0, restPitchDeg: 1.0)
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 0, 8, 12)
        };
        stage3D.AttachTrackingSurface(this);
        Grid.SetColumn(stage3D, 1);
        layout.Children.Add(stage3D);

        stageGrid.Children.Add(layout);

        controlsHost = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 26, 16)
        };
        stageGrid.Children.Add(controlsHost);

        Child = stageGrid;
        SetSlide(initialIndex, animate: false);
    }

    public void NextSlide()
    {
        if (slides.Count <= 1) return;
        SetSlide((CurrentIndex + 1) % slides.Count, animate: true);
    }

    public void StepSlide(int delta)
    {
        if (slides.Count <= 1) return;
        SetSlide((CurrentIndex + delta + slides.Count) % slides.Count, animate: true);
    }

    public void SetSlide(int index, bool animate)
    {
        if (slides.Count == 0) return;
        CurrentIndex = ((index % slides.Count) + slides.Count) % slides.Count;
        onSlideChanged?.Invoke(CurrentIndex);

        var m = slides[CurrentIndex];
        var accent = cinemaAccent ? Theme.Gold : Theme.Lime;
        var accentInk = cinemaAccent ? Theme.GoldInk : Theme.LimeInk;

        // 1. Ambient fallback color immediately, upgraded once real artwork decodes
        var fallbackColor = FallbackArtwork.AmbientColor(m, cinemaAccent);
        stage3D.SetAmbientColor(fallbackColor);
        onAmbientColor(fallbackColor);

        // 2. Backdrop art (blurred soft presence behind text + 3D poster)
        backdropHost.Children.Clear();
        var bgArt = createArtHost(m, cinemaAccent ? 350 : 336, 1280, true, cinemaAccent, 19, false);
        backdropHost.Children.Add(bgArt);

        // 3. Floating 3D Poster (2:3)
        var posterArt = createArtHost(m, 258, 360, false, cinemaAccent, 13, true);
        stage3D.SetPosterContent(posterArt);

        // Check real image for ambient color extraction asynchronously
        if (!string.IsNullOrWhiteSpace(m.PosterUrl) && (!m.PosterUrl.StartsWith(Demo.Folder, StringComparison.OrdinalIgnoreCase) || File.Exists(m.PosterUrl)))
        {
            var expectedId = m.Id;
            _ = Task.Run(async () =>
            {
                var bmp = await ArtworkLoader.LoadAsync(m.PosterUrl, 160).ConfigureAwait(false);
                if (bmp == null) return;
                _ = Dispatcher.BeginInvoke(() =>
                {
                    if (slides.Count == 0 || slides[CurrentIndex].Id != expectedId) return;
                    var dom = ArtworkPalette.Extract(bmp, m.PosterUrl, fallbackColor);
                    stage3D.SetAmbientColor(dom);
                    onAmbientColor(dom);
                });
            });
        }

        // 4. Left editorial column
        infoHost.Children.Clear();
        var eyebrowRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        eyebrowRow.Children.Add(new Border
        {
            Width = 24,
            Height = 2.5,
            CornerRadius = new CornerRadius(1.5),
            Background = accent,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 9, 0)
        });
        eyebrowRow.Children.Add(new TextBlock
        {
            Text = m.Kind switch
            {
                Kind.Series => Strings.Get("home.featured_series"),
                Kind.Movie => Strings.Get("home.featured_movie"),
                _ => Strings.Get("common.live_label")
            },
            FontSize = 11.5,
            FontWeight = FontWeights.Bold,
            Foreground = accent
        });
        infoHost.Children.Add(eyebrowRow);

        var title = new TextBlock
        {
            Text = m.Title,
            FontSize = cinemaAccent ? 46 : 44,
            FontWeight = cinemaAccent ? FontWeights.Normal : FontWeights.Bold,
            FontFamily = cinemaAccent ? new FontFamily("Georgia") : new FontFamily("Segoe UI"),
            Foreground = cinemaAccent ? Theme.Paint("#FBF5EE") : Brushes.White,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxHeight = 62,
            Margin = new Thickness(0, 8, 0, 8)
        };
        infoHost.Children.Add(title);

        var metaRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 0) };
        if (m.HasRating)
        {
            var imdbStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var star = Icons.Create(IconKind.StarFilled, 11, Theme.Paint("#F5C518"), filled: true);
            star.Margin = new Thickness(0, 0, 4, 0);
            imdbStack.Children.Add(star);
            imdbStack.Children.Add(new TextBlock
            {
                Text = Strings.Format("common.imdb_badge", m.RatingText),
                FontSize = 11.5,
                FontWeight = FontWeights.Bold,
                Foreground = Theme.Paint("#FFF4CC")
            });
            metaRow.Children.Add(new Border
            {
                Background = Theme.Paint("#D9181510"),
                BorderBrush = Theme.Paint("#77F5C518"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(99),
                Padding = new Thickness(9, 3, 10, 3),
                Margin = new Thickness(0, 0, 7, 0),
                Child = imdbStack
            });
        }
        if (m.Year > 0)
            metaRow.Children.Add(MakeMetaChip(m.Year.ToString(), Theme.Paint("#E6EAF4")));
        if (!string.IsNullOrWhiteSpace(m.Group))
            metaRow.Children.Add(MakeMetaChip(m.Group, accent));
        if (!string.IsNullOrWhiteSpace(m.LocalizedDurationText))
            metaRow.Children.Add(MakeMetaChip(m.LocalizedDurationText, Theme.Paint("#CED4E2")));
        if (metaRow.Children.Count > 0)
            infoHost.Children.Add(metaRow);

        if (!string.IsNullOrWhiteSpace(m.Description))
        {
            infoHost.Children.Add(new TextBlock
            {
                Text = m.Description,
                FontSize = 14,
                LineHeight = 21,
                Foreground = Theme.Paint("#DDE2ED"),
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 520,
                MaxHeight = 46,
                HorizontalAlignment = HorizontalAlignment.Left,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 12, 0, 0)
            });
        }

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 22, 0, 0) };
        var playLabel = demoMode
            ? Strings.CleanLabel("rail.add_source")
            : Strings.CleanLabel(hasProgress(m) ? "common.resume" : "common.watch");
        var playBtn = new Button
        {
            Style = primaryStyle,
            Padding = new Thickness(18, 10, 20, 10),
            Content = Icons.Label(demoMode ? IconKind.Plus : IconKind.PlayFilled, playLabel, 14, 13.5, accentInk, accentInk, bold: true, filled: !demoMode, gap: 8)
        };
        playBtn.Click += (_, _) => onPlay(m);
        actions.Children.Add(playBtn);

        bool saved = isFavorite(m);
        var favBtn = new Button
        {
            Style = outlineStyle,
            Padding = new Thickness(14, 10, 16, 10),
            Margin = new Thickness(10, 0, 0, 0)
        };
        void RefreshFav(bool f)
        {
            favBtn.Content = Icons.Label(
                f ? IconKind.HeartFilled : IconKind.Heart,
                Strings.CleanLabel(f ? "common.in_list" : "common.add_list"),
                14, 13.5,
                f ? Theme.Coral : Brushes.White,
                f ? Theme.Coral : Brushes.White,
                bold: true, gap: 7);
        }
        RefreshFav(saved);
        favBtn.Click += (_, _) => onToggleFav(m, RefreshFav);
        actions.Children.Add(favBtn);

        var detailsBtn = new Button
        {
            Style = outlineStyle,
            Padding = new Thickness(14, 10, 16, 10),
            Margin = new Thickness(10, 0, 0, 0),
            Content = Icons.Label(IconKind.Info, Strings.CleanLabel("common.details"), 14, 13.5, Brushes.White, Brushes.White, bold: true, gap: 7)
        };
        detailsBtn.Click += (_, _) => onDetails(m);
        actions.Children.Add(detailsBtn);

        infoHost.Children.Add(actions);

        // 5. Slide indicators & chevrons
        controlsHost.Children.Clear();
        if (slides.Count > 1)
        {
            var dotStyle = CreateDotButtonStyle(accent);
            for (int i = 0; i < slides.Count; i++)
            {
                int target = i;
                bool active = i == CurrentIndex;
                var pill = new Border
                {
                    Width = active ? 24 : 7,
                    Height = 6.5,
                    CornerRadius = new CornerRadius(3.5),
                    Background = active ? accent : Theme.Paint("#70FFFFFF")
                };
                var dotBtn = new Button
                {
                    Content = pill,
                    Style = dotStyle,
                    ToolTip = slides[i].Title
                };
                AutomationProperties.SetName(dotBtn, slides[i].Title);
                dotBtn.Click += (_, _) => SetSlide(target, animate: true);
                controlsHost.Children.Add(dotBtn);
            }

            var prevLabel = Strings.CleanLabel("common.prev");
            var prevBtn = new Button
            {
                Width = 28,
                Height = 28,
                Padding = new Thickness(0),
                Margin = new Thickness(10, 0, 0, 0),
                Style = outlineStyle,
                ToolTip = prevLabel,
                Content = Icons.Create(IconKind.ChevronLeft, 13, accent)
            };
            AutomationProperties.SetName(prevBtn, prevLabel);
            prevBtn.Click += (_, _) => StepSlide(-1);
            controlsHost.Children.Add(prevBtn);

            var nextLabel = Strings.CleanLabel("common.next");
            var nextBtn = new Button
            {
                Width = 28,
                Height = 28,
                Padding = new Thickness(0),
                Margin = new Thickness(5, 0, 0, 0),
                Style = outlineStyle,
                ToolTip = nextLabel,
                Content = Icons.Create(IconKind.ChevronRight, 13, accent)
            };
            AutomationProperties.SetName(nextBtn, nextLabel);
            nextBtn.Click += (_, _) => StepSlide(1);
            controlsHost.Children.Add(nextBtn);
        }

        if (animate)
        {
            Motion.AnimateHeroSwap(infoHost);
            Motion.FadeIn(backdropHost, 280);
            Motion.FadeIn(stage3D, 260);
        }
    }

    static Style CreateDotButtonStyle(Brush accent)
    {
        var box = new FrameworkElementFactory(typeof(Border), "DotBox");
        box.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        box.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        box.SetValue(Border.BorderThicknessProperty, new Thickness(1.5));
        box.SetValue(Border.BorderBrushProperty, Brushes.Transparent);
        box.SetValue(Border.PaddingProperty, new Thickness(4, 7, 4, 7));

        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenter.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        box.AppendChild(presenter);

        var template = new ControlTemplate(typeof(Button)) { VisualTree = box };
        var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, Theme.Paint("#1FFFFFFF"), "DotBox"));
        template.Triggers.Add(hoverTrigger);

        var focusTrigger = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
        focusTrigger.Setters.Add(new Setter(Border.BorderBrushProperty, accent, "DotBox"));
        template.Triggers.Add(focusTrigger);

        var style = new Style(typeof(Button));
        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        style.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand));
        style.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, null));
        return style;
    }

    static Border MakeMetaChip(string text, Brush fg) => new()
    {
        Background = Theme.Paint("#38000000"),
        BorderBrush = Theme.Paint("#1EFFFFFF"),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(99),
        Padding = new Thickness(9, 2.5, 9, 2.5),
        Margin = new Thickness(0, 0, 7, 4),
        Child = new TextBlock { Text = text, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = fg }
    };

    static void ApplyRoundedClip(FrameworkElement target, double radius)
    {
        void Update()
        {
            if (target.ActualWidth > 0 && target.ActualHeight > 0)
            {
                var g = new RectangleGeometry(new Rect(0, 0, target.ActualWidth, target.ActualHeight), radius, radius);
                g.Freeze();
                target.Clip = g;
            }
        }
        target.SizeChanged += (_, _) => Update();
        target.Loaded += (_, _) => Update();
    }
}
