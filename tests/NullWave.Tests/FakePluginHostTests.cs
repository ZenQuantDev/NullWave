using NullWave.Plugins.Contracts;
using NullWave.Plugins.Testing;
using Xunit;

namespace NullWave.Tests;

public class FakePluginHostTests
{
    [Fact]
    public void Settings_round_trip_and_raise_the_changed_event()
    {
        var host = new FakePluginHost();
        string? changed = null;
        host.SettingChanged += k => changed = k;

        Assert.True(host.SetSetting("volume", 7));

        Assert.Equal(7, host.GetSetting<int>("volume"));
        Assert.Equal("volume", changed);
        Assert.Null(host.GetSetting<string>("missing"));
    }

    [Fact]
    public async Task Http_is_answered_by_the_script_and_requests_are_recorded()
    {
        var stub = new StubHandler(_ => new HttpResponseMessage { Content = new StringContent("pong") });
        var host = new FakePluginHost(http: stub);

        Assert.Equal("pong", await host.Http.GetStringAsync("https://example.test/ping"));
        Assert.Equal("https://example.test/ping", stub.Requests.Single().ToString());
    }

    [Fact]
    public void Logs_toasts_events_and_links_are_recorded_and_non_http_links_ignored()
    {
        var host = new FakePluginHost();
        var seen = new List<string>();
        host.Events.TrackStarted += t => seen.Add(t.Title);

        host.Log(LogLevel.Warning, "careful");
        host.ShowToast("hi", "Success");
        host.OpenUrl("https://nullwave.test");
        host.OpenUrl("file:///c:/secret");
        host.Playback.RaiseStarted(new TrackInfo("Song", "Band"));

        Assert.Equal("careful", host.Logs.Single().Message);
        Assert.Equal(("hi", "Success"), host.Toasts.Single());
        Assert.Equal("https://nullwave.test", host.OpenedUrls.Single());
        Assert.Equal(["Song"], seen);
    }
}
