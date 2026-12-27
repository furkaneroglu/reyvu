using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Reyvu.UI;

/// <summary>
/// 60 FPS GPU-accelerated Material Design 3 + Liquid Glass motion helpers.
/// Respects ReducedMotion (and test environments) for deterministic zero-jitter transitions.
/// </summary>
public static class Motion
{
    public static bool ReducedMotion { get; set; }

    static IEasingFunction Emphasized() => new CubicEase { EasingMode = EasingMode.EaseOut };
    static IEasingFunction Spring() => new BackEase { Amplitude = 0.24, EasingMode = EasingMode.EaseOut };

    public static void AnimatePageEnter(FrameworkElement target)
    {
        if (ReducedMotion)
        {
            target.Opacity = 1;
            target.RenderTransform = Transform.Identity;
            return;
        }

        var tt = new TranslateTransform(0, 14);
        target.RenderTransform = tt;
        target.Opacity = 0;

        var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = Emphasized() };
        var slide = new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(250)) { EasingFunction = Emphasized() };
        target.BeginAnimation(UIElement.OpacityProperty, fade);
        tt.BeginAnimation(TranslateTransform.YProperty, slide);
    }

    public static void AnimateHeroSwap(FrameworkElement hero)
    {
        if (ReducedMotion)
        {
            hero.Opacity = 1;
            return;
        }
        var tt = new TranslateTransform(16, 0);
        hero.RenderTransform = tt;
        hero.Opacity = 0.22;

        hero.BeginAnimation(UIElement.OpacityProperty,
            new DoubleAnimation(0.22, 1, TimeSpan.FromMilliseconds(270)) { EasingFunction = Emphasized() });
        tt.BeginAnimation(TranslateTransform.XProperty,
            new DoubleAnimation(16, 0, TimeSpan.FromMilliseconds(290)) { EasingFunction = Emphasized() });
    }

    public static void AnimateStaggerCards(IReadOnlyList<FrameworkElement> cards, int maxAnimated = 12)
    {
        if (ReducedMotion || cards.Count == 0) return;

        int limit = Math.Min(cards.Count, maxAnimated);
        for (int i = 0; i < limit; i++)
        {
            var el = cards[i];
            var delay = TimeSpan.FromMilliseconds(i * 22);
            var tt = EnsureStaggerTranslate(el);
            tt.Y = 14;
            el.Opacity = 0;

            var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(230))
            {
                BeginTime = delay,
                EasingFunction = Emphasized()
            };
            var slide = new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(250))
            {
                BeginTime = delay,
                EasingFunction = Emphasized()
            };
            el.BeginAnimation(UIElement.OpacityProperty, fade);
            tt.BeginAnimation(TranslateTransform.YProperty, slide);
        }
    }

    static TranslateTransform EnsureStaggerTranslate(FrameworkElement el)
    {
        if (el.RenderTransform is TransformGroup tg)
        {
            foreach (var c in tg.Children)
                if (c is TranslateTransform existing) return existing;
            var added = new TranslateTransform();
            tg.Children.Add(added);
            return added;
        }
        var fresh = new TranslateTransform();
        el.RenderTransform = fresh;
        return fresh;
    }

    public static void AttachCardHover(FrameworkElement card, FrameworkElement? playBadge = null)
    {
        card.RenderTransformOrigin = new Point(0.5, 0.5);
        var scale = new ScaleTransform(1, 1);
        var lift = new TranslateTransform(0, 0);
        var group = new TransformGroup();
        group.Children.Add(scale);
        group.Children.Add(lift);
        card.RenderTransform = group;

        ScaleTransform? badgeScale = null;
        if (playBadge != null)
        {
            playBadge.RenderTransformOrigin = new Point(0.5, 0.5);
            badgeScale = new ScaleTransform(0.7, 0.7);
            playBadge.RenderTransform = badgeScale;
            playBadge.Opacity = 0;
        }

        card.MouseEnter += (_, _) =>
        {
            if (ReducedMotion)
            {
                if (playBadge != null) { playBadge.Opacity = 1; badgeScale!.ScaleX = badgeScale.ScaleY = 1; }
                return;
            }
            var ease = Emphasized();
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.032, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.032, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
            lift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-4, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
            if (playBadge != null && badgeScale != null)
            {
                var sp = Spring();
                playBadge.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease });
                badgeScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(210)) { EasingFunction = sp });
                badgeScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(210)) { EasingFunction = sp });
            }
        };

        card.MouseLeave += (_, _) =>
        {
            if (ReducedMotion)
            {
                if (playBadge != null) { playBadge.Opacity = 0; badgeScale!.ScaleX = badgeScale.ScaleY = 0.7; }
                return;
            }
            var ease = Emphasized();
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(170)) { EasingFunction = ease });
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(170)) { EasingFunction = ease });
            lift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(170)) { EasingFunction = ease });
            if (playBadge != null && badgeScale != null)
            {
                playBadge.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(140)) { EasingFunction = ease });
                badgeScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.72, TimeSpan.FromMilliseconds(140)) { EasingFunction = ease });
                badgeScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.72, TimeSpan.FromMilliseconds(140)) { EasingFunction = ease });
            }
        };

        card.PreviewMouseLeftButtonDown += (_, _) =>
        {
            if (ReducedMotion) return;
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.975, TimeSpan.FromMilliseconds(80)));
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.975, TimeSpan.FromMilliseconds(80)));
        };

        card.PreviewMouseLeftButtonUp += (_, _) =>
        {
            if (ReducedMotion) return;
            double target = card.IsMouseOver ? 1.032 : 1.0;
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(target, TimeSpan.FromMilliseconds(130)) { EasingFunction = Emphasized() });
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(target, TimeSpan.FromMilliseconds(130)) { EasingFunction = Emphasized() });
        };
    }

    public static void AnimateDialogOpen(FrameworkElement root)
    {
        if (ReducedMotion)
        {
            root.Opacity = 1;
            return;
        }
        root.RenderTransformOrigin = new Point(0.5, 0.5);
        var scale = new ScaleTransform(0.94, 0.94);
        root.RenderTransform = scale;
        root.Opacity = 0;

        root.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = Emphasized() });
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.94, 1.0, TimeSpan.FromMilliseconds(220)) { EasingFunction = Spring() });
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.94, 1.0, TimeSpan.FromMilliseconds(220)) { EasingFunction = Spring() });
    }

    public static void AnimateNavPill(Border pill, TranslateTransform transform, double targetY, Color bgColor, Color borderColor, bool immediate = false)
    {
        if (pill.Background is not SolidColorBrush bgBrush || bgBrush.IsFrozen)
        {
            bgBrush = new SolidColorBrush(bgColor);
            pill.Background = bgBrush;
        }
        if (pill.BorderBrush is not SolidColorBrush bdBrush || bdBrush.IsFrozen)
        {
            bdBrush = new SolidColorBrush(borderColor);
            pill.BorderBrush = bdBrush;
        }

        if (ReducedMotion || immediate)
        {
            transform.BeginAnimation(TranslateTransform.YProperty, null);
            transform.Y = targetY;
            bgBrush.BeginAnimation(SolidColorBrush.ColorProperty, null);
            bgBrush.Color = bgColor;
            bdBrush.BeginAnimation(SolidColorBrush.ColorProperty, null);
            bdBrush.Color = borderColor;
            return;
        }

        var ease = Emphasized();
        transform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(targetY, TimeSpan.FromMilliseconds(230)) { EasingFunction = ease });
        bgBrush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(bgColor, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
        bdBrush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(borderColor, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
    }

    public static void AnimateGradientStop(GradientStop stop, Color target, int ms = 420)
    {
        if (ReducedMotion)
        {
            stop.BeginAnimation(GradientStop.ColorProperty, null);
            stop.Color = target;
            return;
        }
        stop.BeginAnimation(GradientStop.ColorProperty, new ColorAnimation(target, TimeSpan.FromMilliseconds(ms)) { EasingFunction = Emphasized() });
    }

    public static void AnimateWidth(FrameworkElement target, double toWidth, int ms = 220)
    {
        if (ReducedMotion)
        {
            target.BeginAnimation(FrameworkElement.WidthProperty, null);
            target.Width = toWidth;
            return;
        }
        target.BeginAnimation(FrameworkElement.WidthProperty, new DoubleAnimation(toWidth, TimeSpan.FromMilliseconds(ms)) { EasingFunction = Emphasized() });
    }

    public static void FadeIn(UIElement target, int ms = 160)
    {
        if (ReducedMotion)
        {
            target.BeginAnimation(UIElement.OpacityProperty, null);
            target.Opacity = 1;
            return;
        }
        target.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(ms)) { EasingFunction = Emphasized() });
    }

    public static void StartPulse(UIElement dot)
    {
        if (ReducedMotion)
        {
            dot.BeginAnimation(UIElement.OpacityProperty, null);
            dot.Opacity = 1;
            return;
        }
        dot.RenderTransformOrigin = new Point(0.5, 0.5);
        var scale = new ScaleTransform(1, 1);
        dot.RenderTransform = scale;

        var op = new DoubleAnimation(1.0, 0.35, TimeSpan.FromMilliseconds(900))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        var sc = new DoubleAnimation(1.0, 1.32, TimeSpan.FromMilliseconds(900))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        dot.BeginAnimation(UIElement.OpacityProperty, op);
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, sc);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, sc);
    }

    public static void StartShimmer(TranslateTransform transform, double travelWidth = 1100)
    {
        if (ReducedMotion) return;
        var anim = new DoubleAnimation(-260, travelWidth, TimeSpan.FromMilliseconds(1350))
        {
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        transform.BeginAnimation(TranslateTransform.XProperty, anim);
    }

    public static void StopShimmer(TranslateTransform transform)
    {
        transform.BeginAnimation(TranslateTransform.XProperty, null);
        transform.X = -260;
    }

    public static void ShowToastAnimation(FrameworkElement toast)
    {
        toast.Visibility = Visibility.Visible;
        if (ReducedMotion)
        {
            toast.Opacity = 1;
            toast.RenderTransform = Transform.Identity;
            return;
        }
        var tt = new TranslateTransform(0, 22);
        toast.RenderTransform = tt;
        toast.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(190)) { EasingFunction = Emphasized() });
        tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(22, 0, TimeSpan.FromMilliseconds(220)) { EasingFunction = Spring() });
    }

    public static void HideToastAnimation(FrameworkElement toast, Action onHidden)
    {
        if (ReducedMotion)
        {
            toast.Visibility = Visibility.Collapsed;
            onHidden();
            return;
        }
        var tt = toast.RenderTransform as TranslateTransform ?? new TranslateTransform();
        toast.RenderTransform = tt;
        var fade = new DoubleAnimation(toast.Opacity, 0, TimeSpan.FromMilliseconds(180)) { EasingFunction = Emphasized() };
        fade.Completed += (_, _) =>
        {
            toast.Visibility = Visibility.Collapsed;
            onHidden();
        };
        toast.BeginAnimation(UIElement.OpacityProperty, fade);
        tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, 14, TimeSpan.FromMilliseconds(180)) { EasingFunction = Emphasized() });
    }
}
