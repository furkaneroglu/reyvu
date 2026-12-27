using Reyvu.Core;
using Xunit;

namespace Reyvu.Tests;

public sealed class PlaylistTests
{
    [Fact]
    public void ReadsQuotedMetadataAndResolvesRelativeUrls()
    {
        const string input = """
            #EXTM3U
            #EXTINF:-1 tvg-id="news" tvg-logo="img/news.png" group-title="World, news",News, International
            streams/news.ts
            #EXTINF:-1,Movie
            https://vod.example.test/movie/u/p/21.mp4
            """;

        var playlist = Playlist.Parse(input, new Uri("https://provider.example.test/demo/list.m3u"));

        Assert.Collection(playlist,
            news =>
            {
                Assert.Equal(Kind.Live, news.Kind);
                Assert.Equal("News, International", news.Title);
                Assert.Equal("World, news", news.Group);
                Assert.Equal("https://provider.example.test/demo/img/news.png", news.Image);
                Assert.Equal("https://provider.example.test/demo/streams/news.ts", news.Url);
            },
            movie => Assert.Equal(Kind.Movie, movie.Kind));
    }

    [Fact]
    public void IdIsStableAcrossTokenChanges()
    {
        var before = Assert.Single(Playlist.Parse("#EXTINF:-1 tvg-id=\"news\",News\nhttps://provider.example.test/1.ts?token=one"));
        var after = Assert.Single(Playlist.Parse("#EXTINF:-1 tvg-id=\"news\",Renamed\nhttps://provider.example.test/1.ts?token=two"));

        Assert.Equal(before.Id, after.Id);
        Assert.NotEqual(before.Url, after.Url);
    }

    [Fact]
    public void RemotePlaylistCannotResolveLocalFiles()
    {
        var origin = new Uri("https://provider.example.test/list.m3u");
        const string input = """
            #EXTINF:-1,Local
            file:///C:/Videos/private.mp4
            #EXTINF:-1,Safe
            #EXTGRP:News
            https://provider.example.test/live/1.ts
            """;

        var item = Assert.Single(Playlist.Parse(input, origin));

        Assert.Equal("Safe", item.Title);
        Assert.Equal("News", item.Group);
    }

    [Fact]
    public void ClassifiesAndGroupsM3uSeriesEpisodes()
    {
        const string input = """
            #EXTM3U
            #EXTINF:-1 group-title="Belgesel",Kuzey Rüzgarı S02 E01
            https://provider.example.test/series/u/p/201.mkv
            #EXTINF:-1 group-title="Belgesel",Kuzey Rüzgarı S01 E02
            https://provider.example.test/series/u/p/102.mkv
            #EXTINF:-1 group-title="Belgesel",Kuzey Rüzgarı S01 E01
            https://provider.example.test/series/u/p/101.mkv
            #EXTINF:-1 group-title="Belgesel",Tekil Özel Bölüm
            https://provider.example.test/series/u/p/999.mp4
            #EXTINF:-1 group-title="Sinema",Harika Film
            https://provider.example.test/movie/u/p/500.mp4
            #EXTINF:-1 group-title="Haber",Haber 1
            https://provider.example.test/live/u/p/1.ts
            """;

        var result = Playlist.ParseWithMetadata(input, new Uri("https://provider.example.test/list.m3u"));

        Assert.Equal(4, result.Items.Count);
        Assert.Single(result.Items, x => x.Kind == Kind.Live);
        Assert.Single(result.Items, x => x.Kind == Kind.Movie);
        var seriesItems = result.Items.Where(x => x.Kind == Kind.Series).ToList();
        Assert.Equal(2, seriesItems.Count);

        var grouped = seriesItems.Single(x => x.Title == "Kuzey Rüzgarı");
        Assert.Equal(2, grouped.Season);
        Assert.Equal(0, grouped.Episode);
        Assert.NotNull(result.SeriesEpisodes);
        var eps = result.SeriesEpisodes![grouped.Id];
        Assert.Equal(3, eps.Count);
        Assert.Equal((1, 1), (eps[0].Season, eps[0].Episode));
        Assert.Equal((1, 2), (eps[1].Season, eps[1].Episode));
        Assert.Equal((2, 1), (eps[2].Season, eps[2].Episode));

        var standalone = seriesItems.Single(x => x.Title == "Tekil Özel Bölüm");
        Assert.Contains("/series/u/p/999.mp4", standalone.Url);
    }

    [Theory]
    [InlineData("Kara Kutu S01E05", "Kara Kutu", 1, 5)]
    [InlineData("Kara Kutu S02 E12 - Final", "Kara Kutu", 2, 12)]
    [InlineData("Night Sky 3x04", "Night Sky", 3, 4)]
    [InlineData("Yabancı Sezon 1 Bölüm 2", "Yabancı", 1, 2)]
    public void TryParseEpisodeInfo_ParsesCommonFormats(string raw, string expectedName, int s, int e)
    {
        Assert.True(Playlist.TryParseEpisodeInfo(raw, out var name, out int season, out int episode, out _));
        Assert.Equal(expectedName, name);
        Assert.Equal(s, season);
        Assert.Equal(e, episode);
    }
}
