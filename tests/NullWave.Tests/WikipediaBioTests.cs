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
        var page = WikipediaBio.Pick(Pages, "NF");
        Assert.StartsWith("Nathan Feuerstein", page?.Bio);
        Assert.Null(page?.PhotoUrl);
    }

    private static string Page(string title, string extract, string file) => $$"""
    {"query":{"pages":{"1":{"title":"{{title}}","extract":"{{extract}}","pageimage":"{{file}}",
      "thumbnail":{"source":"https://thumb.wikimedia.org/x/500px-{{file}}?utm_source=en.wikipedia.org&utm_campaign=api","width":500,"height":375} } } } }
    """;

    [Fact]
    public void The_page_gives_text_and_photo()
    {
        var page = WikipediaBio.Pick(Page("Daft Punk", "Daft Punk were a French electronic music duo.", "Daft_Punk_in_2013.jpg"), "Daft Punk");
        Assert.Equal("Daft Punk were a French electronic music duo.", page?.Bio);
        Assert.Equal("Daft_Punk_in_2013.jpg", page?.PhotoFile);
        Assert.Equal("https://thumb.wikimedia.org/x/500px-Daft_Punk_in_2013.jpg", page?.PhotoUrl); // without the counting part
    }

    [Fact]
    public void A_page_without_music_gives_no_photo() =>
        Assert.Null(WikipediaBio.Pick(Page("NF", "A football league.", "Team.jpg"), "NF"));

    [Theory]
    [InlineData("Nujabes_sig.svg")]
    [InlineData("Muse_logo.png")]
    [InlineData("Someone_Signature.jpg")]
    [InlineData("Dancing.gif")]
    public void A_drawing_is_not_a_photo(string file)
    {
        var page = WikipediaBio.Pick(Page("Nujabes", "Nujabes was a Japanese music producer.", file), "Nujabes");
        Assert.NotNull(page);
        Assert.Null(page.PhotoFile);
        Assert.Null(page.PhotoUrl);
    }

    [Fact]
    public void A_russian_band_is_known_by_its_title() => // its text says "одна из рок-групп", which no word list has
        Assert.Equal("Viktor.jpg", WikipediaBio.Pick(Page("Кино (группа)", "«Кино» — одна из самых популярных советских рок-групп.", "Viktor.jpg"), "Кино")?.PhotoFile);

    private static string Commons(string info) =>
        """{"query":{"pages":{"7":{"imageinfo":[{"descriptionurl":"https://commons.wikimedia.org/wiki/File:A.jpg","extmetadata":INFO}]}}}}""".Replace("INFO", info);

    [Fact]
    public void The_credit_names_author_and_licence()
    {
        var credit = WikipediaBio.ReadCredit(Commons("""{"Artist":{"value":"<a href=\"//x\">Jane &amp; Doe</a>\n"},"LicenseShortName":{"value":"CC BY 2.0"}}"""));
        Assert.Equal(("Jane & Doe, CC BY 2.0", "https://commons.wikimedia.org/wiki/File:A.jpg"), credit);
        Assert.Equal("Public domain", WikipediaBio.ReadCredit(Commons("""{"LicenseShortName":{"value":"Public domain"}}"""))?.Credit);
        var longName = WikipediaBio.ReadCredit(Commons("""{"Artist":{"value":"LONG"},"LicenseShortName":{"value":"CC0"}}""".Replace("LONG", new string('a', 200))))?.Credit;
        Assert.Equal(new string('a', 80) + "…, CC0", longName);
    }

    [Fact]
    public void Without_a_licence_there_is_no_credit()
    {
        Assert.Null(WikipediaBio.ReadCredit(Commons("""{"Artist":{"value":"Jane"}}""")));
        Assert.Null(WikipediaBio.ReadCredit("""{"query":{"pages":{"-1":{"missing":""}}}}"""));
        Assert.Null(WikipediaBio.ReadCredit("""{"query":{"pages":{"7":{"imageinfo":[{"descriptionurl":"http://evil.test/a","extmetadata":{"LicenseShortName":{"value":"CC0"}}}]}}}}"""));
    }

    [Fact]
    public void Requests_name_NullWave_and_an_address()
    {
        Assert.Matches(@"^NullWave/\d+\.\d+\.\d+\S* \(\+https://github\.com/ZenQuantDev/NullWave\)$", NullWave.Helpers.AppVersionInfo.UserAgent);
        using var http = NullWave.Helpers.UrlGuard.CreateImageClient();
        Assert.Equal(NullWave.Helpers.AppVersionInfo.UserAgent, http.DefaultRequestHeaders.UserAgent.ToString());
    }

    private static Task<ArtistDetails?> Wiki(string artist) => Task.FromResult<ArtistDetails?>(new ArtistDetails(artist) { Bio = "wiki text" });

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
        var lookup = new MetadataLookup(() => new Fake(), null, (a, _) => Wiki(a));
        Assert.Equal("wiki text", (await lookup.GetArtistInfoAsync("Eminem"))?.Bio);
    }

    [Fact]
    public async Task Fallback_does_not_replace_a_bio_a_source_gave()
    {
        var lookup = new MetadataLookup(() => new Fake("Muse", "UK rock band"), null, (a, _) => Wiki(a));
        Assert.Equal("UK rock band", (await lookup.GetArtistInfoAsync("Muse"))?.Bio);
    }

    [Theory]
    [InlineData("Eminem", null)]
    [InlineData("Eminem & Rihanna", "Rihanna")]
    [InlineData("A, B, C, D, E, F, G, H", "B · C · D · E · F")]
    public void Other_credits_are_the_artists_after_the_first_at_most_five(string artist, string? expected) =>
        Assert.Equal(expected, TrackDetailViewModel.OtherCredits(artist));
}
