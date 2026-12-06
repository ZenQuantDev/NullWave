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
}
