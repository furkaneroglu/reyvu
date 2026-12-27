using Reyvu.Core;

namespace Reyvu.Tests;

public class V08Tests
{
    [Fact]
    public void ColorMath_ExtractsVibrantColorAndClampsDarkBuffer()
    {
        // 4x4 bright cyan-blue BGRA pixels
        var cyan = new byte[4 * 4 * 4];
        for (int i = 0; i < 16; i++)
        {
            cyan[i * 4 + 0] = 240; // B
            cyan[i * 4 + 1] = 180; // G
            cyan[i * 4 + 2] = 40;  // R
            cyan[i * 4 + 3] = 255; // A
        }
        var (r, g, b) = ColorMath.ExtractAmbientRgb(cyan, 4, 4, (100, 100, 100));
        Assert.True(b > g && g > r, $"Expected blue-dominant tint, got ({r},{g},{b})");
        Assert.InRange(b, 145, 240);

        // Near-black image falls back safely
        var dark = new byte[4 * 4 * 4];
        for (int i = 0; i < 16; i++) dark[i * 4 + 3] = 255;
        Assert.Equal((88, 99, 111), ColorMath.ExtractAmbientRgb(dark, 4, 4, (88, 99, 111)));

        // Empty input falls back safely
        Assert.Equal((10, 20, 30), ColorMath.ExtractAmbientRgb([], 0, 0, (10, 20, 30)));
    }

    [Fact]
    public void Library_BatchSnapshotsMatchSingleQueries()
    {
        using var db = new Library(":memory:");
        db.Toggle("fav-1");
        db.Toggle("fav-2");
        db.Record("vod-done", 98000, 100000);
        db.Record("vod-mid", 30000, 100000);

        var favs = db.GetFavoritesSet();
        Assert.Contains("fav-1", favs);
        Assert.Contains("fav-2", favs);
        Assert.DoesNotContain("vod-done", favs);

        var prog = db.GetProgressMap();
        Assert.True(prog.ContainsKey("vod-done"));
        Assert.True(Library.IsCompleted(prog["vod-done"]));
        Assert.True(prog.ContainsKey("vod-mid"));
        Assert.False(Library.IsCompleted(prog["vod-mid"]));
    }

    [Fact]
    public void Media_SeparatesPosterBackdropAndLogoUrls()
    {
        var explicitUrls = new Media(
            "x1", "Test Film", Kind.Movie, "http://example.test/m.mp4", "Sci-Fi",
            Image: "http://example.test/poster.jpg",
            Backdrop: "http://example.test/backdrop.jpg",
            Logo: "http://example.test/logo.png");
        Assert.Equal("http://example.test/poster.jpg", explicitUrls.PosterUrl);
        Assert.Equal("http://example.test/backdrop.jpg", explicitUrls.BackdropUrl);
        Assert.Equal("http://example.test/backdrop.jpg", explicitUrls.Artwork);
        Assert.Equal("http://example.test/logo.png", explicitUrls.LogoUrl);

        var fallback = new Media("x2", "Legacy", Kind.Live, "http://example.test/l.ts", "News", Image: "http://example.test/icon.png");
        Assert.Equal("http://example.test/icon.png", fallback.PosterUrl);
        Assert.Equal("http://example.test/icon.png", fallback.BackdropUrl);
        Assert.Equal("http://example.test/icon.png", fallback.LogoUrl);
    }
}
