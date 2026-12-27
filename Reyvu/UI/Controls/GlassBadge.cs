using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Reyvu.UI;

/// <summary>
/// Selective specular-rimmed Liquid Glass pill badge for key metadata (4K, HD, LIVE, Seasons, Completed).
/// </summary>
public static class GlassBadge
{
    public static Border Create(string text, Brush accent, IconKind? icon = null, double fontSize = 10.0)
    {
        var ac = accent is SolidColorBrush scb ? scb.Color : Colors.White;
        var bg = new SolidColorBrush(Color.FromArgb(46, ac.R, ac.G, ac.B));
        bg.Freeze();
        var border = new SolidColorBrush(Color.FromArgb(120, ac.R, ac.G, ac.B));
        border.Freeze();

        var stack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (icon.HasValue)
        {
            var ic = Icons.Create(icon.Value, fontSize + 1.5, accent);
            ic.Margin = new Thickness(0, 0, 4, 0);
            stack.Children.Add(ic);
        }
        stack.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = fontSize,
            FontWeight = FontWeights.Bold,
            Foreground = accent,
            VerticalAlignment = VerticalAlignment.Center
        });

        return new Border
        {
            Background = bg,
            BorderBrush = border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(8, 2.5, 8, 2.5),
            VerticalAlignment = VerticalAlignment.Center,
            Child = stack
        };
    }
}
