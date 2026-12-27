namespace Reyvu.Core;

/// <summary>
/// Pure net10.0 pixel-sampling helper for extracting dark-UI-safe ambient lighting RGB colors
/// from poster/backdrop artwork without depending on WPF types.
/// </summary>
public static class ColorMath
{
    public static (byte R, byte G, byte B) ExtractAmbientRgb(ReadOnlySpan<byte> bgra, int width, int height, (byte R, byte G, byte B) fallback)
    {
        if (width <= 0 || height <= 0 || bgra.Length < width * height * 4)
            return fallback;

        // Quantize into coarse hue buckets weighted by saturation & mid-luminance so vivid accents win
        const int buckets = 12;
        Span<double> weight = stackalloc double[buckets];
        Span<double> sumR = stackalloc double[buckets];
        Span<double> sumG = stackalloc double[buckets];
        Span<double> sumB = stackalloc double[buckets];

        double totalR = 0, totalG = 0, totalB = 0, totalW = 0;

        for (int i = 0; i < width * height; i++)
        {
            int idx = i * 4;
            byte b = bgra[idx];
            byte g = bgra[idx + 1];
            byte r = bgra[idx + 2];
            byte a = bgra[idx + 3];
            if (a < 120) continue;

            double rf = r / 255.0;
            double gf = g / 255.0;
            double bf = b / 255.0;
            double max = Math.Max(rf, Math.Max(gf, bf));
            double min = Math.Min(rf, Math.Min(gf, bf));
            double delta = max - min;
            double lum = 0.2126 * rf + 0.7152 * gf + 0.0722 * bf;

            if (lum < 0.08 || lum > 0.92) continue;

            double sat = max <= 0.0001 ? 0 : delta / max;
            double w = 0.2 + sat * sat * 3.0;
            totalR += r * w;
            totalG += g * w;
            totalB += b * w;
            totalW += w;

            if (sat >= 0.18 && delta > 0.05)
            {
                double hue;
                if (Math.Abs(max - rf) < 0.0001) hue = ((gf - bf) / delta) % 6.0;
                else if (Math.Abs(max - gf) < 0.0001) hue = (bf - rf) / delta + 2.0;
                else hue = (rf - gf) / delta + 4.0;
                if (hue < 0) hue += 6.0;
                int bucket = Math.Clamp((int)(hue / 6.0 * buckets), 0, buckets - 1);
                weight[bucket] += w;
                sumR[bucket] += r * w;
                sumG[bucket] += g * w;
                sumB[bucket] += b * w;
            }
        }

        int best = -1;
        double bestW = 0;
        for (int i = 0; i < buckets; i++)
        {
            if (weight[i] > bestW)
            {
                bestW = weight[i];
                best = i;
            }
        }

        double outR, outG, outB;
        if (best >= 0 && bestW > 0.5)
        {
            outR = sumR[best] / bestW;
            outG = sumG[best] / bestW;
            outB = sumB[best] / bestW;
        }
        else if (totalW > 0.5)
        {
            outR = totalR / totalW;
            outG = totalG / totalW;
            outB = totalB / totalW;
        }
        else
        {
            return fallback;
        }

        return ClampForDarkAura(outR, outG, outB);
    }

    public static (byte R, byte G, byte B) ClampForDarkAura(double r, double g, double b)
    {
        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        if (max < 1) return (90, 118, 168);

        // Keep brightness rich enough to tint dark Liquid Glass without blowing out foreground text
        double targetMax = Math.Clamp(max, 145, 225);
        double scale = targetMax / max;
        double sr = r * scale;
        double sg = g * scale;
        double sb = b * scale;

        // Avoid murky greys by gently boosting contrast if saturation is very low
        double avg = (sr + sg + sb) / 3.0;
        double satBoost = (max - min) / max < 0.2 ? 1.15 : 1.0;
        sr = Math.Clamp(avg + (sr - avg) * satBoost, 24, 240);
        sg = Math.Clamp(avg + (sg - avg) * satBoost, 24, 240);
        sb = Math.Clamp(avg + (sb - avg) * satBoost, 24, 240);

        return ((byte)Math.Round(sr), (byte)Math.Round(sg), (byte)Math.Round(sb));
    }
}
