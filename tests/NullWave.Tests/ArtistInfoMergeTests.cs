using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;
using NullWave.Services.Integration;
using Xunit;

namespace NullWave.Tests;

public class ArtistInfoMergeTests
{
    private sealed class Source(string id, ArtistDetails? answer) : IMetadataProvider
    {
        public ProviderDescriptor Descriptor { get; } = new(id, ProviderKind.Metadata, id);
        public string Id => id;
        public string Name => id;
        public string Description => id;
        public PluginState State { get; set; } = PluginState.Available;
        public bool IsEnabled { get; set; } = true;
        public MetadataCapabilities Capabilities => MetadataCapabilities.ArtistInfo;
        public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default) => Task.FromResult(true);
        public Task ShutdownAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task<TrackMatch?> SearchTrackAsync(string title, string artist, CancellationToken ct = default) => Task.FromResult<TrackMatch?>(null);
        public Task<TrackDetails?> GetTrackInfoAsync(string title, string artist, CancellationToken ct = default) => Task.FromResult<TrackDetails?>(null);
        public Task<ArtistDetails?> GetArtistInfoAsync(string artist, CancellationToken ct = default) => Task.FromResult(answer);
    }

    [Fact]
    public async Task Fills_gaps_from_other_sources_and_drops_a_different_artist()
    {
        var active = new Source("a", new ArtistDetails("Muse") { Bio = "UK rock band" });
        var wrong = new Source("b", new ArtistDetails("Muse Dash") { ImageUrl = "https://example.test/wrong.jpg" });
        var photo = new Source("c", new ArtistDetails("MÜSE") { ImageUrl = "https://example.test/muse.jpg", Listeners = 5 });
        var lookup = new MetadataLookup(() => active, () => [active, wrong, photo]);

        var info = await lookup.GetArtistInfoAsync("Muse");

        Assert.NotNull(info);
        Assert.Equal("UK rock band", info.Bio);
        Assert.Equal("https://example.test/muse.jpg", info.ImageUrl);
        Assert.Equal(5, info.Listeners);
    }
}
