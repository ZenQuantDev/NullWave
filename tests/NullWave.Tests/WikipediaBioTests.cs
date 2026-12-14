using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;
using NullWave.Services.Integration;
using NullWave.ViewModels;
using Xunit;

namespace NullWave.Tests;

public class WikipediaBioTests
{
    private const string Pages = """
    {"query":{"pages":{
      "1":{"title":"NF (league)","extract":"The league is a football league."},
      "2":{"title":"NF (rapper)","extract":"Nathan Feuerstein, known as NF, is an American rapper and songwriter."},
      "3":{"title":"NF","extract":"NF may refer to: NF (rapper), a rapper; or other things."}
    }}}
    """;

    [Fact]
    public void Takes_the_page_named_like_the_artist_that_talks_about_music()
    {
        var bio = WikipediaBio.Pick(Pages, "NF");
        Assert.StartsWith("Nathan Feuerstein", bio);
    }

    [Fact]
    public void A_page_of_another_name_or_without_music_words_is_not_taken()
    {
        Assert.Null(WikipediaBio.Pick(Pages, "Muse"));
        Assert.Null(WikipediaBio.Pick("""{"query":{"pages":{"1":{"title":"NF","extract":"A football league."}}}}""", "NF"));
        Assert.Null(WikipediaBio.Pick("""{"batchcomplete":""}""", "NF"));
    }

    private sealed class Fake(string? name = null, string? bio = null) : IMetadataProvider
    {
        public ProviderDescriptor Descriptor { get; } = new("e", ProviderKind.Metadata, "e");
        public string Id => "e"; public string Name => "e"; public string Description => "e";
        public PluginState State { get; set; } = PluginState.Available; public bool IsEnabled { get; set; } = true;
        public MetadataCapabilities Capabilities => MetadataCapabilities.ArtistInfo;
        public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default) => Task.FromResult(true);
        public Task ShutdownAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task<TrackMatch?> SearchTrackAsync(string title, string artist, CancellationToken ct = default) => Task.FromResult<TrackMatch?>(null);
        public Task<TrackDetails?> GetTrackInfoAsync(string title, string artist, CancellationToken ct = default) => Task.FromResult<TrackDetails?>(null);
        public Task<ArtistDetails?> GetArtistInfoAsync(string artist, CancellationToken ct = default) => Task.FromResult<ArtistDetails?>(name == null ? null : new ArtistDetails(name) { Bio = bio });
    }

    [Fact]
    public async Task Fallback_fills_a_missing_bio_even_when_no_source_answers()
    {
        var lookup = new MetadataLookup(() => new Fake(), null, (_, _) => Task.FromResult<string?>("wiki text"));
        Assert.Equal("wiki text", (await lookup.GetArtistInfoAsync("Eminem"))?.Bio);
    }

    [Fact]
    public async Task Fallback_does_not_replace_a_bio_a_source_gave()
    {
        var lookup = new MetadataLookup(() => new Fake("Muse", "UK rock band"), null, (_, _) => Task.FromResult<string?>("wiki text"));
        Assert.Equal("UK rock band", (await lookup.GetArtistInfoAsync("Muse"))?.Bio);
    }

    [Theory]
    [InlineData("Eminem", null)]
    [InlineData("Eminem & Rihanna", "Rihanna")]
    [InlineData("A, B, C, D, E, F, G, H", "B · C · D · E · F")]
    public void Other_credits_are_the_artists_after_the_first_at_most_five(string artist, string? expected) =>
        Assert.Equal(expected, TrackDetailViewModel.OtherCredits(artist));
}
