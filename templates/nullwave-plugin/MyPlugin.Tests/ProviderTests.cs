using System.Net;
using NullWave.Plugins.Contracts;
using NullWave.Plugins.Testing;
using Xunit;

namespace MyPlugin.Tests;

public class ProviderTests
{
    private static async Task<(Provider Plugin, StubHandler Stub)> Started(string body, HttpStatusCode status = HttpStatusCode.OK)
    {
        var stub = new StubHandler(_ => new HttpResponseMessage(status) { Content = new StringContent(body) });
        var plugin = new Provider { IsEnabled = true };
        await plugin.InitializeAsync(new FakePluginHost(http: stub));
        return (plugin, stub);
    }

    [Fact]
    public async Task Returns_the_lines_the_server_sent()
    {
        var (plugin, stub) = await Started("first\nsecond");

        var lyrics = await plugin.GetLyricsAsync(new TrackInfo("Song & Co", "Band"));

        Assert.Equal(["first", "second"], lyrics!.Lines.Select(l => l.Text));
        Assert.Contains("title=Song%20%26%20Co", stub.Requests.Single().Query);
    }

    [Fact]
    public async Task Returns_nothing_when_the_server_fails()
    {
        var (plugin, _) = await Started("", HttpStatusCode.InternalServerError);

        Assert.Null(await plugin.GetLyricsAsync(new TrackInfo("Song", "Band")));
    }
}
