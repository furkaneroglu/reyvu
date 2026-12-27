using System.Collections.Concurrent;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Reyvu.Core;

namespace Reyvu.UI;

/// <summary>
/// Extracts and caches dark-UI-safe ambient accent colors from poster/backdrop BitmapSource images
/// by downsampling to 32x32 BGRA32 and delegating scoring to pure net10.0 ColorMath.
/// </summary>
public static class ArtworkPalette
{
    static readonly ConcurrentDictionary<string, Color> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static Color Extract(ImageSource? source, string? cacheKey, Color fallback)
    {
        if (!string.IsNullOrWhiteSpace(cacheKey) && Cache.TryGetValue(cacheKey, out var cached))
            return cached;

        if (source is not BitmapSource bs || bs.PixelWidth <= 0 || bs.PixelHeight <= 0)
            return fallback;

        try
        {
            const int sampleSize = 32;
            double sx = (double)sampleSize / bs.PixelWidth;
            double sy = (double)sampleSize / bs.PixelHeight;
            var scaled = new TransformedBitmap(bs, new ScaleTransform(sx, sy));
            var bgraBmp = new FormatConvertedBitmap(scaled, PixelFormats.Bgra32, null, 0);

            int w = Math.Max(1, bgraBmp.PixelWidth);
            int h = Math.Max(1, bgraBmp.PixelHeight);
            int stride = w * 4;
            var pixels = new byte[stride * h];
            bgraBmp.CopyPixels(pixels, stride, 0);

            var (r, g, b) = ColorMath.ExtractAmbientRgb(pixels, w, h, (fallback.R, fallback.G, fallback.B));
            var color = Color.FromRgb(r, g, b);
            if (!string.IsNullOrWhiteSpace(cacheKey))
                Cache[cacheKey] = color;
            return color;
        }
        catch
        {
            return fallback;
        }
    }

    public static Color WithAlpha(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);

    public static Color ForMediaFallback(Media m)
    {
        var hex = Theme.CategoryHex(m.Group, m.Kind);
        return Theme.ParseColor(hex);
    }
}
