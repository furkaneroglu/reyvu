using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Reyvu.UI;

/// <summary>
/// Lightweight restrained hover/focus elevation + zero-allocation pointer-tracked specular sheen
/// for poster grid cards. Reveals action controls on both mouse hover and keyboard focus.
/// Avoids per-card Viewport3D overhead so 50,000+ catalogs stay snappy.
/// </summary>
public static class PosterTiltEffect
{
    const double HoverScale = 1.022;
    const double PressScale = 0.985;
    const double HoverLiftY = -2.5;
    const double MaxTiltDeg = 0.65;
    const double BadgeRestScale = 0.88;
    const double HoverGlareOpacity = 0.72;

    public static void Attach(
        FrameworkElement card,
        Border artBorder,
        Border glareOverlay,
        Brush accentRim,
        FrameworkElement[] hoverRevealElements,
        FrameworkElement? playBadge = null)
    {
        var glareBrush = new RadialGradientBrush(
            new GradientStopCollection
            {
                new(Color.FromArgb(28, 255, 255, 255), 0.0),
                new(Color.FromArgb(8, 255, 255, 255), 0.42),
                new(Color.FromArgb(0, 255, 255, 255), 1.0)
            })
        {
            Center = new Point(0.5, 0.3),
            GradientOrigin = new Point(0.5, 0.3),
            RadiusX = 0.60,
            RadiusY = 0.60
        };
        glareOverlay.Background = glareBrush;
        glareOverlay.Opacity = 0;

        card.RenderTransformOrigin = new Point(0.5, 0.5);
        var scale = new ScaleTransform(1, 1);
        var skew = new SkewTransform(0, 0);
        var lift = new TranslateTransform(0, 0);
        var group = new TransformGroup();
        group.Children.Add(scale);
        group.Children.Add(skew);
        group.Children.Add(lift);
        card.RenderTransform = group;

        var defaultBorder = artBorder.BorderBrush;

        ScaleTransform? badgeScale = null;
        if (playBadge != null)
        {
            playBadge.RenderTransformOrigin = new Point(0.5, 0.5);
            badgeScale = new ScaleTransform(BadgeRestScale, BadgeRestScale);
            playBadge.RenderTransform = badgeScale;
            playBadge.Opacity = 0;
        }

        void ApplyState(bool hovered, bool focused)
        {
            bool active = hovered || focused;
            Panel.SetZIndex(card, active ? 12 : 0);
            artBorder.BorderBrush = active ? accentRim : defaultBorder;

            double targetActionOpacity = active ? 1.0 : 0.0;
            double targetGlareOpacity = (hovered && !Motion.ReducedMotion) ? HoverGlareOpacity : 0.0;
            double targetScale = active ? HoverScale : 1.0;
            double targetLift = active ? HoverLiftY : 0.0;
            double targetBadgeScale = active ? 1.0 : BadgeRestScale;

            if (Motion.ReducedMotion)
            {
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                lift.BeginAnimation(TranslateTransform.YProperty, null);
                skew.BeginAnimation(SkewTransform.AngleXProperty, null);
                skew.BeginAnimation(SkewTransform.AngleYProperty, null);
                glareOverlay.BeginAnimation(UIElement.OpacityProperty, null);

                scale.ScaleX = scale.ScaleY = 1.0;
                lift.Y = 0;
                skew.AngleX = skew.AngleY = 0;
                glareOverlay.Opacity = 0;

                foreach (var el in hoverRevealElements)
                {
                    el.BeginAnimation(UIElement.OpacityProperty, null);
                    el.Opacity = targetActionOpacity;
                }

                if (playBadge != null && badgeScale != null)
                {
                    playBadge.BeginAnimation(UIElement.OpacityProperty, null);
                    badgeScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                    badgeScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                    playBadge.Opacity = targetActionOpacity;
                    badgeScale.ScaleX = badgeScale.ScaleY = 1.0;
                }
                return;
            }

            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var dur = TimeSpan.FromMilliseconds(active ? 155 : 165);

            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(targetScale, dur) { EasingFunction = ease });
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(targetScale, dur) { EasingFunction = ease });
            lift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(targetLift, dur) { EasingFunction = ease });
            glareOverlay.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(targetGlareOpacity, TimeSpan.FromMilliseconds(140)) { EasingFunction = ease });

            if (!hovered || !HeroStage3D.Effects3DEnabled)
            {
                skew.BeginAnimation(SkewTransform.AngleXProperty, new DoubleAnimation(0, dur) { EasingFunction = ease });
                skew.BeginAnimation(SkewTransform.AngleYProperty, new DoubleAnimation(0, dur) { EasingFunction = ease });
            }

            foreach (var el in hoverRevealElements)
                el.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(targetActionOpacity, TimeSpan.FromMilliseconds(130)) { EasingFunction = ease });

            if (playBadge != null && badgeScale != null)
            {
                playBadge.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(targetActionOpacity, TimeSpan.FromMilliseconds(135)) { EasingFunction = ease });
                badgeScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(targetBadgeScale, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease });
                badgeScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(targetBadgeScale, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease });
            }
        }

        card.MouseEnter += (_, _) => ApplyState(true, card.IsKeyboardFocusWithin);

        card.MouseMove += (_, e) =>
        {
            if (Motion.ReducedMotion || card.ActualWidth <= 0 || card.ActualHeight <= 0) return;
            var pt = e.GetPosition(card);
            double u = Math.Clamp(pt.X / card.ActualWidth, 0, 1);
            double v = Math.Clamp(pt.Y / card.ActualHeight, 0, 1);

            // Direct property updates — zero allocations per mouse move
            glareBrush.Center = new Point(u, v);
            glareBrush.GradientOrigin = new Point(u, v);

            if (skew.HasAnimatedProperties)
            {
                skew.BeginAnimation(SkewTransform.AngleXProperty, null);
                skew.BeginAnimation(SkewTransform.AngleYProperty, null);
            }

            if (HeroStage3D.Effects3DEnabled)
            {
                skew.AngleX = (0.5 - v) * MaxTiltDeg;
                skew.AngleY = (u - 0.5) * MaxTiltDeg;
            }
            else
            {
                skew.AngleX = 0;
                skew.AngleY = 0;
            }
        };

        card.MouseLeave += (_, _) => ApplyState(false, card.IsKeyboardFocusWithin);

        card.IsKeyboardFocusWithinChanged += (_, _) => ApplyState(card.IsMouseOver, card.IsKeyboardFocusWithin);

        card.PreviewMouseLeftButtonDown += (_, _) =>
        {
            if (Motion.ReducedMotion) return;
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(PressScale, TimeSpan.FromMilliseconds(75)));
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(PressScale, TimeSpan.FromMilliseconds(75)));
        };

        card.PreviewMouseLeftButtonUp += (_, _) =>
        {
            if (Motion.ReducedMotion) return;
            double target = (card.IsMouseOver || card.IsKeyboardFocusWithin) ? HoverScale : 1.0;
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(target, TimeSpan.FromMilliseconds(125)));
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(target, TimeSpan.FromMilliseconds(125)));
        };
    }
}
