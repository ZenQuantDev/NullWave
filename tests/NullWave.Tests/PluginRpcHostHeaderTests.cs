using System.Text.Json;
using NullWave.Services.Plugins.Store;

namespace NullWave.Tests;

public class PluginRpcHostHeaderTests
{
    private sealed class Capture : HttpMessageHandler
    {
        public HttpRequestMessage? Seen;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Seen = request;
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new ByteArrayContent([]) });
        }
    }

    [Fact]
    public async Task A_plugin_cannot_send_its_own_Host_header()
    {
        var capture = new Capture();
        using var http = new HttpClient(capture);
        var args = JsonSerializer.SerializeToElement(new
        {
            method = "GET", url = "https://allowed.example/x", body = "",
            headers = new[] { new[] { "Host", "other.example" }, new[] { "X-Test", "kept" } },
        });

        await ChildCalls.AppSide.HttpAsync(http, new PluginPipe(Stream.Null, Stream.Null), 1, args, default);

        Assert.Null(capture.Seen!.Headers.Host);
        Assert.Equal("kept", capture.Seen.Headers.GetValues("X-Test").Single());
    }
}
