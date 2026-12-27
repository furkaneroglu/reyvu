namespace Reyvu.Core;

public enum ArtworkFitMode
{
    CoverTop,
    CoverCenter,
    LetterboxBlur,
    RejectLowRes
}

public static class ArtworkFraming
{
    public const int MinWidthPx = 80;
    public const int MinHeightPx = 64;
    public const int MinShortEdgePx = 64;
    public const double MaxCropRatioDiff = 1.38;

    public static ArtworkFitMode Decide(int pixelWidth, int pixelHeight, double targetAspect, bool isWide)
    {
        if (pixelWidth < MinWidthPx || pixelHeight < MinHeightPx || Math.Min(pixelWidth, pixelHeight) < MinShortEdgePx)
            return ArtworkFitMode.RejectLowRes;

        if (targetAspect <= 0)
            return isWide ? ArtworkFitMode.CoverCenter : ArtworkFitMode.CoverTop;

        double srcAspect = (double)pixelWidth / pixelHeight;
        double ratioDiff = Math.Max(srcAspect / targetAspect, targetAspect / srcAspect);
        if (ratioDiff <= MaxCropRatioDiff)
            return isWide ? ArtworkFitMode.CoverCenter : ArtworkFitMode.CoverTop;

        return ArtworkFitMode.LetterboxBlur;
    }

    public static int ComputeDecodeWidth(int naturalWidth, int naturalHeight, int maxWidth)
    {
        if (naturalWidth <= 0 || naturalHeight <= 0 || maxWidth <= 0)
            return 0;
        return naturalWidth > maxWidth ? maxWidth : 0;
    }
}
