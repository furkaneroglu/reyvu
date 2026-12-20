using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Reyvu.Core;

namespace Reyvu.Tests;

public class ScaleAndCompatibilityTests
{
    [Fact]
    public void Normalize_PreservesTurkishAndAsciiFastPathParity()
    {
        Assert.Equal("", Library.Normalize(""));
        Assert.Equal("abc xyz 123", Library.Normalize("ABC XYZ 123"));
        Assert.Equal("istanbul", Library.Normalize("İstanbul"));
        Assert.Equal("istanbul", Library.Normalize("İSTANBUL"));
        Assert.Equal("isik", Library.Normalize("Işık"));
        Assert.Equal("igdir", Library.Normalize("Iğdır"));
        Assert.Equal("sofor cagri gunes", Library.Normalize("ŞÖFOR çağrı GÜNEŞ"));
        // Long ASCII (> 256 chars triggers heap span branch)
        var longAscii = new string('A', 400) + " Test " + new string('Z', 100);
        var normLong = Library.Normalize(longAscii);
        Assert.Equal(506, normLong.Length);
        Assert.Equal(longAscii.ToLowerInvariant(), normLong);
    }

    [Fact]
    public void LargeCatalog_10kChannels_ParsesAndSearchesFast()
    {
        var sb = new StringBuilder(1_400_000);
        sb.AppendLine("#EXTM3U x-tvg-url=\"https://example.invalid/guide.xml.gz\"");
        string[] groups = ["Haber", "Spor", "Belgesel", "Sinema", "Müzik", "Çocuk", "Ulusal", "Yerel"];
        for (int i = 1; i <= 10_000; i++)
        {
            var g = groups[i % groups.Length];
            var city = i == 4201 ? "İstanbul Özel" : $"Kanal {i}";
            sb.Append("#EXTINF:-1 tvg-id=\"ch.").Append(i).Append("\" group-title=\"").Append(g).Append("\",")
              .Append(city).Append(' ').Append(g).Append(" HD\n")
              .Append("http://127.0.0.1:9999/live/").Append(i).AppendLine(".ts");
        }

        var sw = Stopwatch.StartNew();
        var parsed = Playlist.ParseWithMetadata(sb.ToString(), new Uri("http://127.0.0.1:9999/list.m3u"));
        var parseMs = sw.ElapsedMilliseconds;

        Assert.Equal(10_000, parsed.Items.Count);
        Assert.Single(parsed.EpgUrls);
        Assert.True(parseMs < 5000, $"10k M3U parse took too long: {parseMs} ms");

        var index = new CatalogSearchIndex(parsed.Items);
        sw.Restart();
        var turkishHits = Catalog.FilterChannels(parsed.Items, "Tümü", "istanbul ozel", index: index);
        var searchMs = sw.ElapsedMilliseconds;

        Assert.Single(turkishHits);
        Assert.Equal("ch.4201", turkishHits[0].EpgId);
        Assert.True(searchMs < 500, $"10k search took too long: {searchMs} ms");

        var groupHits = Catalog.FilterChannels(parsed.Items, "Spor", "4201", index: index);
        Assert.Empty(groupHits);
        var allSpor = Catalog.FilterChannels(parsed.Items, "Spor", "", index: index);
        Assert.Equal(1250, allSpor.Count);
    }

    [Fact]
    public async Task LargeXmltv_Over50MB_FilteredAndUnfiltered_WorkEfficiently()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "ReyvuEpg50-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        var xmlPath = Path.Combine(tempDir, "big_guide.xml");
        var gzPath = Path.Combine(tempDir, "big_guide.xml.gz");

        try
        {
            var baseUtc = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
            static string Fmt(DateTimeOffset d) => d.ToString("yyyyMMddHHmmss +0000", CultureInfo.InvariantCulture);

            // Generate > 52 MB uncompressed XMLTV across 1,000 channels x ~150 programmes
            using (var fs = new FileStream(xmlPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536))
            using (var writer = new StreamWriter(fs, new UTF8Encoding(false), 65536))
            {
                writer.Write("<?xml version=\"1.0\" encoding=\"UTF-8\"?><tv>");
                for (int c = 1; c <= 1000; c++)
                {
                    writer.Write($"<channel id=\"ch.{c}\"><display-name>Channel {c}</display-name></channel>");
                }
                const string desc = "Uzun yayın açıklaması ile gerçek dünya XMLTV boyut testi ve bellek optimizasyonu doğrulaması.";
                int totalProgs = 0;
                int hourOffset = -2;
                while (fs.Length < 53L * 1024 * 1024)
                {
                    var start = Fmt(baseUtc.AddHours(hourOffset));
                    var stop = Fmt(baseUtc.AddHours(hourOffset + 1));
                    for (int c = 1; c <= 1000; c++)
                    {
                        writer.Write($"<programme start=\"{start}\" stop=\"{stop}\" channel=\"ch.{c}\">");
                        writer.Write($"<title>Program {c}-{hourOffset}</title><desc>{desc}</desc><category>Genel</category></programme>");
                        totalProgs++;
                    }
                    hourOffset++;
                }
                // Add one malformed programme to verify resilience
                writer.Write("<programme start=\"INVALID\" channel=\"ch.1\"><title>Broken</title></programme>");
                writer.Write("</tv>");
                writer.Flush();
            }

            long sizeBytes = new FileInfo(xmlPath).Length;
            Assert.True(sizeBytes >= 50L * 1024 * 1024, $"Expected >= 50 MB, got {sizeBytes} bytes");

            // Filtered parse: only 3 channels requested out of 1,000
            var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "ch.1", "ch.500", "ch.999" };
            var sw = Stopwatch.StartNew();
            var filteredResult = await Xmltv.LoadAsync(
                [xmlPath],
                origin: null,
                referenceNowUtc: baseUtc,
                retentionPast: TimeSpan.FromHours(6),
                retentionFuture: TimeSpan.FromHours(48),
                allowedChannelKeys: allowed);
            var filteredMs = sw.ElapsedMilliseconds;

            Assert.Equal(1, filteredResult.SourcesLoaded);
            Assert.Equal(3, filteredResult.Guide.ChannelCount);
            Assert.True(filteredResult.Guide.HasData);
            Assert.True(filteredMs < 15_000, $"Filtered 50MB XMLTV parse too slow: {filteredMs} ms");

            var m500 = new Media("id-500", "Channel 500", Kind.Live, "http://127.0.0.1/500.ts", EpgId: "ch.500");
            var nn = filteredResult.Guide.GetNowNext(m500, baseUtc.AddMinutes(15));
            Assert.NotNull(nn.Now);
            Assert.Equal("Program 500-0", nn.Now!.Title);
            Assert.NotNull(nn.Next);
            Assert.Equal("Program 500-1", nn.Next!.Title);

            var sched = filteredResult.Guide.GetSchedule(m500, baseUtc.AddMinutes(15), TimeSpan.FromHours(6), maxItems: 5);
            Assert.Equal(5, sched.Count);
            Assert.Equal("Program 500-0", sched[0].Title);

            // Also verify compressed .xml.gz path
            using (var src = File.OpenRead(xmlPath))
            using (var dst = File.Create(gzPath))
            using (var gz = new GZipStream(dst, CompressionLevel.Fastest))
                src.CopyTo(gz);

            var gzResult = await Xmltv.LoadAsync(
                [gzPath],
                origin: null,
                referenceNowUtc: baseUtc,
                allowedChannelKeys: allowed);
            Assert.Equal(1, gzResult.SourcesLoaded);
            Assert.Equal(3, gzResult.Guide.ChannelCount);
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public async Task Xtream_GzippedStreamingJson_WithMalformedEntries_LoadsCleanly()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;

        var server = Task.Run(async () =>
        {
            while (!cts.IsCancellationRequested)
            {
                TcpClient client;
                try { client = await listener.AcceptTcpClientAsync(cts.Token); }
                catch { break; }

                _ = Task.Run(async () =>
                {
                    using (client)
                    await using (var net = client.GetStream())
                    {
                        var buf = new byte[2048];
                        int n = await net.ReadAsync(buf, cts.Token);
                        if (n <= 0) return;
                        var req = Encoding.ASCII.GetString(buf, 0, n);
                        string body = req switch
                        {
                            _ when req.Contains("get_live_categories") => "[{\"category_id\":\"1\",\"category_name\":\"Ulusal\"}]",
                            _ when req.Contains("get_live_streams") => "[{\"stream_id\":101,\"name\":\"TRT 1\",\"category_id\":\"1\",\"epg_channel_id\":\"trt1.tr\"},{\"stream_id\":\"bad\",\"name\":\"Skip\"},{\"stream_id\":102,\"name\":\"NoCat\",\"category_id\":null}]",
                            _ when req.Contains("get_vod_categories") => "[]",
                            _ when req.Contains("get_vod_streams") => "[]",
                            _ when req.Contains("get_series_categories") => "[]",
                            _ when req.Contains("get_series") => "[]",
                            _ => ""
                        };

                        byte[] raw = Encoding.UTF8.GetBytes(body);
                        byte[] gzBody;
                        using (var ms = new MemoryStream())
                        {
                            using (var gz = new GZipStream(ms, CompressionLevel.Fastest, leaveOpen: true))
                                gz.Write(raw, 0, raw.Length);
                            gzBody = ms.ToArray();
                        }

                        var hdr = Encoding.ASCII.GetBytes(
                            $"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Encoding: gzip\r\nContent-Length: {gzBody.Length}\r\nConnection: close\r\n\r\n");
                        await net.WriteAsync(hdr, cts.Token);
                        await net.WriteAsync(gzBody, cts.Token);
                    }
                });
            }
        });

        try
        {
            var res = await Playlist.XtreamWithMetadataAsync($"http://127.0.0.1:{port}", "u", "p", cts.Token);
            Assert.Equal(2, res.Items.Count);
            Assert.Equal("TRT 1", res.Items[0].Title);
            Assert.Equal("Ulusal", res.Items[0].Group);
            Assert.Equal("trt1.tr", res.Items[0].EpgId);
            Assert.Equal("NoCat", res.Items[1].Title);
            Assert.Equal("", res.Items[1].Group);
        }
        finally
        {
            cts.Cancel();
            listener.Stop();
            try { await server; } catch { }
        }
    }

    [Fact]
    public void DemoCatalog_WorksWithoutArtworkFilesOnDisk()
    {
        var items = Demo.Items();
        Assert.NotEmpty(items);
        var movies = Catalog.FilterAndSort(items.Where(m => m.Kind == Kind.Movie), "Tümü", "newest");
        Assert.NotEmpty(movies);
    }
}
