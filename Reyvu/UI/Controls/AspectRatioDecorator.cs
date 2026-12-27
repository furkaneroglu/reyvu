using System.Windows;
using System.Windows.Controls;

namespace Reyvu.UI;

/// <summary>
/// Constrains a single child element to a fixed width/height aspect ratio (e.g. 2:3 poster or 16:9 card).
/// </summary>
public sealed class AspectRatioDecorator : Decorator
{
    public static readonly DependencyProperty AspectRatioProperty = DependencyProperty.Register(
        nameof(AspectRatio),
        typeof(double),
        typeof(AspectRatioDecorator),
        new FrameworkPropertyMetadata(2.0 / 3.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double AspectRatio
    {
        get => (double)GetValue(AspectRatioProperty);
        set => SetValue(AspectRatioProperty, value);
    }

    protected override Size MeasureOverride(Size constraint)
    {
        double ratio = AspectRatio > 0.01 ? AspectRatio : 2.0 / 3.0;
        double w = double.IsInfinity(constraint.Width) || constraint.Width <= 0 ? 200 : constraint.Width;
        double h = w / ratio;

        if (!double.IsInfinity(constraint.Height) && constraint.Height > 0 && h > constraint.Height)
        {
            h = constraint.Height;
            w = h * ratio;
        }

        if (Child != null)
            Child.Measure(new Size(w, h));

        return new Size(w, h);
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        Child?.Arrange(new Rect(0, 0, arrangeSize.Width, arrangeSize.Height));
        return arrangeSize;
    }
}
