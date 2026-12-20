using Reyvu.Core;

namespace Reyvu.Tests;

public sealed class CatalogTests
{
    [Fact]
    public void FiltersAndSortsMoviesWithTurkishLocale()
    {
        var movies = Demo.Items().Where(m => m.Kind == Kind.Movie).ToList();

        var sciFi = Catalog.FilterAndSort(movies, "Bilim kurgu", "newest");
        Assert.Equal(3, sciFi.Count);
        Assert.Equal("Dune: İkinci Bölüm", sciFi[0].Title);
        Assert.Equal(2024, sciFi[0].Year);

        var byTitle = Catalog.FilterAndSort(movies, "Tümü", "title");
        Assert.Equal("Başlangıç", byTitle[0].Title);
        Assert.Equal("Yıldızlararası", byTitle[^1].Title);
    }

    [Fact]
    public void FiltersLiveChannelsByCategoryAndTurkishSearch()
    {
        var channels = Demo.Items().Where(m => m.Kind == Kind.Live).ToList();

        var docs = Catalog.FilterChannels(channels, "Belgesel", "");
        Assert.Equal(3, docs.Count);

        var query = Catalog.FilterChannels(channels, "Tümü", "vahsi");
        var only = Assert.Single(query);
        Assert.Equal("National Geographic", only.Title);
    }

    [Fact]
    public void LibraryStoresDurationWithoutBreakingPosition()
    {
        using var db = new Library(":memory:");
        db.Record("m1", 120_000, 600_000);
        Assert.Equal(120_000, db.Position("m1"));
        Assert.Equal(600_000, db.Duration("m1"));

        db.Record("m1", 240_000);
        Assert.Equal(240_000, db.Position("m1"));
        Assert.Equal(600_000, db.Duration("m1"));
    }
}
