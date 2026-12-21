using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;
using NullWave.Plugins.Testing;
using NullWave.Store.LautFm;
using Xunit;

namespace NullWave.Tests;

public sealed class LautFmStorePluginTests
{
    private static string Station(string name, string display, string stream = "https://{0}.stream.laut.fm/{0}") =>
        JsonSerializer.Serialize(new
        {
            name, display_name = display, stream_url = string.Format(stream, name),
            genres = new[] { "Jazz", "Swing", "Blues", "Soul" },
            images = new { station_120x120 = "https://assets.laut.fm/x?t=_120x120" },
        });

    private static readonly string SearchJson = $$"""
        {"total":2,"results":[
          {"categories":[["name","jazz"]],"items":[{"station":{{Station("jazz", "Jazz")}}},{"station":{{Station("smooth", "Smooth")}}}]},
          {"categories":[["genre","jazz"]],"items":[{"station":{{Station("jazz", "Jazz")}}},{"station":{{Station("plain", "Plain", "http://x/{0}")}}}]}
        ]}
        """;

    [Fact]
    public void Search_is_flattened_without_duplicates_or_http_streams()
    {
        var stations = LautFmPlugin.ParseSearch(SearchJson);
        Assert.Equal(["jazz", "smooth"], stations.Select(s => s.Id));
        Assert.Equal("https://jazz.stream.laut.fm/jazz", stations[0].StreamUrl);
        Assert.Equal("Jazz,Swing,Blues", stations[0].Genre); // at most three genres
        Assert.Empty(LautFmPlugin.ParseSearch("not json"));
    }

    [Theory]
    [InlineData("jazz", true)]
    [InlineData("1000_oldies-2", true)]
    [InlineData("../listeners", false)]
    [InlineData("Jazz", false)]
    [InlineData("a b", false)]
    [InlineData("", false)]
    public void Station_names_are_checked_before_they_go_into_a_url(string name, bool ok) =>
        Assert.Equal(ok, LautFmPlugin.IsValidName(name));

    [Fact]
    public async Task Top_uses_listener_counts_fetches_at_most_twenty_and_caches()
    {
        var counts = string.Join(",", Enumerable.Range(0, 30).Select(i => $"\"s{i}\":{i}"));
        var handler = new Router(url => url switch
        {
            LautFmPlugin.Api + "/listeners" => "{" + counts + ",\"Bad Name\":999}",
            var u when u.StartsWith(LautFmPlugin.Api + "/station/s") => Station(u[(u.LastIndexOf('/') + 1)..], "S"),
            _ => null,
        });
        var plugin = new LautFmPlugin();
        await plugin.InitializeAsync(new FakePluginHost(http: handler));

        var top = await plugin.GetTopStationsAsync(50);
        Assert.Equal(LautFmPlugin.MaxTopDetails, top.Count);
        Assert.Equal("s29", top[0].Id);
        Assert.Equal(29, top[0].ClickCount);
        var calls = handler.Calls;
        Assert.Equal(1 + LautFmPlugin.MaxTopDetails, calls);

        await plugin.GetTopStationsAsync(5);
        Assert.Equal("https://s29.stream.laut.fm/s29", await plugin.ResolveStreamUrlAsync("s29"));
        Assert.Equal(calls, handler.Calls); // all from cache
        Assert.Null(await plugin.GetStationAsync("../etc"));
        Assert.Equal(calls, handler.Calls); // invalid names never reach the network
    }

    [Fact]
    public async Task Search_escapes_the_query_and_offline_returns_nothing()
    {
        var handler = new Router(_ => SearchJson);
        var plugin = new LautFmPlugin();
        await plugin.InitializeAsync(new FakePluginHost(http: handler));
        Assert.Equal(2, (await plugin.SearchStationsAsync("rock & roll", 10)).Count);
        Assert.Equal(LautFmPlugin.Api + "/search/stations?query=rock%20%26%20roll&limit=10", handler.LastUrl);

        var host = new FakePluginHost(http: new Router(_ => null));
        var offline = new LautFmPlugin();
        await offline.InitializeAsync(host);
        Assert.Empty(await offline.SearchStationsAsync("jazz"));
        Assert.Empty(await offline.GetTopStationsAsync());
        Assert.Contains(host.Logs, l => l.Level == LogLevel.Warning);
    }

    /// <summary>Answers by URL; null means "offline" (throws like HttpClient does).</summary>
    // A Wi-Fi login page answers 200 with HTML; other wrong shapes must not end the call with an exception either.
    [Theory]
    [InlineData("<html>login</html>")]
    [InlineData("[1]")]
    [InlineData("""{"results":[1,{"items":[2]}],"s1":"many","s2":null}""")]
    public async Task Answers_that_are_not_what_the_api_promises_give_nothing(string body)
    {
        var plugin = new LautFmPlugin();
        await plugin.InitializeAsync(new FakePluginHost(http: new Router(_ => body)));
        Assert.Empty(await plugin.SearchStationsAsync("jazz"));
        Assert.Empty(await plugin.GetTopStationsAsync());
        Assert.Null(await plugin.GetStationAsync("jazz"));
    }

    [Fact]
    public async Task A_slow_connection_gets_the_stations_found_in_time_and_the_next_call_goes_on()
    {
        var handler = new Router(url => url.EndsWith("/listeners") ? """{"a":3,"b":2,"c":1}""" : Station(url[(url.LastIndexOf('/') + 1)..], "S"));
        var plugin = new LautFmPlugin { TopBudget = TimeSpan.Zero };
        await plugin.InitializeAsync(new FakePluginHost(http: handler));
        Assert.Equal("a", Assert.Single(await plugin.GetTopStationsAsync()).Id);
    }

    internal sealed class Router(Func<string, string?> answer) : HttpMessageHandler
    {
        public int Calls;
        public string? LastUrl;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            LastUrl = request.RequestUri!.OriginalString;
            var body = answer(LastUrl) ?? throw new HttpRequestException("offline");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }
}
