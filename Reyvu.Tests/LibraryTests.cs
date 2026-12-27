using Reyvu.Core;
public class LibraryTests
{
    [Fact]
    public void RemovingSeriesClearsRelatedEpisodesButKeepsFavoritesAndOtherShows()
    {
        using var db = new Library(":memory:");
        db.Record("show", 0);
        db.Record("episode1", 500, 1000, "show");
        db.Record("episode2", 700, 1000, "show");
        db.Record("legacy", 200, 1000);
        db.Record("unrelated", 400, 1000, "other");
        db.Toggle("episode1");
        db.RemoveSeriesHistory("show", ["legacy"]);
        Assert.Equal("unrelated", Assert.Single(db.Ids(false)));
        Assert.Equal("episode1", Assert.Single(db.Ids(true)));
        Assert.Equal(0, db.Position("legacy"));
        Assert.Equal(0, db.Position("episode1"));
    }
    [Fact]
    public void ResumeByEpisode()
    {
        using var db = new Library(":memory:");
        Assert.Empty(db.Ids()); db.Toggle("1"); db.Record("1", 12000); db.Record("2", 45000);
        Assert.Equal(12000, db.Position("1")); Assert.Equal("2", db.Ids()[0]); Assert.Equal("1", db.Ids(true).Single());
        db.Toggle("1"); Assert.Empty(db.Ids(true)); Assert.Equal(12000, db.Position("1"));
    }
    [Fact] public void TurkishSearch() => Assert.Equal("yildizlararasi", Library.Normalize("Yıldızlararası"));

    [Fact]
    public void HistoryClearAndRemovePreserveFavorites()
    {
        using var db = new Library(":memory:");
        db.Toggle("fav-only");
        db.Record("watched-1", 30_000, 100_000);
        db.Record("watched-2", 96_000, 100_000);
        db.Toggle("watched-2");

        Assert.False(db.IsCompleted("watched-1"));
        Assert.True(db.IsCompleted("watched-2"));
        Assert.Equal(2, db.Ids(false).Count);
        Assert.Equal(2, db.Ids(true).Count);

        db.RemoveFromHistory("watched-1");
        Assert.Single(db.Ids(false));
        Assert.Equal(2, db.Ids(true).Count);

        db.ClearHistory();
        Assert.Empty(db.Ids(false));
        Assert.Equal(2, db.Ids(true).Count);
    }

    [Fact]
    public void FavoritesOrderIsMostRecentlyAddedFirst()
    {
        using var db = new Library(":memory:");
        db.Toggle("a");
        Thread.Sleep(5);
        db.Toggle("b");
        Thread.Sleep(5);
        db.Toggle("c");
        Assert.Equal(["c", "b", "a"], db.Ids(true));

        db.Toggle("a"); // remove
        Thread.Sleep(5);
        db.Toggle("a"); // re-add at top
        Assert.Equal(["a", "c", "b"], db.Ids(true));
    }
}
