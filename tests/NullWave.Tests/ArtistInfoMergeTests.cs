using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;
using NullWave.Services.Integration;
using Xunit;

namespace NullWave.Tests;

public class ArtistInfoMergeTests
{
    private sealed class Source(string id, ArtistDetails? answer, TaskCompletionSource<ArtistDetails?>? hold = null) : IMetadataProvider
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
        public Task<ArtistDetails?> GetArtistInfoAsync(string artist, CancellationToken ct = default) => hold?.Task ?? Task.FromResult(answer);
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

    [Theory]
    [InlineData("Beyonce", "Beyoncé")]
    [InlineData("Елка", "Ёлка")]
    public async Task Accents_do_not_hide_the_same_artist(string asked, string answered)
    {
        var source = new Source("a", new ArtistDetails(answered) { Bio = "bio" });
        var info = await new MetadataLookup(() => source).GetArtistInfoAsync(asked);

        Assert.Equal("bio", info?.Bio);
    }

    [Theory]
    [InlineData("Crystal Castles official")] // the YouTube channel's name
    [InlineData("Crystal Castles - Topic")]
    public async Task A_channel_name_finds_the_artist(string stored)
    {
        var asked = "";
        var source = new Source("a", new ArtistDetails("Crystal Castles") { Listeners = 5 });
        var info = await new MetadataLookup(() => source, null, (name, _) => { asked = name; return Task.FromResult<string?>("bio"); }).GetArtistInfoAsync(stored);

        Assert.Equal(5, info?.Listeners);
        Assert.Equal("Crystal Castles", asked);
    }

    [Fact]
    public async Task A_slow_source_does_not_hold_back_the_biography()
    {
        var hold = new TaskCompletionSource<ArtistDetails?>();
        var seen = new TaskCompletionSource<ArtistDetails>();
        var lookup = new MetadataLookup(() => new Source("a", null, hold), null, (_, _) => Task.FromResult<string?>("wiki text"));

        var final = lookup.GetArtistInfoAsync("Muse", onPartial: d => seen.TrySetResult(d));

        Assert.Same(seen.Task, await Task.WhenAny(seen.Task, Task.Delay(3000))); // shown while "a" is still silent
        Assert.Equal("wiki text", (await seen.Task).Bio);
        var full = new string('x', MetadataLookup.ShortBioLength);
        hold.SetResult(new ArtistDetails("Muse") { Bio = full });
        Assert.Equal(full, (await final)?.Bio); // a full biography from a source still wins
    }

    [Fact]
    public async Task A_slow_source_does_not_hold_back_the_first_answer()
    {
        var fast = new Source("a", new ArtistDetails("Muse") { Bio = "UK rock band" });
        var hold = new TaskCompletionSource<ArtistDetails?>();
        var slow = new Source("b", null, hold);
        var seen = new TaskCompletionSource<ArtistDetails>();
        var lookup = new MetadataLookup(() => fast, () => [fast, slow]);

        var final = lookup.GetArtistInfoAsync("Muse", onPartial: d => seen.TrySetResult(d));

        Assert.Same(seen.Task, await Task.WhenAny(seen.Task, Task.Delay(3000))); // reported while "b" is still silent
        Assert.False(final.IsCompleted);
        Assert.Equal("UK rock band", (await seen.Task).Bio);

        hold.SetResult(new ArtistDetails("Muse") { ImageUrl = "https://example.test/muse.jpg" });
        Assert.Equal("https://example.test/muse.jpg", (await final)?.ImageUrl);
    }
}
