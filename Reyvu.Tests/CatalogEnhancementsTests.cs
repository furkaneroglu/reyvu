using System.Net;
using System.Text;
using Reyvu.Core;

namespace Reyvu.Tests;

public class CatalogEnhancementsTests
{
    [Fact]
    public void M3uParser_DetectsTurkishEpisodeFormats_AndGroupsSeries()
    {
        var m3u = """
            #EXTM3U
            #EXTINF:-1 group-title="TR DİZİ" imdb-rating="8.4",Kızılcık Şerbeti 1. Sezon 2. Bölüm - Yüzleşme
            http://example.test/vod/kizilcik_s1b2.mp4
            #EXTINF:-1 group-title="TR DİZİ",Kızılcık Şerbeti S01B01 - Başlangıç
            http://example.test/vod/kizilcik_s1b1.mp4
            #EXTINF:-1 group-title="Yabancı Diziler",Dark Episode 3
            http://example.test/vod/dark_3.mkv
            #EXTINF:-1 group-title="TR DİZİ",Genel Dizi Tanıtım
            http://example.test/vod/tanitim.mp4
            """;

        var result = Playlist.ParseWithMetadata(m3u, new Uri("http://example.test/list.m3u"));

        var kizilcik = Assert.Single(result.Items, m => m.Kind == Kind.Series && m.Title.Contains("Kızılcık"));
        Assert.Equal(8.4, kizilcik.Rating);
        Assert.NotNull(result.SeriesEpisodes);
        Assert.Equal(2, result.SeriesEpisodes![kizilcik.Id].Count);
        Assert.Contains(result.Items, m => m.Kind == Kind.Series && m.Title == "Dark");
        Assert.Contains(result.Items, m => m.Kind == Kind.Series && m.Title == "Genel Dizi Tanıtım");

        // Episode title search hits parent series
        var index = new CatalogSearchIndex(result.Items, result.SeriesEpisodes);
        var hits = Catalog.SearchAndRank(result.Items, "yüzleşme", index);
        Assert.Contains(hits, m => m.Id == kizilcik.Id);
    }

    [Theory]
    [InlineData("8.4", null, "Film", 8.4)]
    [InlineData("8,4/10", null, "Film", 8.4)]
    [InlineData(null, "4.2", "Film", 8.4)]
    [InlineData("", "", "Interstellar (IMDb 8.7)", 8.7)]
    [InlineData("", "", "Test Film (7.5/10)", 7.5)]
    [InlineData("", "", "Test ★ 9,1", 9.1)]
    [InlineData("", "", "Film 2024 1080p S01E05", 0.0)]
    [InlineData("0", "0", "Film", 0.0)]
    public void TryParseRating_ParsesValidFormatsAndRejectsNoise(string? attr, string? rating5, string title, double expected)
    {
        Assert.Equal(expected, Playlist.TryParseRating(attr, rating5, title));
    }

    [Fact]
    public async Task Xtream_ObjectKeyedSeries_ParsesRatingAndYear()
    {
        using var listener = new HttpListener();
        int port = FindFreePort();
        var prefix = $"http://127.0.0.1:{port}/";
        listener.Prefixes.Add(prefix);
        listener.Start();

        var serverTask = Task.Run(async () =>
        {
            while (listener.IsListening)
            {
                HttpListenerContext ctx;
                try { ctx = await listener.GetContextAsync(); }
                catch { break; }

                string action = ctx.Request.QueryString["action"] ?? "";
                string body = action switch
                {
                    "get_series_categories" => """{"1":{"category_id":"10","category_name":"Dram Dizileri"}}""",
                    "get_series" => """{"1":{"series_id":55,"name":"Sıfır Bir","category_id":"10","cover":"http://img.test/p.jpg","rating":"8.6","releaseDate":"2019-04-12"}}""",
                    "get_vod_streams" => """[{"stream_id":77,"name":"Dune 2","category_id":"1","rating_5based":"4.3","year":"2024"}]""",
                    _ => "[]"
                };
                var bytes = Encoding.UTF8.GetBytes(body);
                ctx.Response.ContentType = "application/json";
                ctx.Response.ContentLength64 = bytes.Length;
                await ctx.Response.OutputStream.WriteAsync(bytes);
                ctx.Response.Close();
            }
        });

        try
        {
            var res = await Playlist.XtreamWithMetadataAsync(prefix, "u", "p", CancellationToken.None);
            var series = Assert.Single(res.Items, m => m.Kind == Kind.Series);
            Assert.Equal("Sıfır Bir", series.Title);
            Assert.Equal("Dram Dizileri", series.Group);
            Assert.Equal(8.6, series.Rating);
            Assert.Equal(2019, series.Year);

            var movie = Assert.Single(res.Items, m => m.Kind == Kind.Movie);
            Assert.Equal(8.6, movie.Rating);
            Assert.Equal(2024, movie.Year);
        }
        finally
        {
            listener.Stop();
            await serverTask;
        }
    }

    [Fact]
    public void SearchAndRank_AndSelectBalancedPage_PreserveSeriesVisibility()
    {
        var items = new List<Media>();
        for (int i = 0; i < 550; i++)
            items.Add(new Media($"live-{i}", $"Spor Kanal {i} a", Kind.Live, $"http://t/{i}.ts"));
        for (int i = 0; i < 50; i++)
            items.Add(new Media($"mov-{i}", $"Film {i} a", Kind.Movie, $"http://t/{i}.mp4"));
        for (int i = 0; i < 10; i++)
            items.Add(new Media($"ser-{i}", $"Dizi {i} a", Kind.Series, $"http://t/s/{i}"));
        items.Add(new Media("exact", "Alpha", Kind.Series, "http://t/exact"));

        var index = new CatalogSearchIndex(items);
        var ranked = Catalog.SearchAndRank(items, "alpha", index);
        Assert.Equal("exact", ranked[0].Id);

        var broad = Catalog.SearchAndRank(items, "a", index);
        var page = Catalog.SelectBalancedPage(broad, 500);
        Assert.Equal(500, page.Count);
        Assert.Contains(page, m => m.Kind == Kind.Series);
        Assert.Equal(11, page.Count(m => m.Kind == Kind.Series));
    }

    [Fact]
    public void FilterAndSort_Rating_OrdersHighestFirst()
    {
        var items = new[]
        {
            new Media("a", "A", Kind.Movie, "", "Dram", Rating: 7.2, Year: 2020),
            new Media("b", "B", Kind.Movie, "", "Dram", Rating: 9.1, Year: 2019),
            new Media("c", "C", Kind.Movie, "", "Dram", Rating: 0.0, Year: 2024)
        };
        var sorted = Catalog.FilterAndSort(items, Catalog.AllGroupToken, "rating");
        Assert.Equal(["b", "a", "c"], sorted.Select(x => x.Id).ToArray());
    }

    [Fact]
    public void SourceSyncFormatter_FormatsExpectedStates()
    {
        Strings.SetLanguage("tr");
        var now = new DateTimeOffset(2026, 12, 28, 14, 30, 0, TimeSpan.FromHours(3));
        Assert.Equal(Strings.Get("rail.sync_never"), SourceSyncFormatter.FormatLastSync(null, now));
        Assert.Equal(Strings.Get("rail.sync_just_now"), SourceSyncFormatter.FormatLastSync(now.AddSeconds(-30).ToUniversalTime(), now));
        Assert.Contains("10:15", SourceSyncFormatter.FormatLastSync(new DateTimeOffset(2026, 12, 28, 10, 15, 0, TimeSpan.FromHours(3)).ToUniversalTime(), now));
        Assert.Contains("27", SourceSyncFormatter.FormatLastSync(new DateTimeOffset(2026, 12, 27, 22, 0, 0, TimeSpan.FromHours(3)).ToUniversalTime(), now));
    }

    [Fact]
    public void ArtworkFraming_AppliesRulesAndPreventsUpscale()
    {
        Assert.Equal(ArtworkFitMode.RejectLowRes, ArtworkFraming.Decide(48, 48, 2.0 / 3.0, false));
        Assert.Equal(ArtworkFitMode.CoverTop, ArtworkFraming.Decide(500, 750, 2.0 / 3.0, false));
        Assert.Equal(ArtworkFitMode.CoverCenter, ArtworkFraming.Decide(1280, 720, 16.0 / 9.0, true));
        Assert.Equal(ArtworkFitMode.LetterboxBlur, ArtworkFraming.Decide(1280, 720, 2.0 / 3.0, false));

        Assert.Equal(0, ArtworkFraming.ComputeDecodeWidth(320, 480, 540));
        Assert.Equal(540, ArtworkFraming.ComputeDecodeWidth(1200, 1800, 540));
    }

    static int FindFreePort()
    {
        var l = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        l.Start();
        int port = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return port;
    }
}
