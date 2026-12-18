using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;
using NullWave.Services;
using NullWave.Services.Plugins;
using NullWave.Services.Security;
using Xunit;

namespace NullWave.Tests;

// Step 3 host API: settings, HTTP rules, library permission, temp downloads, playback events.
[Collection("Database")] // PreferencesService writes prefs.json in the shared data dir
public sealed class PluginHostApiTests : IDisposable
{
    private readonly PreferencesService _prefs = new();
    private readonly string _keyFile = Path.Combine(Path.GetTempPath(), $"nw-host-api-{Guid.NewGuid():N}.enc");

    public PluginHostApiTests() => _prefs.ResetToDefaults();

    public void Dispose()
    {
        _prefs.ResetToDefaults();
        File.Delete(_keyFile);
    }

    private static PluginManifest Manifest(string id = "test.plugin", bool network = true, bool readLibrary = false,
        params PluginSettingField[] settings) =>
        new(id, "Test", "Me", "1.0.0", "d", new[] { ProviderKind.Metadata }, false, PluginAvailability.Installed)
        {
            Permissions = new PluginPermissions { Network = network, ReadLibrary = readLibrary, AllowedDomains = new[] { "example.com" } },
            Settings = settings
        };

    // Records the last request and answers with a fixed body; like the real pool, unusable once disposed.
    private sealed class FakeServer(byte[] body) : HttpMessageHandler
    {
        public HttpRequestMessage? Last;
        private bool _disposed;
        protected override void Dispose(bool disposing) => _disposed = true;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            Last = request;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) });
        }
    }

    // Redirects "/go?to=<url>" to <url>; anything else is answered with 200.
    private sealed class RedirectingServer : HttpMessageHandler
    {
        public readonly System.Collections.Generic.List<Uri> Seen = new();
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var uri = request.RequestUri!;
            Seen.Add(uri);
            if (uri.AbsolutePath != "/go") return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
            var redirect = new HttpResponseMessage(HttpStatusCode.Redirect);
            redirect.Headers.Location = new Uri(Uri.UnescapeDataString(uri.Query["?to=".Length..]));
            return Task.FromResult(redirect);
        }
    }

    [Fact]
    public async Task A_redirect_is_followed_only_to_an_allowed_host()
    {
        var server = new RedirectingServer();
        var http = Host(Manifest(), server).Http;

        using var ok = await http.GetAsync("https://example.com/go?to=https://api.example.com/done");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);

        await Assert.ThrowsAsync<HttpRequestException>(() => http.GetAsync("https://example.com/go?to=https://evil.net/steal"));
        Assert.DoesNotContain(server.Seen, u => u.Host == "evil.net");
    }

    private PluginHost Host(PluginManifest manifest, HttpMessageHandler? server = null) =>
        new(_prefs, new KeyStoreService(_keyFile), manifest, httpInner: server);

    [Fact]
    public void Settings_fall_back_to_the_declared_default_and_store_numbers_invariantly()
    {
        var host = Host(Manifest(settings: new PluginSettingField("volume", PluginSettingKind.Number, "Volume")
            { Default = "0.5", Min = 0, Max = 1 }));

        Assert.Equal(0.5, host.GetSetting<double>("volume"));
        Assert.True(host.SetSetting("volume", 7.25)); // above Max: clamped, not refused
        Assert.Equal(1.0, host.GetSetting<double>("volume"));
        Assert.Equal("1", _prefs.Current.PluginConfigs.Single(c => c.Name == "test.plugin").Settings["volume"]);
    }

    [Fact]
    public void A_value_outside_the_declaration_is_refused()
    {
        var host = Host(Manifest(settings: new[]
        {
            new PluginSettingField("mode", PluginSettingKind.Select, "Mode") { Options = new[] { "fast", "slow" } },
            new PluginSettingField("server", PluginSettingKind.Url, "Server")
        }));

        Assert.False(host.SetSetting("mode", "turbo"));
        Assert.True(host.SetSetting("mode", "SLOW"));
        Assert.Equal("slow", host.GetSetting<string>("mode"));
        Assert.False(host.SetSetting("server", "file:///etc/passwd"));
        Assert.Null(host.GetSetting<string>("server"));
    }

    [Fact]
    public void Secret_settings_go_to_the_key_store_not_preferences_and_raise_the_change()
    {
        var host = Host(Manifest(settings: new PluginSettingField("token", PluginSettingKind.Secret, "Token")));
        string? changed = null;
        host.SettingChanged += key => changed = key;

        Assert.True(host.SetSetting("token", "s3cret"));

        Assert.Equal("token", changed);
        Assert.Equal("s3cret", host.GetSetting<string>("token"));
        Assert.DoesNotContain(_prefs.Current.PluginConfigs, c => c.Settings.ContainsValue("s3cret"));
    }

    [Fact]
    public void Storing_a_setting_does_not_switch_on_a_plugin_its_old_flag_turned_off()
    {
        _prefs.Update(p => p.EnableOllama = false);
        var host = Host(Manifest("ollama", settings: new PluginSettingField("address", PluginSettingKind.Url, "Address")));

        host.SetSetting("address", "http://10.0.0.2:11434");

        Assert.False(PluginEnabledState.Resolve(_prefs.Current, "ollama"));
    }

    [Theory]
    [InlineData("https://example.com/a", true)]
    [InlineData("https://api.example.com/a", true)]
    [InlineData("https://notexample.com/a", false)]
    [InlineData("https://example.com.evil.net/a", false)]
    [InlineData("ftp://example.com/a", false)]
    public void Only_declared_domains_and_their_subdomains_are_allowed(string url, bool allowed) =>
        Assert.Equal(allowed, PluginHttpHandler.IsAllowed(Manifest(), new Uri(url)));

    [Fact]
    public async Task Http_refuses_other_hosts_and_plugins_without_network_and_sends_a_user_agent()
    {
        var server = new FakeServer("ok"u8.ToArray());

        await Assert.ThrowsAsync<HttpRequestException>(() => Host(Manifest(), server).Http.GetAsync("https://other.org/"));
        await Assert.ThrowsAsync<HttpRequestException>(() => Host(Manifest(network: false), server).Http.GetAsync("https://example.com/"));
        Assert.Null(server.Last);

        using var response = await Host(Manifest(), server).Http.GetAsync("https://api.example.com/x");
        Assert.Contains("(test.plugin; +https://github.com/ZenQuantDev/NullWave)", server.Last!.Headers.UserAgent.ToString());
    }

    // 503 + "Retry-After: 0" for the first `refusals` requests, then 200.
    private sealed class BusyServer(int refusals) : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (++Calls > refusals) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
            var busy = new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            busy.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.Zero);
            return Task.FromResult(busy);
        }
    }

    [Fact]
    public async Task A_brief_rate_limit_answer_is_retried_so_the_lookup_still_works()
    {
        var server = new BusyServer(refusals: 2);
        using var response = await Host(Manifest("plugin.busy"), server).Http.GetAsync("https://example.com/x");

        Assert.True(response.IsSuccessStatusCode);
        Assert.Equal(3, server.Calls);
    }

    [Fact]
    public async Task A_host_that_keeps_refusing_is_given_up_on_after_a_few_tries()
    {
        var server = new BusyServer(refusals: 99);
        await Assert.ThrowsAsync<RequestsPausedException>(() => Host(Manifest("plugin.down"), server).Http.GetAsync("https://example.com/x"));

        Assert.Equal(3, server.Calls); // the first try and two repeats, not a hammering loop
        NullWave.Helpers.CircuitBreakerRegistry.ResetAll();
    }

    [Fact]
    public async Task One_plugin_disposing_its_client_does_not_break_the_others()
    {
        var shared = new FakeServer("ok"u8.ToArray());
        Host(Manifest("plugin.a"), shared).Http.Dispose();

        using var response = await Host(Manifest("plugin.b"), shared).Http.GetAsync("https://example.com/");
        Assert.True(response.IsSuccessStatusCode);
    }

    [Fact]
    public void Library_needs_the_readLibrary_permission()
    {
        Assert.Empty(Host(Manifest(readLibrary: false)).GetLibraryTracks());
    }

    [Fact]
    public async Task DownloadToTemp_writes_the_file_and_refuses_other_hosts()
    {
        var host = Host(Manifest(), new FakeServer("file body"u8.ToArray()));

        var path = await host.DownloadToTempAsync("https://example.com/file.lrc");
        try { Assert.Equal("file body", await File.ReadAllTextAsync(path)); }
        finally { File.Delete(path); }

        await Assert.ThrowsAsync<HttpRequestException>(() => host.DownloadToTempAsync("https://other.org/x"));
    }

    [Fact]
    public void Settings_panel_keeps_a_secret_left_blank_and_snaps_back_a_refused_value()
    {
        var host = Host(Manifest(settings: new[]
        {
            new PluginSettingField("token", PluginSettingKind.Secret, "Token"),
            new PluginSettingField("server", PluginSettingKind.Url, "Server") { Default = "https://a.example.com" }
        }));
        var token = new NullWave.ViewModels.Settings.PluginSettingViewModel(host.Manifest.Settings[0], host);
        var server = new NullWave.ViewModels.Settings.PluginSettingViewModel(host.Manifest.Settings[1], host);

        token.Text = "s3cret";
        token.Text = ""; // the box is always blank for a stored secret: blank means "unchanged"
        Assert.Equal("s3cret", host.GetSetting<string>("token"));
        Assert.NotNull(token.Placeholder);

        server.Text = "https://b.example.com";
        server.Text = "ftp://nope";
        Assert.Equal("https://b.example.com", server.Text);
        Assert.Equal("https://b.example.com", host.GetSetting<string>("server"));
    }

    [Fact]
    public async Task A_failing_event_handler_does_not_stop_the_others()
    {
        var reached = false;
        Action<TrackInfo> handlers = _ => throw new InvalidOperationException("plugin bug");
        handlers += _ => reached = true;

        await PlaybackEventHub.Raise(handlers, new TrackInfo("t", "a"), "TrackStarted");

        Assert.True(reached);
    }
}
