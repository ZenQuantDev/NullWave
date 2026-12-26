using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using NullWave.Services;
using NullWave.Services.Plugins;
using NullWave.Services.Plugins.Store;
using NullWave.Services.Security;
using NullWave.StoreSign;
using Xunit;

namespace NullWave.Tests;

/// <summary>Store plugins of every kind in their own process: what they get from the app, what they may store, and how long they live.</summary>
public sealed class StoreProviderKindsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "nw-kinds-" + Guid.NewGuid().ToString("N"));
    private readonly PreferencesService _prefs;
    private readonly KeyStoreService _keys;
    private OutOfProcessProvider? _provider;

    public StoreProviderKindsTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "data"));
        _prefs = new PreferencesService(Path.Combine(_root, "data", "prefs.json"));
        _keys = new KeyStoreService(Path.Combine(_root, "data", "keys.enc"));
    }

    public void Dispose()
    {
        _provider?.ShutdownAsync().GetAwaiter().GetResult();
        for (var attempt = 0; attempt < 20; attempt++)
        {
            try { Directory.Delete(_root, recursive: true); return; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Thread.Sleep(100); }
        }
    }

    private string Folder(string root, string id, string type, string kinds, string version = "1.0.0", string permissions = "", string settings = "", bool marker = true)
    {
        var dir = Path.Combine(_root, root, id);
        Directory.CreateDirectory(dir);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "TestRadioPlugin.dll"), Path.Combine(dir, "TestRadioPlugin.dll"), overwrite: true);
        File.WriteAllText(Path.Combine(dir, "plugin.json"), $$"""
            { "id": "{{id}}", "name": "Test", "version": "{{version}}", "author": "t", "description": "d", "kinds": [{{kinds}}],
              "entryPoint": "TestRadioPlugin.{{type}}, TestRadioPlugin",
              "permissions": { "network": true, "allowedDomains": ["example.com"] {{permissions}} }, "settings": [{{settings}}] }
            """);
        if (marker) File.WriteAllText(Path.Combine(dir, PluginStore.Marker), "x");
        return dir;
    }

    private async Task<T> StartAsync<T>(string dir, Func<StorePlugin, StorePlugin>? limits = null) where T : class
    {
        var manifest = PluginTrust.ReadManifest(dir, out var error)!;
        Assert.Null(error);
        var plugin = new StorePlugin(manifest, dir) { CallTimeout = TimeSpan.FromSeconds(30) };
        _provider = OutOfProcessProvider.Create(limits?.Invoke(plugin) ?? plugin)!;
        Assert.True(await _provider.InitializeAsync(new PluginHost(_prefs, _keys, manifest)));
        Assert.Equal(manifest.Kinds.Order(), ProviderRegistry.KindsOf(_provider).Order());
        return Assert.IsAssignableFrom<T>(_provider);
    }

    private const string LastFmKeys = """, "accessApiKeys": true, "apiKeys": ["LastFm:Username"]""";
    private const string Token = """{ "key": "token", "kind": "Secret", "label": "Token" }""";
    private const string Address = """{ "key": "address", "kind": "Text", "label": "Address", "allowsHost": true }""";

    [Fact]
    public async Task An_account_plugin_gets_its_own_keys_saves_its_login_and_stays_in_step_with_the_app()
    {
        _keys.SaveKey("Plugin:lastfm:token", "t0ken");
        _keys.SaveKey("NotDeclared", "someone else's");
        var dir = Folder("plugins", "lastfm", "TestAccount", "\"Metadata\", \"Scrobble\"", permissions: LastFmKeys, settings: Token);
        var metadata = await StartAsync<IMetadataProvider>(dir);
        var account = (IScrobbleProvider)metadata;

        Assert.Equal(MetadataCapabilities.TrackInfo | MetadataCapabilities.Tags, metadata.Capabilities);
        Assert.False(account.IsConnected);
        var info = (await metadata.GetTrackInfoAsync("Song", "Band"))!;
        Assert.Equal(("Song", 5L, "t0ken"), (info.Title, info.Listeners, info.Summary));   // its own secret; the undeclared key stays away
        Assert.Equal(["rock"], info.Tags);
        Assert.Equal(TimeSpan.FromSeconds(213), info.Duration);
        Assert.Null(info.AlbumArtUrl);   // a cover must be a web address
        Assert.Null(await metadata.GetArtistInfoAsync("Band"));

        var start = (await account.BeginConnectAsync())!;
        Assert.Equal("ann-s1", (await account.CompleteConnectAsync(start.State)).AccountName);
        Assert.Equal((true, "ann-s1"), (account.IsConnected, account.AccountName));
        Assert.Equal("ann-s1", _keys.GetKey("LastFm:Username"));   // the name the plugin used inside the app: nobody has to log in again
        Assert.True(await account.ScrobbleAsync(new TrackInfo("a", "b", null, TimeSpan.FromSeconds(90)), DateTime.UtcNow));

        await account.DisconnectAsync();
        Assert.False(account.IsConnected);
        Assert.Null(_keys.GetKey("LastFm:Username"));
        Assert.Null(_keys.GetKey("Plugin:lastfm:token"));
        Assert.Equal("starts 1", (await metadata.GetTrackInfoAsync("Song", "Band"))!.Album);   // saving did not start it again
    }

    [Fact]
    public async Task Releases_come_cleaned_and_a_plugin_that_does_not_know_them_gives_no_answer()
    {
        var plugin = await StartAsync<IMetadataProvider>(Folder("plugins", "testreleases", "TestReleases", "\"Metadata\""));
        Assert.True(plugin.Capabilities.HasFlag(MetadataCapabilities.Releases));
        Assert.Equal([("1", "Band", "3")], (await plugin.FindArtistsAsync("Band", 3))!.Select(a => (a.Id, a.Name, a.About)));
        var release = Assert.Single((await plugin.GetReleasesAsync("1", new(2027, 2, 3)))!);
        Assert.Equal(("r1", "Song", new DateOnly(2027, 2, 3), "single", null), (release.Id, release.Title, release.Date, release.Kind, release.CoverUrl));
        Assert.Equal(100, (await plugin.GetReleasesAsync("many", new(2027, 2, 3)))!.Count);
        await _provider!.ShutdownAsync();

        var old = await StartAsync<IMetadataProvider>(Folder("plugins", "lastfm", "TestAccount", "\"Metadata\", \"Scrobble\"", permissions: LastFmKeys));
        Assert.Null(await old.FindArtistsAsync("Band", 3));
        Assert.Null(await old.GetReleasesAsync("1", new(2027, 2, 3)));
    }

    [Fact]
    public async Task A_model_may_take_longer_than_a_normal_call_reports_progress_and_can_be_stopped()
    {
        var mood = await StartAsync<IMoodProvider>(Folder("plugins", "testmood", "TestMood", "\"Mood\"", settings: Address),
            p => p with { CallTimeout = TimeSpan.FromSeconds(2) });

        Assert.Equal("m 77", await mood.GenerateAsync(new ModelRequest("m", "slow") { MaxTokens = 77 }));   // 3 s, over the limit for other calls

        var seen = new List<double>();
        Assert.True(await mood.PullModelAsync("m", new Collect(seen)));
        Assert.Equal([0.25, 0.5, 0.75, 1], seen);

        using var stop = new CancellationTokenSource(200);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => mood.GenerateAsync(new ModelRequest("m", "forever"), stop.Token));
        for (var i = 0; i < 40 && (await mood.ListModelsAsync())[0] != "stopped"; i++) await Task.Delay(50);
        Assert.Equal("stopped", (await mood.ListModelsAsync())[0]);   // the plugin itself was told, and its process lives on

        // One that does not react to that is ended, so it does not keep the processor busy.
        using var again = new CancellationTokenSource(200);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => mood.GenerateAsync(new ModelRequest("m", "deaf"), again.Token));
        for (var i = 0; i < 100 && _provider!.IsRunning; i++) await Task.Delay(50);
        Assert.False(_provider!.IsRunning);
    }

    private sealed class Collect(List<double> seen) : IProgress<double> { public void Report(double value) => seen.Add(value); }

    [Fact]
    public async Task The_server_the_user_typed_is_reachable_and_the_plugin_cannot_type_another()
    {
        var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        _ = Task.Run(async () =>
        {
            while (true)
            {
                using var client = await listener.AcceptTcpClientAsync();
                var stream = client.GetStream();
                _ = await stream.ReadAsync(new byte[4096]);
                await stream.WriteAsync("HTTP/1.1 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\nok"u8.ToArray());
            }
        });
        var dir = Folder("plugins", "testmood", "TestMood", "\"Mood\"", settings: Address);
        var host = new PluginHost(_prefs, _keys, PluginTrust.ReadManifest(dir, out _)!);
        host.SetSetting("address", $"http://127.0.0.1:{port}/");
        try
        {
            var mood = await StartAsync<IMoodProvider>(dir);
            Assert.True(await mood.PingAsync());   // 127.0.0.1 is not in this plugin's allowedDomains

            await mood.UnloadModelAsync("m");
            Assert.Equal("refused", (await mood.ListModelsAsync())[0]);
            Assert.Equal($"http://127.0.0.1:{port}/", host.GetSetting<string>("address"));

            host.SetSetting("address", "");
            await Assert.ThrowsAsync<System.Net.Http.HttpRequestException>(() => mood.PingAsync());   // no longer typed, no longer allowed
        }
        finally { listener.Stop(); }
    }

    [Fact]
    public async Task A_process_with_nothing_to_do_ends_and_the_next_call_starts_a_new_one()
    {
        var weather = await StartAsync<IWeatherProvider>(Folder("plugins", "testweather", "TestWeather", "\"Weather\""),
            p => p with { IdleLimit = TimeSpan.FromMilliseconds(600) });
        for (var i = 0; i < 100 && _provider!.IsRunning; i++) await Task.Delay(50);
        Assert.False(_provider!.IsRunning);
        Assert.Equal(PluginState.Available, _provider.State);   // resting is not a problem to show
        Assert.Equal(3.5, (await weather.GetCurrentWeatherAsync(1.5, 2))!.TemperatureC);
    }

    [Fact]
    public async Task Lyrics_links_and_tips_cross_the_process_border()
    {
        var lyrics = await StartAsync<ILyricsProvider>(Folder("plugins", "testlyrics", "TestLyrics", "\"Lyrics\""));
        var line = Assert.Single((await lyrics.GetLyricsAsync(new TrackInfo("Tune", "x")))!.Lines);
        Assert.Equal((TimeSpan.FromMilliseconds(1500), "Tune"), (line.Time, line.Text));
        await _provider!.ShutdownAsync();

        var import = await StartAsync<IPlaylistImportProvider>(Folder("plugins", "testimport", "TestImport", "\"PlaylistImport\""));
        Assert.False(import.CanImport("https://other.example/list"));
        Assert.True(import.CanImport("https://example.com/list"));
        Assert.Equal(["https://example.com/a", null], (await import.ImportAsync("https://example.com/list"))!.Tracks.Select(t => t.Url));
        Assert.Null(await import.ImportAsync("https://example.com/song"));   // its own site, but not a list
        await _provider!.ShutdownAsync();

        var tips = await StartAsync<IDiscoveryProvider>(Folder("plugins", "testdiscovery", "TestDiscovery", "\"Discovery\""));
        Assert.Equal("after b", Assert.Single(await tips.GetRecommendationsAsync([new("a", "1"), new("b", "2")], 5)).Title);
    }

    [Fact]
    public async Task A_plugin_that_does_not_provide_what_its_manifest_says_does_not_start()
    {
        var dir = Folder("plugins", "testweather", "TestWeather", "\"Lyrics\"");
        var manifest = PluginTrust.ReadManifest(dir, out _)!;
        _provider = OutOfProcessProvider.Create(new StorePlugin(manifest, dir))!;
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => _provider.InitializeAsync(new PluginHost(_prefs, _keys, manifest)));
        Assert.Contains("Lyrics", error.Message);
        Assert.Equal(PluginState.Error, _provider.State);
    }

    [Fact]
    public void A_plugin_process_gets_a_short_list_of_environment_variables()
    {
        Environment.SetEnvironmentVariable("SOME_SERVICE_TOKEN", "secret");
        try
        {
            var environment = ChildLauncher.ChildEnvironment(new Dictionary<string, string> { ["OLLAMA_HOST"] = "10.0.0.2" });
            Assert.DoesNotContain("SOME_SERVICE_TOKEN", environment.Keys);
            Assert.DoesNotContain(environment.Keys, k => k.StartsWith("NULLWAVE_"));
            Assert.Contains("PATH", environment.Keys, StringComparer.OrdinalIgnoreCase);
            Assert.Equal("10.0.0.2", environment["OLLAMA_HOST"]);
        }
        finally { Environment.SetEnvironmentVariable("SOME_SERVICE_TOKEN", null); }
    }

    [Theory]
    [InlineData("192.168.1.5:11434", "192.168.1.5")]
    [InlineData(" http://ai.lan/x ", "ai.lan")]
    [InlineData("", null)]
    [InlineData("::", null)]
    public void The_host_of_a_typed_address_is_found(string typed, string? host) => Assert.Equal(host, PluginHttpHandler.HostOf(typed));

    [Fact]
    public void The_signing_tool_and_the_app_allow_the_same_kinds()
    {
        var all = Enum.GetValues<ProviderKind>();
        var app = all.Select(k => new[] { k }).Concat(all.SelectMany(a => all.Where(b => b > a).Select(b => new[] { a, b })))
            .Where(OutOfProcessProvider.Supports).Select(kinds => string.Join("+", kinds.Select(k => k.ToString()).Order(StringComparer.Ordinal)));
        Assert.Equal(StoreVerify.SupportedKinds.Order(StringComparer.Ordinal), app.Order(StringComparer.Ordinal));
    }

    // --- A built-in plugin that also comes from the store ---

    private PluginDiscovery Discovery() => new([Path.Combine(_root, "plugins"), Path.Combine(_root, "bundled")], TimeSpan.FromSeconds(30))
    {
        BuiltInRoot = Path.Combine(_root, "bundled"),
    };

    private async Task<(PluginManifest Manifest, IPlugin Plugin)> Loaded(PluginDiscovery discovery, bool approved = true)
    {
        var found = Assert.Single(await discovery.DiscoverAndLoadAsync(m => new PluginHost(_prefs, _keys, m),
            isTrusted: (_, dir) => approved || dir.Contains("bundled")));
        _provider = found.Plugin as OutOfProcessProvider;
        return found;
    }

    [Fact]
    public async Task A_newer_store_copy_of_a_built_in_plugin_is_used_and_an_older_or_changed_one_is_not()
    {
        const string kinds = "\"Metadata\", \"Scrobble\"";
        Folder("bundled", "lastfm", "TestAccount", kinds, version: "1.1.0", permissions: LastFmKeys, marker: false);
        Folder("plugins", "lastfm", "TestAccount", kinds, version: "1.2.0", permissions: LastFmKeys);
        var newer = await Loaded(Discovery());
        Assert.Equal("1.2.0", newer.Manifest.Version);
        Assert.IsType<StoreMetadataScrobbleProvider>(newer.Plugin);
        await newer.Plugin.ShutdownAsync();

        // Changed since the install: the copy in NullWave runs, and nobody is asked to approve the other one.
        var discovery = Discovery();
        Assert.Equal("1.1.0", (await Loaded(discovery, approved: false)).Manifest.Version);
        Assert.Equal("StoreChanged", Assert.Single(discovery.Failures).Reason);
        Assert.Empty(discovery.NeedsApproval);

        // An app update brought the same or a newer one.
        Folder("plugins", "lastfm", "TestAccount", kinds, version: "1.1.0", permissions: LastFmKeys);
        Assert.IsNotType<StoreMetadataScrobbleProvider>((await Loaded(Discovery())).Plugin);

        // Without the store's marker the name stays refused, approved or not.
        var byHand = Folder("plugins", "lastfm", "TestAccount", kinds, version: "9.0.0", permissions: LastFmKeys);
        File.Delete(Path.Combine(byHand, PluginStore.Marker));
        discovery = Discovery();
        Assert.Equal("1.1.0", (await Loaded(discovery)).Manifest.Version);
        Assert.Equal("BuiltInName", Assert.Single(discovery.Failures).Reason);
    }

    [Fact]
    public async Task A_store_copy_that_cannot_start_leaves_the_built_in_one_working()
    {
        Folder("bundled", "openmeteo", "TestWeather", "\"Weather\"", version: "1.0.0", marker: false);
        Folder("plugins", "openmeteo", "NoSuchClass", "\"Weather\"", version: "2.0.0");
        Assert.Equal("1.0.0", (await Loaded(Discovery())).Manifest.Version);
    }

    [Fact]
    public async Task The_store_installs_a_built_in_plugin_only_when_it_is_newer_and_only_such_a_plugin_may_ask_for_keys()
    {
        var (privateKey, publicKey) = StoreSignature.GenerateKeyPair();
        var store = new PluginStore(Path.Combine(_root, "plugins"), Path.Combine(_root, "bundled"), publicKey);
        Folder("bundled", "lastfm", "TestAccount", "\"Metadata\"", version: "1.1.0", permissions: LastFmKeys, marker: false);

        (StoreEntry Entry, byte[] Package) Pack(string id, string version)
        {
            var dir = Folder("source", id, "TestAccount", "\"Metadata\", \"Scrobble\"", version, LastFmKeys, marker: false);
            var stream = new MemoryStream();
            System.IO.Compression.ZipFile.CreateFromDirectory(dir, stream);
            var hash = SHA256.HashData(stream.ToArray());
            return (new StoreEntry(id, "Test", "t", version, "d", [ProviderKind.Metadata, ProviderKind.Scrobble], "https://example.com/p.zip",
                Convert.ToHexString(hash), StoreSignature.Sign(hash, privateKey)) { AllowedDomains = ["example.com"] }, stream.ToArray());
        }
        async Task<string> Refused((StoreEntry Entry, byte[] Package) p) =>
            (await Assert.ThrowsAsync<StoreException>(() => store.InstallAsync(p.Entry, p.Package, _ => Task.FromResult(true)))).Message;

        Assert.Contains("already has", await Refused(Pack("lastfm", "1.1.0")));
        Assert.Contains("ships with NullWave", await Refused(Pack("yt-dlp", "99.0.0")));
        Assert.Contains("network access", await Refused(Pack("stranger", "1.0.0")));

        var asked = "";
        var newer = Pack("lastfm", "1.2.0");
        Assert.NotNull(await store.InstallAsync(newer.Entry, newer.Package, m =>
        {
            asked = PluginTrust.DescribePermissions(m, k => k, fromStore: true);
            return Task.FromResult(true);
        }));
        Assert.Contains("Plugin_Trust_ApiKeys", asked);
        Assert.Equal("1.2.0", store.InstalledVersions()["lastfm"]);
        Assert.Equal("1.1.0", store.BundledVersion("lastfm"));
    }
}
