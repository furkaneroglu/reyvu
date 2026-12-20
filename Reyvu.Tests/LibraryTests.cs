using Reyvu.Core;
public class LibraryTests
{
    [Fact]
    public void ResumeByEpisode()
    {
        using var db = new Library(":memory:");
        Assert.Empty(db.Ids()); db.Toggle("1"); db.Record("1", 12000); db.Record("2", 45000);
        Assert.Equal(12000, db.Position("1")); Assert.Equal("2", db.Ids()[0]); Assert.Equal("1", db.Ids(true).Single());
        db.Toggle("1"); Assert.Empty(db.Ids(true)); Assert.Equal(12000, db.Position("1"));
    }
    [Fact] public void TurkishSearch() => Assert.Equal("yildizlararasi", Library.Normalize("Yıldızlararası"));
}
