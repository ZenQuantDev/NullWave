using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using Xunit;

namespace NullWave.Tests;

public class UrlGuardTests
{
    [Theory]
    [InlineData("https://i.ytimg.com/vi/x/hq.jpg")]
    [InlineData("http://example.com/a.png")]
    [InlineData("https://8.8.8.8/a")]
    [InlineData("https://172.15.0.1/a")]   // just below 172.16/12
    [InlineData("https://172.32.0.1/a")]   // just above
    [InlineData("https://100.63.0.1/a")]   // just below carrier-grade NAT
    [InlineData("https://[2606:4700::1111]/a")]
    public void Public_addresses_pass(string url) => Assert.True(UrlGuard.IsPublicHttp(url));

    [Theory]
    [InlineData("http://localhost/a")]
    [InlineData("http://localhost./a")]
    [InlineData("http://LOCALHOST:8080/a")]
    [InlineData("http://printer.local/a")]
    [InlineData("http://127.0.0.1/a")]
    [InlineData("http://127.1/a")]
    [InlineData("http://0.0.0.0/a")]
    [InlineData("http://10.1.2.3/a")]
    [InlineData("http://172.16.0.1/a")]
    [InlineData("http://172.31.255.255/a")]
    [InlineData("http://192.168.0.1/a")]
    [InlineData("http://169.254.169.254/latest/meta-data")] // cloud metadata
    [InlineData("http://100.64.0.1/a")]
    [InlineData("http://[::1]/a")]
    [InlineData("http://[fe80::1]/a")]
    [InlineData("http://[fd00::1]/a")]
    [InlineData("http://[::ffff:192.168.1.1]/a")]
    [InlineData("file:///C:/Windows/win.ini")]
    [InlineData("ftp://example.com/a")]
    [InlineData("javascript:alert(1)")]
    [InlineData("not a url")]
    [InlineData("")]
    [InlineData(null)]
    public void Private_odd_or_non_http_addresses_are_refused(string? url) => Assert.False(UrlGuard.IsPublicHttp(url));

    [Fact]
    public async Task Each_redirect_hop_is_checked_before_it_is_requested()
    {
        var server = new Redirects(new() { ["https://a.example/x"] = "https://b.example/y", ["https://b.example/y"] = null });
        Assert.Equal(new byte[] { 1, 2, 3 }, await UrlGuard.GetPublicBytesAsync(new HttpClient(server), "https://a.example/x"));

        server = new Redirects(new() { ["https://a.example/x"] = "https://169.254.169.254/meta" });
        Assert.Null(await UrlGuard.GetPublicBytesAsync(new HttpClient(server), "https://a.example/x"));
        Assert.Equal(["https://a.example/x"], server.Requested);

        server = new Redirects(new() { ["https://a.example/x"] = "/x" }); // a loop
        Assert.Null(await UrlGuard.GetPublicBytesAsync(new HttpClient(server), "https://a.example/x"));
        Assert.Equal(6, server.Requested.Count);
    }

    [Theory]
    [InlineData("audio/aac", null, "icy-name", true)]      // a station says who it is
    [InlineData("audio/mpeg", null, null, true)]           // sound without an end
    [InlineData("audio/mpeg", 5_000_000L, null, false)]    // a song file
    [InlineData("text/html", null, null, false)]           // a web page
    public async Task A_running_stream_is_told_from_a_file(string type, long? length, string? header, bool live)
    {
        var http = new HttpClient(new Answer(() =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new System.IO.MemoryStream()) };
            response.Content.Headers.ContentType = new(type);
            response.Content.Headers.ContentLength = length;
            if (header != null) response.Headers.Add(header, "KEXP");
            return response;
        }));
        Assert.Equal(live, await UrlGuard.IsLiveStreamAsync(http, "https://a.example/kexp160.aac"));
        Assert.False(await UrlGuard.IsLiveStreamAsync(http, "http://192.168.0.5/live"));
    }

    [Fact]
    public async Task A_server_that_cannot_be_reached_is_no_stream() =>
        Assert.False(await UrlGuard.IsLiveStreamAsync(new HttpClient(new Answer(() => throw new HttpRequestException())), "https://a.example/x.aac"));

    private sealed class Answer(Func<HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => Task.Run(answer, ct);
    }

    private sealed class Redirects(Dictionary<string, string?> map) : HttpMessageHandler
    {
        public List<string> Requested { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var url = request.RequestUri!.AbsoluteUri;
            Requested.Add(url);
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3]) };
            if (map[url] is { } to)
            {
                response.StatusCode = HttpStatusCode.Found;
                response.Headers.Location = new Uri(to, UriKind.RelativeOrAbsolute);
            }
            return Task.FromResult(response);
        }
    }
}
