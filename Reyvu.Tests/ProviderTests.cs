using Reyvu.Core;
using System.Net;
using System.Net.Sockets;
using System.Text;

public class ProviderTests
{
    [Fact]
    public async Task LocalXtreamCatalogAndEpisodes()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        var ct = timeout.Token;
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var server = "http://" + listener.LocalEndpoint;
        var stub = Task.Run(async () =>
        {
            for (int i = 0; i < 7; i++)
            {
                using var client = await listener.AcceptTcpClientAsync(ct);
                using var socket = client.GetStream();
                using var reader = new StreamReader(socket);
                var request = await reader.ReadLineAsync(ct) ?? "";
                while (!string.IsNullOrEmpty(await reader.ReadLineAsync(ct))) { }
                string json = request switch
                {
                    _ when request.Contains("get_series_info") => """{"episodes":{"2":[{"id":"13","episode_num":3}]}}""",
                    _ when request.Contains("categories") => """[{"category_id":"1","category_name":"Drama"}]""",
                    _ when request.Contains("get_series") => """[{"name":"Show","series_id":42,"category_id":"1"}]""",
                    _ => """[{"name":"Test","stream_id":"15","category_id":"1","epg_channel_id":"test.epg.15"}]"""
                };
                await socket.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nConnection: close\r\nContent-Type: application/json\r\nContent-Length: {json.Length}\r\n\r\n{json}"), ct);
            }
        }, ct);
        var res = await Playlist.XtreamWithMetadataAsync(server, "test", "demo", ct);
        var list = res.Items;
        Assert.Equal(3, list.Count);
        var live = Assert.Single(list, x => x.Kind == Kind.Live && x.Url.EndsWith("/15.ts"));
        Assert.Equal("test.epg.15", live.EpgId);
        Assert.Contains(res.EpgUrls, u => u == server + "/xmltv.php?username=test&password=demo");
        Assert.Contains(list, x => x.Kind == Kind.Movie && x.Group == "Drama");
        var episode = Assert.Single(await Playlist.EpisodesAsync(list.Single(x => x.Kind == Kind.Series), ct));
        Assert.Equal(2, episode.Season); Assert.Equal(3, episode.Episode);
        Assert.Equal(server + "/series/test/demo/13.mp4", episode.Url);
        await stub;
    }
}
