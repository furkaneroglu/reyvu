using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Reyvu.Core;

namespace Reyvu.UI;

/// <summary>
/// Genre-tailored layered procedural vector covers so posterless and sample items
/// look like crafted streaming artwork rather than monochrome folder monograms.
/// </summary>
public static class FallbackArtwork
{
    readonly record struct CoverPalette(string C1, string C2, string C3, string Glow, string Accent);

    static readonly CoverPalette[] Palettes =
    [
        new("#0B1F2E", "#12384F", "#09111B", "#38BDF8", "#67E8F9"), // Sci-Fi / Ocean
        new("#23112E", "#4A1E47", "#110918", "#C084FC", "#F472B6"), // Mystery / Cosmic
        new("#2B1910", "#593019", "#130D09", "#F59E0B", "#EDC58E"), // Dune / Epic Warm
        new("#0F241A", "#1C4D35", "#09130F", "#34D399", "#BDF574"), // Documentary / Nature
        new("#2B1118", "#5E1D2F", "#12090D", "#FF5A67", "#FB7185"), // Thriller / Action
        new("#141E36", "#253B6E", "#0C111E", "#60A5FA", "#A78BFA"), // Drama / Studio
        new("#1E2412", "#3A491B", "#0D1109", "#BDF574", "#E2F8A3"), // Sports / Energy
        new("#28192A", "#4F2B3F", "#130D14", "#FB923C", "#FCD34D")  // Fantasy / Animation
    ];

    static int StableHash(string text)
    {
        unchecked
        {
            int h = 17;
            for (int i = 0; i < text.Length; i++)
                h = h * 31 + text[i];
            return h;
        }
    }

    static CoverPalette PickPalette(Media m, bool cinemaAccent)
    {
        var g = Library.Normalize(m.Group);
        if (g.Contains("bilim") || g.Contains("sci")) return Palettes[0];
        if (g.Contains("gizem") || g.Contains("korku") || g.Contains("mystery")) return Palettes[1];
        if (g.Contains("macera") || g.Contains("biyografi") || g.Contains("tarih")) return Palettes[2];
        if (g.Contains("belgesel") || g.Contains("doga")) return Palettes[3];
        if (g.Contains("gerilim") || g.Contains("aksiyon") || g.Contains("haber")) return Palettes[4];
        if (g.Contains("spor")) return Palettes[6];
        if (g.Contains("animasyon") || g.Contains("fantastik")) return Palettes[7];

        int idx = Math.Abs(StableHash(m.Title + "|" + m.Group)) % Palettes.Length;
        if (cinemaAccent && idx == 6) idx = 2;
        return Palettes[idx];
    }

    public static Color AmbientColor(Media m, bool cinemaAccent = false)
    {
        var p = PickPalette(m, cinemaAccent);
        var hex = m.Kind == Kind.Live && !string.IsNullOrWhiteSpace(m.BrandColor) ? m.BrandColor : p.Glow;
        return Theme.ParseColor(hex);
    }

    public static Grid Build(Media m, bool wide, bool cinemaAccent = false, bool showCenterMark = true)
    {
        var pal = PickPalette(m, cinemaAccent);
        var glowHex = m.Kind == Kind.Live && !string.IsNullOrWhiteSpace(m.BrandColor) ? m.BrandColor : pal.Glow;
        var accentHex = m.Kind == Kind.Live && !string.IsNullOrWhiteSpace(m.BrandColor) ? m.BrandColor : pal.Accent;

        var root = new Grid { ClipToBounds = true };
        var bg = new LinearGradientBrush(
            new GradientStopCollection
            {
                new(Theme.ParseColor(pal.C1), 0.0),
                new(Theme.ParseColor(pal.C2), 0.50),
                new(Theme.ParseColor(pal.C3), 1.0)
            },
            new Point(0, 0), new Point(1, 1));
        bg.Freeze();
        root.Background = bg;

        // Primary radial spotlight glow
        var glowColor = Theme.ParseColor(glowHex);
        var spot = new RadialGradientBrush(
            Color.FromArgb(115, glowColor.R, glowColor.G, glowColor.B),
            Color.FromArgb(0, glowColor.R, glowColor.G, glowColor.B))
        {
            Center = wide ? new Point(0.76, 0.28) : new Point(0.5, 0.26),
            GradientOrigin = wide ? new Point(0.76, 0.28) : new Point(0.5, 0.26),
            RadiusX = wide ? 0.62 : 0.85,
            RadiusY = wide ? 0.85 : 0.68
        };
        spot.Freeze();
        root.Children.Add(new Border { Background = spot, IsHitTestVisible = false });

        // Genre-specific geometric vector art layer
        var accentColor = Theme.ParseColor(accentHex);
        var strokeSoft = new SolidColorBrush(Color.FromArgb(52, accentColor.R, accentColor.G, accentColor.B));
        strokeSoft.Freeze();
        var strokeBright = new SolidColorBrush(Color.FromArgb(88, 255, 255, 255));
        strokeBright.Freeze();
        var fillSoft = new SolidColorBrush(Color.FromArgb(26, glowColor.R, glowColor.G, glowColor.B));
        fillSoft.Freeze();

        var artLayer = new Canvas { ClipToBounds = true, IsHitTestVisible = false };
        var gNorm = Library.Normalize(m.Group);

        if (gNorm.Contains("bilim") || gNorm.Contains("sci"))
        {
            // Orbital rings & planet horizon
            artLayer.Children.Add(PlaceEllipse(wide ? 420 : 190, wide ? 420 : 190, wide ? 600 : -20, wide ? -110 : -55, strokeSoft, 1.5, fillSoft));
            artLayer.Children.Add(PlaceEllipse(wide ? 300 : 140, wide ? 300 : 140, wide ? 660 : 10, wide ? -50 : -30, strokeBright, 1.0, null));
            artLayer.Children.Add(PlaceEllipse(wide ? 120 : 56, wide ? 120 : 56, wide ? 750 : 62, wide ? 40 : 18, strokeSoft, 1.2, fillSoft));
        }
        else if (gNorm.Contains("aksiyon") || gNorm.Contains("gerilim") || gNorm.Contains("gizem"))
        {
            // Dramatic diagonal beams
            artLayer.Children.Add(MakeBeam(-28, 34, wide ? 560 : 30, -40, fillSoft, strokeSoft));
            artLayer.Children.Add(MakeBeam(-28, 16, wide ? 660 : 88, -20, fillSoft, strokeBright));
        }
        else if (gNorm.Contains("belgesel") || gNorm.Contains("doga"))
        {
            // Layered topographic contour arcs
            artLayer.Children.Add(PlaceEllipse(wide ? 900 : 320, wide ? 260 : 120, wide ? 220 : -60, wide ? 185 : 130, strokeSoft, 1.5, fillSoft));
            artLayer.Children.Add(PlaceEllipse(wide ? 780 : 280, wide ? 220 : 100, wide ? 310 : -35, wide ? 150 : 105, strokeBright, 1.0, null));
            artLayer.Children.Add(PlaceEllipse(wide ? 620 : 240, wide ? 180 : 80, wide ? 400 : -15, wide ? 120 : 85, strokeSoft, 1.2, null));
        }
        else if (gNorm.Contains("haber") || m.Kind == Kind.Live)
        {
            // Concentric broadcast signal arcs
            for (int r = 1; r <= 3; r++)
            {
                double sz = (wide ? 110 : 64) * r;
                artLayer.Children.Add(PlaceEllipse(sz, sz, (wide ? 860 : 115) - sz / 2, (wide ? 130 : 80) - sz / 2,
                    r == 2 ? strokeBright : strokeSoft, 1.2, r == 1 ? fillSoft : null));
            }
        }
        else
        {
            // Studio lens aperture rings
            artLayer.Children.Add(PlaceEllipse(wide ? 360 : 176, wide ? 360 : 176, wide ? 610 : -8, wide ? -70 : -38, strokeSoft, 1.4, fillSoft));
            artLayer.Children.Add(PlaceEllipse(wide ? 230 : 114, wide ? 230 : 114, wide ? 675 : 22, wide ? -5 : -8, strokeBright, 1.0, null));
        }
        root.Children.Add(artLayer);

        // Subtle dark vignette at bottom so titles & buttons stay crisp
        var vig = new LinearGradientBrush(
            new GradientStopCollection
            {
                new(Color.FromArgb(0, 6, 9, 15), 0.25),
                new(Color.FromArgb(145, 6, 9, 15), 0.72),
                new(Color.FromArgb(228, 6, 9, 15), 1.0)
            },
            new Point(0, 0), new Point(0, 1));
        vig.Freeze();
        root.Children.Add(new Border { Background = vig, IsHitTestVisible = false });

        // Watermark icon tucked in bottom-right
        var iconKind = m.Kind switch
        {
            Kind.Series => IconKind.Clapperboard,
            Kind.Movie => IconKind.Film,
            _ => IconKind.Radio
        };
        var wm = Icons.Create(iconKind, wide ? 56 : 26, Theme.Paint(wide ? "#22FFFFFF" : "#34FFFFFF"), filled: false, strokeThickness: 1.5);
        wm.HorizontalAlignment = HorizontalAlignment.Right;
        wm.VerticalAlignment = wide ? VerticalAlignment.Bottom : VerticalAlignment.Top;
        wm.Margin = wide ? new Thickness(0, 0, 14, 12) : new Thickness(0, 11, 11, 0);
        wm.IsHitTestVisible = false;
        root.Children.Add(wm);

        if (showCenterMark)
        {
            if (m.Kind == Kind.Live && !string.IsNullOrWhiteSpace(m.BrandTag))
            {
                var badge = new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(190, glowColor.R, glowColor.G, glowColor.B)),
                    BorderBrush = Theme.Paint("#45FFFFFF"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(wide ? 16 : 12, wide ? 8 : 6, wide ? 16 : 12, wide ? 8 : 6),
                    HorizontalAlignment = wide ? HorizontalAlignment.Left : HorizontalAlignment.Center,
                    VerticalAlignment = wide ? VerticalAlignment.Top : VerticalAlignment.Center,
                    Margin = wide ? new Thickness(18, 16, 0, 0) : new Thickness(0),
                    IsHitTestVisible = false,
                    Child = new TextBlock
                    {
                        Text = m.BrandTag,
                        FontSize = wide ? 20 : 18,
                        FontWeight = FontWeights.Bold,
                        Foreground = Brushes.White
                    }
                };
                root.Children.Add(badge);
            }
            else if (wide)
            {
                var wideStack = new StackPanel
                {
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(14, 0, 64, 14),
                    IsHitTestVisible = false
                };
                if (!string.IsNullOrWhiteSpace(m.Group))
                {
                    wideStack.Children.Add(new TextBlock
                    {
                        Text = m.Group.ToUpper(Strings.CurrentCulture),
                        FontSize = 8.5,
                        FontWeight = FontWeights.Bold,
                        Foreground = new SolidColorBrush(Color.FromArgb(220, accentColor.R, accentColor.G, accentColor.B)),
                        TextTrimming = TextTrimming.CharacterEllipsis
                    });
                }
                wideStack.Children.Add(new TextBlock
                {
                    Text = m.Title,
                    FontSize = 15,
                    FontWeight = FontWeights.Bold,
                    FontFamily = new FontFamily("Georgia"),
                    Foreground = Theme.Paint("#EEFFFFFF"),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Margin = new Thickness(0, 2, 0, 0)
                });
                root.Children.Add(wideStack);
            }
            else
            {
                // Styled editorial poster typography instead of folder monograms
                var textStack = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(13, 0, 13, 14),
                    IsHitTestVisible = false
                };
                if (!string.IsNullOrWhiteSpace(m.Group))
                {
                    var cat = new TextBlock
                    {
                        Text = m.Group.ToUpper(Strings.CurrentCulture),
                        FontSize = 9.0,
                        FontWeight = FontWeights.Bold,
                        Foreground = new SolidColorBrush(Color.FromArgb(220, accentColor.R, accentColor.G, accentColor.B)),
                        TextTrimming = TextTrimming.CharacterEllipsis
                    };
                    textStack.Children.Add(cat);
                }
                var title = new TextBlock
                {
                    Text = m.Title,
                    FontSize = 15.5,
                    FontWeight = FontWeights.Bold,
                    FontFamily = new FontFamily("Georgia"),
                    Foreground = Theme.Paint("#F4F6FA"),
                    TextWrapping = TextWrapping.Wrap,
                    MaxHeight = 46,
                    LineHeight = 20,
                    Margin = new Thickness(0, 3, 0, 0),
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                textStack.Children.Add(title);
                if (m.Year > 0)
                {
                    textStack.Children.Add(new TextBlock
                    {
                        Text = m.Year.ToString(),
                        FontSize = 10,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = Theme.Paint("#B0FFFFFF"),
                        Margin = new Thickness(0, 4, 0, 0)
                    });
                }
                root.Children.Add(textStack);
            }
        }

        return root;
    }

    static Ellipse PlaceEllipse(double w, double h, double left, double top, Brush stroke, double thickness, Brush? fill)
    {
        var el = new Ellipse
        {
            Width = w,
            Height = h,
            Stroke = stroke,
            StrokeThickness = thickness,
            Fill = fill ?? Brushes.Transparent,
            IsHitTestVisible = false
        };
        Canvas.SetLeft(el, left);
        Canvas.SetTop(el, top);
        return el;
    }

    static Border MakeBeam(double angle, double width, double left, double top, Brush fill, Brush border)
    {
        var b = new Border
        {
            Width = width,
            Height = 460,
            Background = fill,
            BorderBrush = border,
            BorderThickness = new Thickness(1, 0, 0, 0),
            RenderTransform = new RotateTransform(angle),
            IsHitTestVisible = false
        };
        Canvas.SetLeft(b, left);
        Canvas.SetTop(b, top);
        return b;
    }
}
