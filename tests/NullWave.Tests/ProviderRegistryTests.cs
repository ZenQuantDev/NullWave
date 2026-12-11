using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;
using NullWave.Services;
using NullWave.Services.Plugins;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")] // PreferencesService writes prefs.json in the shared data dir
public class ProviderRegistryTests
{
    private sealed class FakeDownloader(string id) : IDownloadProvider
    {
        public int Calls;
        public ProviderDescriptor Descriptor { get; } = new(id, ProviderKind.Download, id);
        public string Id => id;
        public string Name => id;
        public string Description => id;
        public PluginState State { get; set; } = PluginState.Available;
        public bool IsEnabled { get; set; } = true;
        public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default) => Task.FromResult(true);
        public Task ShutdownAsync(CancellationToken ct = default) => Task.CompletedTask;
        public bool SupportsUrl(string url) => true;
        public Task<DownloadResult> DownloadAsync(string url, DownloadOptions options, CancellationToken ct = default)
        {
            Calls++;
            return Task.FromResult(DownloadResult.Succeeded(url));
        }
    }

    private static async Task Route(ProviderRegistry registry) =>
        await registry.GetActive<IDownloadProvider>(ProviderKind.Download)!.DownloadAsync("u", new DownloadOptions());

    [Fact]
    public async Task Switching_the_active_provider_changes_which_one_gets_the_call()
    {
        var prefs = new PreferencesService();
        prefs.ResetToDefaults();
        var registry = new ProviderRegistry(prefs);
        var a = new FakeDownloader("fake-a");
        var b = new FakeDownloader("fake-b");
        registry.Register(a);
        registry.Register(b);

        await Route(registry);
        registry.SetActive(ProviderKind.Download, "fake-b");
        await Route(registry);

        Assert.Equal(1, a.Calls);
        Assert.Equal(1, b.Calls);

        // The choice is persisted: a fresh registry routes to b once b registers again.
        var reloaded = new ProviderRegistry(prefs);
        reloaded.Register(new FakeDownloader("fake-a"));
        reloaded.Register(new FakeDownloader("fake-b"));
        Assert.Equal("fake-b", reloaded.GetActive<IDownloadProvider>(ProviderKind.Download)!.Descriptor.Id);
        prefs.ResetToDefaults();
    }

    [Fact]
    public void A_switched_off_or_unavailable_provider_is_not_routed_to()
    {
        var prefs = new PreferencesService();
        prefs.ResetToDefaults();
        var registry = new ProviderRegistry(prefs);
        var only = new FakeDownloader("fake-only");
        registry.Register(only);

        only.IsEnabled = false;
        Assert.Null(registry.GetActive<IDownloadProvider>(ProviderKind.Download));

        only.IsEnabled = true;
        only.State = PluginState.Unavailable;
        Assert.Null(registry.GetActive<IDownloadProvider>(ProviderKind.Download));
        prefs.ResetToDefaults();
    }

    [Fact]
    public void A_switched_off_choice_falls_back_to_another_usable_provider_of_the_kind()
    {
        var prefs = new PreferencesService();
        prefs.ResetToDefaults();
        var registry = new ProviderRegistry(prefs);
        var chosen = new FakeDownloader("fake-chosen");
        var other = new FakeDownloader("fake-other");
        registry.Register(chosen);
        registry.Register(other);
        registry.SetActive(ProviderKind.Download, "fake-chosen");

        chosen.IsEnabled = false;
        Assert.Same(other, registry.GetActive<IDownloadProvider>(ProviderKind.Download));

        chosen.IsEnabled = true;
        Assert.Same(chosen, registry.GetActive<IDownloadProvider>(ProviderKind.Download));
        prefs.ResetToDefaults();
    }

    // One plugin, two kinds: metadata plus scrobbling, like the Last.fm plugin.
    private sealed class FakeMetadataScrobbler : IMetadataProvider, IScrobbleProvider
    {
        public ProviderDescriptor Descriptor { get; } = new("both", ProviderKind.Metadata, "Both");
        public string Id => "both";
        public string Name => "Both";
        public string Description => "both";
        public PluginState State { get; set; } = PluginState.Available;
        public bool IsEnabled { get; set; } = true;
        public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default) => Task.FromResult(true);
        public Task ShutdownAsync(CancellationToken ct = default) => Task.CompletedTask;
        public MetadataCapabilities Capabilities { get; set; } = MetadataCapabilities.TrackInfo;
        public Task<TrackMatch?> SearchTrackAsync(string title, string artist, CancellationToken ct = default) => Task.FromResult<TrackMatch?>(null);
        public Task<TrackDetails?> GetTrackInfoAsync(string title, string artist, CancellationToken ct = default) => Task.FromResult<TrackDetails?>(null);
        public Task<ArtistDetails?> GetArtistInfoAsync(string artist, CancellationToken ct = default) => Task.FromResult<ArtistDetails?>(null);
        public bool IsConnected => true;
        public string? AccountName => "me";
        public Task<ScrobbleConnectStart?> BeginConnectAsync(CancellationToken ct = default) => Task.FromResult<ScrobbleConnectStart?>(null);
        public Task<ScrobbleConnectResult> CompleteConnectAsync(string state, CancellationToken ct = default) => Task.FromResult(new ScrobbleConnectResult(false));
        public Task DisconnectAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task<bool> ScrobbleAsync(TrackInfo track, System.DateTime playedAtUtc, CancellationToken ct = default) => Task.FromResult(true);
    }

    [Fact]
    public async Task Lookups_leave_a_source_that_can_do_nothing()
    {
        var prefs = new PreferencesService();
        prefs.ResetToDefaults();
        var registry = new ProviderRegistry(prefs);
        var refused = new FakeMetadataScrobbler();
        registry.Register(refused);
        var lookup = new NullWave.Services.Integration.MetadataLookup(registry);

        refused.Capabilities = MetadataCapabilities.None;
        Assert.False(lookup.IsAvailable); // nothing else to ask
        Assert.Null(await lookup.GetTrackInfoAsync("t", "a"));

        refused.Capabilities = MetadataCapabilities.TrackInfo;
        Assert.True(lookup.IsAvailable);
        prefs.ResetToDefaults();
    }

    [Fact]
    public void A_provider_is_listed_under_every_kind_it_implements()
    {
        var prefs = new PreferencesService();
        prefs.ResetToDefaults();
        var registry = new ProviderRegistry(prefs);
        var both = new FakeMetadataScrobbler();
        registry.Register(both);

        Assert.Same(both, registry.GetActive<IMetadataProvider>(ProviderKind.Metadata));
        Assert.Contains(both, registry.GetAllActive(ProviderKind.Scrobble));
        Assert.Single(registry.List(ProviderKind.Scrobble));
        Assert.Empty(registry.List(ProviderKind.Weather));

        registry.Unregister("both");
        Assert.Empty(registry.List(ProviderKind.Scrobble));
        prefs.ResetToDefaults();
    }
}
