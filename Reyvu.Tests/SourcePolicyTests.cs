using System.Net;
using System.Net.Sockets;
using System.Text;
using Reyvu.Core;

namespace Reyvu.Tests;

public sealed class SourcePolicyTests
{
    [Fact]
    public async Task XtreamPasswordIsReusedOnlyForTheSameLocalServerAndUser()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        var ct = timeout.Token;
        using var previousServer = new TcpListener(IPAddress.Loopback, 0);
        using var nextServer = new TcpListener(IPAddress.Loopback, 0);
        previousServer.Start();
        nextServer.Start();
        var previousAddress = $"http://{previousServer.LocalEndpoint}";
        var nextAddress = $"http://{nextServer.LocalEndpoint}";
        const string username = "fixture-user";
        const string previousPassword = "fixture-first";
        const string nextPassword = "fixture-second";
        var previous = new SourceConfig(previousAddress, username, previousPassword,
            previousAddress + "/guide.xml?token=fixture");

        var same = SourcePolicy.Resolve(previous, true, " " + previousAddress, username + " ", "", previous.EpgLocation);
        Assert.Equal(previous, same);
        var previousRequests = ServeCatalogAsync(previousServer, ct);
        Assert.Single((await same!.LoadAsync(ct)).Items);
        Assert.All(await previousRequests, request => Assert.Contains("password=" + previousPassword, request));

        Assert.Null(SourcePolicy.Resolve(previous, true, nextAddress, username, "", previous.EpgLocation));
        Assert.False(nextServer.Pending());

        var changed = SourcePolicy.Resolve(previous, true, nextAddress, username, nextPassword, previous.EpgLocation);
        Assert.NotNull(changed);
        Assert.Empty(changed.EpgLocation);
        var nextRequests = ServeCatalogAsync(nextServer, ct);
        var result = await changed.LoadAsync(ct);
        Assert.Single(result.Items);
        Assert.Equal(nextAddress + "/xmltv.php?username=" + username + "&password=" + nextPassword, Assert.Single(result.EpgUrls));
        Assert.All(await nextRequests, request =>
        {
            Assert.Contains("password=" + nextPassword, request);
            Assert.DoesNotContain(previousPassword, request);
        });
    }

    [Theory]
    [InlineData("https://provider.example.test", "different-user")]
    [InlineData("https://provider.example.test:8443", "test-user")]
    [InlineData("http://provider.example.test", "test-user")]
    [InlineData("https://provider.example.test/other-account", "test-user")]
    public void XtreamRequiresAnExplicitPasswordWhenAccountChanges(string location, string user)
    {
        var previous = new SourceConfig("https://provider.example.test", "test-user", "fixture-password");

        Assert.Null(SourcePolicy.Resolve(previous, true, location, user, "", ""));
    }

    [Fact]
    public void ChangingPasswordOrSourceDropsTheInheritedGuideButAcceptsANewGuide()
    {
        var previous = new SourceConfig("https://provider.example.test", "test-user", "fixture-password",
            "https://provider.example.test/guide.xml?token=old");
        const string newGuide = "https://guides.example.test/guide.xml";

        var rotated = SourcePolicy.Resolve(previous, true, previous.Location, previous.User, "new-password", previous.EpgLocation);
        Assert.NotNull(rotated);
        Assert.Empty(rotated.EpgLocation);

        var changedMode = SourcePolicy.Resolve(previous, false, "other.m3u", previous.User, previous.Password, previous.EpgLocation);
        Assert.Equal(new SourceConfig("other.m3u", "", ""), changedMode);

        var m3u = new SourceConfig("previous.m3u", "", "", previous.EpgLocation);
        Assert.Equal(new SourceConfig("other.m3u", "", ""), SourcePolicy.Resolve(m3u, false, "other.m3u", "", "", m3u.EpgLocation));
        Assert.Equal(new SourceConfig("other.m3u", "", "", newGuide), SourcePolicy.Resolve(m3u, false, "other.m3u", "", "", newGuide));
    }

    [Fact]
    public void ReplacingAndForgettingRememberedSourceLeavesNoOldFile()
    {
        var directory = Directory.CreateTempSubdirectory("reyvu-source-policy-");
        try
        {
            var path = Path.Combine(directory.FullName, "source.dat");
            byte[] previous = [1, 2, 3];
            byte[] replacement = [4, 5, 6];

            SourcePolicy.UpdateRememberedFile(path, previous);
            Assert.Equal(previous, File.ReadAllBytes(path));
            SourcePolicy.UpdateRememberedFile(path, replacement);
            Assert.Equal(replacement, File.ReadAllBytes(path));
            Assert.Equal(path, Assert.Single(directory.GetFiles()).FullName);

            SourcePolicy.UpdateRememberedFile(path, null);
            SourcePolicy.UpdateRememberedFile(path, null);
            Assert.Empty(directory.GetFileSystemInfos());
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static async Task<List<string>> ServeCatalogAsync(TcpListener listener, CancellationToken ct)
    {
        var requests = new List<string>();
        for (int i = 0; i < 6; i++)
        {
            using var client = await listener.AcceptTcpClientAsync(ct);
            using var stream = client.GetStream();
            using var reader = new StreamReader(stream);
            var request = await reader.ReadLineAsync(ct) ?? "";
            requests.Add(request);
            while (!string.IsNullOrEmpty(await reader.ReadLineAsync(ct))) { }

            var body = request.Contains("action=get_live_streams", StringComparison.Ordinal)
                ? """[{"name":"Local channel","stream_id":1}]"""
                : "[]";
            var response = $"HTTP/1.1 200 OK\r\nConnection: close\r\nContent-Type: application/json\r\nContent-Length: {body.Length}\r\n\r\n{body}";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(response), ct);
        }
        return requests;
    }
}
