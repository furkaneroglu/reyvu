using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Reyvu.Core;

namespace Reyvu.Tests;

public sealed class EpgTests
{
    [Fact]
    public void ParsesXmltvTimestampsAndTimezonesCorrectly()
    {
        Assert.True(Xmltv.TryParseTimestamp("20261220210000 +0300", out var tr));
        Assert.Equal(new DateTimeOffset(2026, 12, 20, 18, 0, 0, TimeSpan.Zero), tr);

        Assert.True(Xmltv.TryParseTimestamp("20261220130000 -0500", out var us));
        Assert.Equal(tr, us);

        Assert.True(Xmltv.TryParseTimestamp("20261220180000 Z", out var z));
        Assert.Equal(tr, z);

        Assert.True(Xmltv.TryParseTimestamp("20261220180000", out var noTz));
        Assert.Equal(tr, noTz);

        Assert.False(Xmltv.TryParseTimestamp("invalid-date", out _));
        Assert.False(Xmltv.TryParseTimestamp("20261399250000 +0000", out _));
    }

    [Fact]
    public void ParsesRealXmltvAndGzipWithNowNextAndSchedule()
    {
        const string xml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE tv SYSTEM "xmltv.dtd">
            <tv generator-info-name="ReyvuTest">
              <channel id="trt1.tr">
                <display-name lang="tr">TRT 1 HD</display-name>
              </channel>
              <channel id="ntv.tr">
                <display-name lang="tr">NTV</display-name>
              </channel>
              <programme start="20261220200000 +0300" stop="20261220210000 +0300" channel="trt1.tr">
                <title lang="tr">Ana Haber Bülteni</title>
                <desc lang="tr">Günün öne çıkan gelişmeleri.</desc>
                <category lang="tr">Haber</category>
              </programme>
              <programme start="20261220210000 +0300" stop="20261220223000 +0300" channel="trt1.tr">
                <title lang="tr">Belgesel Kuşağı</title>
                <desc lang="tr">Anadolu'nun doğası.</desc>
              </programme>
              <programme start="20261220223000 +0300" channel="trt1.tr">
                <title lang="tr">Gece Sineması</title>
              </programme>
            </tv>
            """;

        using var gzStream = new MemoryStream();
        using (var gzip = new GZipStream(gzStream, CompressionLevel.Fastest, leaveOpen: true))
        {
            var bytes = Encoding.UTF8.GetBytes(xml);
            gzip.Write(bytes, 0, bytes.Length);
        }
        gzStream.Position = 0;

        var nowUtc = new DateTimeOffset(2026, 12, 20, 17, 30, 0, TimeSpan.Zero); // 20:30 +03:00
        var guide = Xmltv.Parse(gzStream, referenceNowUtc: nowUtc);

        Assert.Equal(1, guide.ChannelCount);
        Assert.Equal(3, guide.ProgramCount);

        // Match via tvg-id
        var chById = new Media("1", "TRT 1", Kind.Live, "http://example/1.ts", EpgId: "trt1.tr");
        var nn = guide.GetNowNext(chById, nowUtc);
        Assert.NotNull(nn.Now);
        Assert.Equal("Ana Haber Bülteni", nn.Now!.Title);
        Assert.Equal("Haber", nn.Now.Category);
        Assert.Equal(0.5, EpgGuide.ProgressRatio(nn.Now, nowUtc), precision: 2);
        Assert.NotNull(nn.Next);
        Assert.Equal("Belgesel Kuşağı", nn.Next!.Title);

        // Match via display-name fallback when tvg-id is absent
        var chByName = new Media("2", "TRT 1 HD", Kind.Live, "http://example/2.ts");
        var sched = guide.GetSchedule(chByName, nowUtc, TimeSpan.FromHours(12));
        Assert.Equal(3, sched.Count);
        // Programme without explicit stop gets 1h fallback
        Assert.Equal(sched[2].StartUtc + TimeSpan.FromHours(1), sched[2].StopUtc);

        // Timezone formatting
        var istanbul = TimeZoneInfo.CreateCustomTimeZone("TR", TimeSpan.FromHours(3), "TR", "TR");
        Assert.Equal("20:00–21:00", EpgGuide.FormatRange(nn.Now, istanbul));
    }

    [Fact]
    public void RejectsXxeAndBillionLaughsSafely()
    {
        var tempSecret = Path.Combine(Path.GetTempPath(), $"reyvu-xxe-{Guid.NewGuid():N}.txt");
        File.WriteAllText(tempSecret, "TOP_SECRET_VALUE");
        try
        {
            var xxe = $"""
                <?xml version="1.0"?>
                <!DOCTYPE tv [
                  <!ENTITY xxe SYSTEM "{new Uri(tempSecret).AbsoluteUri}">
                ]>
                <tv>
                  <programme start="20261220200000 +0000" stop="20261220210000 +0000" channel="c1">
                    <title>&xxe;</title>
                  </programme>
                </tv>
                """;
            using var ms1 = new MemoryStream(Encoding.UTF8.GetBytes(xxe));
            Assert.ThrowsAny<Exception>(() => Xmltv.Parse(ms1));

            const string laughs = """
                <?xml version="1.0"?>
                <!DOCTYPE tv [
                  <!ENTITY lol "lol">
                  <!ENTITY lol1 "&lol;&lol;&lol;&lol;&lol;&lol;&lol;&lol;&lol;&lol;">
                  <!ENTITY lol2 "&lol1;&lol1;&lol1;&lol1;&lol1;&lol1;&lol1;&lol1;&lol1;&lol1;">
                ]>
                <tv>
                  <programme start="20261220200000 +0000" stop="20261220210000 +0000" channel="c1">
                    <title>&lol2;</title>
                  </programme>
                </tv>
                """;
            using var ms2 = new MemoryStream(Encoding.UTF8.GetBytes(laughs));
            Assert.ThrowsAny<Exception>(() => Xmltv.Parse(ms2));
        }
        finally
        {
            if (File.Exists(tempSecret)) File.Delete(tempSecret);
        }
    }

    [Fact]
    public void ParsesM3uTvgHeaderAndBlocksLocalEpgFromRemotePlaylist()
    {
        const string m3u = """
            #EXTM3U x-tvg-url="epg/guide.xml.gz,file:///C:/secret.xml" url-tvg="https://cdn.example.test/backup.xml"
            #EXTINF:-1 tvg-id="ch.news" tvg-name="Haber HD" group-title="Haber",Haber TV
            streams/haber.ts
            """;

        var remoteOrigin = new Uri("https://provider.example.test/list.m3u");
        var res = Playlist.ParseWithMetadata(m3u, remoteOrigin);

        Assert.Equal(2, res.EpgUrls.Count);
        Assert.Contains("https://provider.example.test/epg/guide.xml.gz", res.EpgUrls);
        Assert.Contains("https://cdn.example.test/backup.xml", res.EpgUrls);
        Assert.DoesNotContain(res.EpgUrls, u => u.StartsWith("file:", StringComparison.OrdinalIgnoreCase));

        var ch = Assert.Single(res.Items);
        Assert.Equal("ch.news", ch.EpgId);
        Assert.Equal("Haber HD", ch.TvgName);
    }

    [Fact]
    public async Task LoadsGzipXmltvOverHttpAndRedactsSecrets()
    {
        const string xml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <tv>
              <channel id="test.1"><display-name>Test Kanal</display-name></channel>
              <programme start="20261220180000 +0000" stop="20261220190000 +0000" channel="test.1">
                <title>Canlı Yayın</title>
              </programme>
            </tv>
            """;

        byte[] gzBytes;
        using (var ms = new MemoryStream())
        {
            using (var gz = new GZipStream(ms, CompressionLevel.Fastest, leaveOpen: true))
            {
                var raw = Encoding.UTF8.GetBytes(xml);
                gz.Write(raw, 0, raw.Length);
            }
            gzBytes = ms.ToArray();
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;

        var serverTask = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync(timeout.Token);
            using var stream = client.GetStream();
            using var reader = new StreamReader(stream);
            _ = await reader.ReadLineAsync(timeout.Token);
            while (!string.IsNullOrEmpty(await reader.ReadLineAsync(timeout.Token))) { }
            var headers = $"HTTP/1.1 200 OK\r\nConnection: close\r\nContent-Type: application/gzip\r\nContent-Length: {gzBytes.Length}\r\n\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(headers), timeout.Token);
            await stream.WriteAsync(gzBytes, timeout.Token);
        }, timeout.Token);

        var url = $"http://127.0.0.1:{port}/xmltv.php?username=myuser&password=supersecret";
        var nowUtc = new DateTimeOffset(2026, 12, 20, 18, 15, 0, TimeSpan.Zero);
        var loaded = await Xmltv.LoadAsync([url], referenceNowUtc: nowUtc, ct: timeout.Token);
        await serverTask;

        Assert.Equal(1, loaded.SourcesLoaded);
        Assert.Equal(0, loaded.SourcesFailed);
        var media = new Media("id1", "Test Kanal", Kind.Live, "http://127.0.0.1/1.ts", EpgId: "test.1");
        Assert.Equal("Canlı Yayın", loaded.Guide.GetNowNext(media, nowUtc).Now?.Title);

        var redacted = Playlist.RedactSecrets("Failed https://user1:pass1@host/live/u2/p2/1.ts?username=myuser&password=supersecret&token=abc");
        Assert.DoesNotContain("pass1", redacted);
        Assert.DoesNotContain("myuser", redacted);
        Assert.DoesNotContain("supersecret", redacted);
        Assert.DoesNotContain("abc", redacted);
        Assert.DoesNotContain("/u2/p2/", redacted);
    }
}
