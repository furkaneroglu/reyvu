using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Reyvu.Core;
using Media = Reyvu.Core.Media;

namespace Reyvu.UI;

/// <summary>
/// Interactive Liquid Glass PosterCard with independent sibling controls (no nested Buttons):
/// - Card body click: Details (or Play for resume / Live)
/// - Center Play button (hover / keyboard focus): Direct play / resume
/// - Top-right Heart button (hover / keyboard focus / saved): Instant favorite toggle
/// - Bottom-right Info button (hover / keyboard focus): Details
/// - Right-click ContextMenu: Play, Details, Favorite, optional Remove from history
/// </summary>
public static class PosterCard
{
    public sealed record Options(
        Media Media,
        bool Wide,
        bool GoldAccent,
        bool ResumeCard,
        bool IsFavorite,
        bool IsCompleted,
        double ProgressRatio,
        string Subtitle,
        bool AllowRemoveHistory,
        Func<Media, double, int, bool, bool, double, bool, Grid> CreateArtHost,
        Style CardButtonStyle,
        Style IconButtonStyle,
        Action<Media> OnPrimary,
        Action<Media> OnPlay,
        Action<Media> OnDetails,
        Action<Media, Action<bool>> OnToggleFavorite,
        Action<Media>? OnRemoveHistory = null);

    public static Grid Build(Options opt)
    {
        var m = opt.Media;
        double initialArtHeight = opt.Wide ? 130 : 240;
        int decodeW = opt.Wide ? 720 : 540;
        var accent = opt.GoldAccent ? Theme.Gold : Theme.Lime;
        var accentInk = opt.GoldAccent ? Theme.GoldInk : Theme.LimeInk;

        var artHost = opt.CreateArtHost(m, 0, decodeW, opt.Wide, opt.GoldAccent, 12, true);
        var artRatio = new AspectRatioDecorator
        {
            AspectRatio = opt.Wide ? 16.0 / 9.0 : 2.0 / 3.0,
            Child = artHost
        };
        var artBorder = new Border
        {
            CornerRadius = new CornerRadius(12),
            BorderBrush = Theme.Paint("#1EFFFFFF"),
            BorderThickness = new Thickness(1),
            ClipToBounds = true,
            Background = Theme.Paint("#121620"),
            Child = artRatio
        };

        // Specular glare overlay driven directly by PosterTiltEffect
        var glareOverlay = new Border
        {
            CornerRadius = new CornerRadius(12),
            IsHitTestVisible = false,
            Opacity = 0
        };
        artHost.Children.Add(glareOverlay);

        // Watch progress bar
        if (opt.ProgressRatio > 0)
        {
            var barBg = new Border
            {
                Height = 3.5,
                Background = Theme.Paint("#4DFFFFFF"),
                CornerRadius = new CornerRadius(2),
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(10, 0, 10, 9),
                IsHitTestVisible = false
            };
            var barTrack = new Grid();
            barTrack.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(opt.ProgressRatio, GridUnitType.Star) });
            barTrack.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0, 1 - opt.ProgressRatio), GridUnitType.Star) });
            var fill = new Border
            {
                Background = opt.IsCompleted ? Theme.Emerald : (opt.GoldAccent ? Theme.Gold : Theme.Cyan),
                CornerRadius = new CornerRadius(2)
            };
            Grid.SetColumn(fill, 0);
            barTrack.Children.Add(fill);
            barBg.Child = barTrack;
            artHost.Children.Add(barBg);
        }

        // Top-left non-overlapping badge strip (IMDb rating + Completed / Season count)
        var topLeftBadges = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(8),
            IsHitTestVisible = false
        };
        if (m.HasRating)
        {
            var imdbContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var star = Icons.Create(IconKind.StarFilled, 10, Theme.Paint("#F5C518"), filled: true);
            star.Margin = new Thickness(0, 0, 3.5, 0);
            imdbContent.Children.Add(star);
            imdbContent.Children.Add(new TextBlock
            {
                Text = m.RatingText,
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = Theme.Paint("#FFF4CC")
            });
            var imdbBadge = new Border
            {
                Background = Theme.Paint("#D910141E"),
                BorderBrush = Theme.Paint("#66F5C518"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(5.5, 2, 6, 2),
                Child = imdbContent
            };
            topLeftBadges.Children.Add(imdbBadge);
        }
        if (opt.IsCompleted)
        {
            var badge = GlassBadge.Create(Strings.Get("common.watched_badge"), Theme.Emerald, IconKind.Check, 9.5);
            if (topLeftBadges.Children.Count > 0) badge.Margin = new Thickness(5, 0, 0, 0);
            topLeftBadges.Children.Add(badge);
        }
        else if (m.Kind == Kind.Series && m.Season > 0 && !opt.ResumeCard)
        {
            var badge = new Border
            {
                Background = Theme.Paint("#CC111520"),
                BorderBrush = Theme.Paint("#38EDC58E"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(6.5, 2, 6.5, 2),
                Margin = topLeftBadges.Children.Count > 0 ? new Thickness(5, 0, 0, 0) : new Thickness(0),
                Child = new TextBlock
                {
                    Text = m.LocalizedDurationText,
                    FontSize = 9.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = Theme.Gold
                }
            };
            topLeftBadges.Children.Add(badge);
        }
        if (topLeftBadges.Children.Count > 0)
            artHost.Children.Add(topLeftBadges);

        // Text stack below poster
        var stack = new StackPanel { Margin = new Thickness(4, 4, 4, 6) };
        stack.Children.Add(artBorder);

        var titleText = new TextBlock
        {
            Text = m.Title,
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.White,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(2, 9, 2, 0)
        };
        stack.Children.Add(titleText);

        var subRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 3, 2, 0) };
        if (!opt.ResumeCard && !string.IsNullOrWhiteSpace(m.Group))
        {
            subRow.Children.Add(new Ellipse
            {
                Width = 6,
                Height = 6,
                Fill = Theme.CategoryBrush(m.Group, m.Kind),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 1, 6, 0)
            });
        }
        subRow.Children.Add(new TextBlock
        {
            Text = opt.Subtitle,
            FontSize = 11.5,
            Foreground = Theme.Dim,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        stack.Children.Add(subRow);

        // Root card container holds independent sibling buttons (no nested Button controls!)
        var cardContainer = new Grid();

        var bodyBtn = new Button
        {
            Content = stack,
            Style = opt.CardButtonStyle,
            ToolTip = m.Title
        };
        AutomationProperties.SetName(bodyBtn, m.Title);
        bodyBtn.Click += (_, _) => opt.OnPrimary(m);
        cardContainer.Children.Add(bodyBtn);

        var playFocusStyle = CreateFocusVisual(10, Brushes.White, thickness: 2.0);
        var actionFocusStyle = CreateFocusVisual(10, accent, thickness: 1.8);

        // Real center Play button aligned over poster center
        var playBtn = new Button
        {
            Width = 44,
            Height = 44,
            Style = opt.IconButtonStyle,
            FocusVisualStyle = playFocusStyle,
            Background = new SolidColorBrush(Color.FromArgb(224,
                ((SolidColorBrush)accent).Color.R,
                ((SolidColorBrush)accent).Color.G,
                ((SolidColorBrush)accent).Color.B)),
            BorderBrush = Theme.Paint("#44FFFFFF"),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, initialArtHeight / 2 - 18, 0, 0),
            Opacity = 0,
            ToolTip = Strings.Get("card.quick_play"),
            Content = Icons.Create(IconKind.PlayFilled, 17, accentInk, filled: true)
        };
        AutomationProperties.SetName(playBtn, $"{m.Title} - {Strings.Get("card.quick_play")}");
        playBtn.Click += (_, e) => { e.Handled = true; opt.OnPlay(m); };
        cardContainer.Children.Add(playBtn);

        // Quick favorite button (top-right)
        bool isFav = opt.IsFavorite;
        var favBtn = new Button
        {
            Width = 30,
            Height = 30,
            Style = opt.IconButtonStyle,
            FocusVisualStyle = actionFocusStyle,
            Background = Theme.Paint("#C410141F"),
            BorderBrush = Theme.Paint("#28FFFFFF"),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 12, opt.AllowRemoveHistory ? 44 : 12, 0),
            Opacity = isFav ? 1 : 0
        };
        void SyncFavOpacity()
        {
            favBtn.Opacity = (isFav || cardContainer.IsMouseOver || cardContainer.IsKeyboardFocusWithin) ? 1 : 0;
        }
        void RefreshFavVisual(bool saved)
        {
            isFav = saved;
            var favLabel = Strings.Get(saved ? "card.quick_fav_remove" : "card.quick_fav_add");
            favBtn.Content = Icons.Create(
                saved ? IconKind.HeartFilled : IconKind.Heart,
                14,
                saved ? Theme.Coral : Brushes.White,
                filled: saved);
            favBtn.ToolTip = favLabel;
            AutomationProperties.SetName(favBtn, $"{m.Title} - {favLabel}");
            SyncFavOpacity();
        }
        RefreshFavVisual(isFav);
        cardContainer.MouseEnter += (_, _) => SyncFavOpacity();
        cardContainer.MouseLeave += (_, _) => SyncFavOpacity();
        cardContainer.IsKeyboardFocusWithinChanged += (_, _) => SyncFavOpacity();
        favBtn.Click += (_, e) =>
        {
            e.Handled = true;
            opt.OnToggleFavorite(m, RefreshFavVisual);
        };
        cardContainer.Children.Add(favBtn);

        // Quick info button (bottom-right of artwork)
        var infoBtn = new Button
        {
            Width = 28,
            Height = 28,
            Style = opt.IconButtonStyle,
            FocusVisualStyle = actionFocusStyle,
            Background = Theme.Paint("#C410141F"),
            BorderBrush = Theme.Paint("#28FFFFFF"),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, initialArtHeight - 32, 12, 0),
            Opacity = 0,
            ToolTip = Strings.Get("card.details"),
            Content = Icons.Create(IconKind.Info, 13.5, Brushes.White)
        };
        artBorder.SizeChanged += (_, e) =>
        {
            double h = e.NewSize.Height;
            if (h <= 0) return;
            playBtn.Margin = new Thickness(0, Math.Max(8, h / 2 - 18), 0, 0);
            infoBtn.Margin = new Thickness(0, Math.Max(8, h - 32), 12, 0);
        };
        AutomationProperties.SetName(infoBtn, $"{m.Title} - {Strings.Get("card.details")}");
        infoBtn.Click += (_, e) => { e.Handled = true; opt.OnDetails(m); };
        cardContainer.Children.Add(infoBtn);

        FrameworkElement[] hoverReveal = [infoBtn];

        // Optional History remove button
        if (opt.AllowRemoveHistory && opt.OnRemoveHistory != null)
        {
            var rmBtn = new Button
            {
                Width = 28,
                Height = 28,
                Style = opt.IconButtonStyle,
                FocusVisualStyle = actionFocusStyle,
                Background = Theme.Paint("#CC14171E"),
                BorderBrush = Theme.Paint("#28FFFFFF"),
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 12, 12, 0),
                ToolTip = Strings.Get("card.remove_history"),
                Content = Icons.Create(IconKind.Close, 11.5, Brushes.White)
            };
            AutomationProperties.SetName(rmBtn, $"{m.Title} - {Strings.Get("card.remove_history")}");
            rmBtn.Click += (_, e) => { e.Handled = true; opt.OnRemoveHistory(m); };
            cardContainer.Children.Add(rmBtn);
        }

        // Right-click ContextMenu
        var ctx = new ContextMenu
        {
            Background = Theme.Paint("#F0141824"),
            BorderBrush = Theme.LineStrong,
            BorderThickness = new Thickness(1),
            Foreground = Brushes.White
        };
        MenuItem MakeItem(string text, IconKind icon, Brush iconBrush, Action act)
        {
            var mi = new MenuItem
            {
                Header = text,
                Foreground = Brushes.White,
                Icon = Icons.Create(icon, 14, iconBrush),
                Padding = new Thickness(6, 5, 10, 5)
            };
            mi.Click += (_, _) => act();
            return mi;
        }
        ctx.Items.Add(MakeItem(Strings.Get("card.quick_play"), IconKind.PlayFilled, accent, () => opt.OnPlay(m)));
        ctx.Items.Add(MakeItem(Strings.Get("card.details"), IconKind.Info, Theme.Cyan, () => opt.OnDetails(m)));
        var favMenu = MakeItem(Strings.Get(isFav ? "card.quick_fav_remove" : "card.quick_fav_add"),
            isFav ? IconKind.HeartFilled : IconKind.Heart, Theme.Coral,
            () => opt.OnToggleFavorite(m, RefreshFavVisual));
        ctx.Items.Add(favMenu);
        ctx.Opened += (_, _) =>
        {
            favMenu.Header = Strings.Get(isFav ? "card.quick_fav_remove" : "card.quick_fav_add");
            favMenu.Icon = Icons.Create(isFav ? IconKind.HeartFilled : IconKind.Heart, 14, Theme.Coral, filled: isFav);
        };
        if (opt.AllowRemoveHistory && opt.OnRemoveHistory != null)
        {
            ctx.Items.Add(new Separator());
            ctx.Items.Add(MakeItem(Strings.Get("card.remove_history"), IconKind.Trash, Theme.Coral, () => opt.OnRemoveHistory(m)));
        }
        cardContainer.ContextMenu = ctx;

        // Wire restrained hover/focus elevation + subtle specular sheen + action reveal
        var accentRimColor = accent is SolidColorBrush scb ? scb.Color : Colors.White;
        var accentRim = new SolidColorBrush(Color.FromArgb(118, accentRimColor.R, accentRimColor.G, accentRimColor.B));
        accentRim.Freeze();

        PosterTiltEffect.Attach(cardContainer, artBorder, glareOverlay, accentRim, hoverReveal, playBtn);

        return cardContainer;
    }

    static Style CreateFocusVisual(double cornerRadius, Brush stroke, double thickness = 2.0)
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(cornerRadius));
        border.SetValue(Border.BorderBrushProperty, stroke);
        border.SetValue(Border.BorderThicknessProperty, new Thickness(thickness));
        border.SetValue(FrameworkElement.MarginProperty, new Thickness(-2.5));
        border.SetValue(UIElement.IsHitTestVisibleProperty, false);

        var template = new ControlTemplate(typeof(Control)) { VisualTree = border };
        var style = new Style();
        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        return style;
    }
}
