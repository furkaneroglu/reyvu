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
}
