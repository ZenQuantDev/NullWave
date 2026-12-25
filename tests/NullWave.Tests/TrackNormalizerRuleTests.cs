using NullWave.Helpers;
using Xunit;

namespace NullWave.Tests;

// The boundaries Stryker showed nothing was holding (16-Dec).
public sealed class TrackNormalizerRuleTests
{
    [Theory]
    // "Artist - Title" inside the file's own tag
    [InlineData("Song", "Band - Song", "Band", "", true)]              // no tag artist: the left side is taken as the artist
    [InlineData("Song", "Band - Song", "Other", "Band", true)]         // left side equals the tag artist
    [InlineData("Song", "Band - Song", "", "Unknown", true)]           // placeholder tag artist
    [InlineData("Song", "Stranger - Another", "Band", "Band", false)]  // left side is somebody else: not split
    // "Artist - Title" in the library's title
    [InlineData("Band - Song", "Song", "Band", "", true)]
    [InlineData("Other - Song", "Unrelated", "Band", "", false)]
    // empty, containment and extra words
    [InlineData("Song", "", "", "", true)]
    [InlineData("", "Song", "", "", true)]
    [InlineData("Song", "Song (Official Video)", "", "", true)]
    [InlineData("Song", "Songbird Returns", "", "", false)]
    [InlineData("Songbird Returns", "Song", "", "", false)]
    [InlineData("Song", "Band Song", "Band", "", true)]                // the extra word is the artist
    [InlineData("Band Song", "Song", "Band", "", true)]                // same, the other way round
    [InlineData("Song", "Roxy Music - Song", "Roxy", "Roxy Music", true)] // saved before "Roxy Music" kept its name
    public void LooselyMatch_rules(string stored, string embedded, string storedArtist, string embeddedArtist, bool expected)
        => Assert.Equal(expected, TrackNormalizer.LooselyMatch(stored, embedded, storedArtist, embeddedArtist));

    [Theory]
    [InlineData("Crystal Castles official", "Crystal Castles")]
    [InlineData("Crystal Castles Official Channel", "Crystal Castles")]
    [InlineData("Muse - Topic", "Muse")]
    [InlineData("Official", "Official")]
    [InlineData("Unofficial", "Unofficial")]
    [InlineData("Official HIGE DANdism", "Official HIGE DANdism")] // a real band
    public void ArtistOfChannel_rules(string channel, string expected) => Assert.Equal(expected, TrackNormalizer.ArtistOfChannel(channel));

    [Theory]
    [InlineData("Music", "Music")]           // the suffix alone is a name, not a suffix
    [InlineData("VEVO", "VEVO")]
    [InlineData("AMusic", "A")]
    [InlineData("Roxy Music", "Roxy Music")] // a real band
    [InlineData("AVEVO", "A")]
    [InlineData("BTS (방탄소년단)", "BTS")]
    [InlineData("Кино (Kino)", "Кино (Kino)")]
    [InlineData("Muse (Live)", "Muse (Live)")]
    [InlineData("(방탄소년단)", "(방탄소년단)")]
    public void CleanArtist_rules(string raw, string expected) => Assert.Equal(expected, TrackNormalizer.CleanArtist(raw));

    [Theory]
    [InlineData("A x B", "A, B")]
    [InlineData("A x B, C", "A x B, C")]     // already a list: left alone
    [InlineData("A x B & C", "A x B & C")]
    [InlineData("A x B feat. C", "A x B feat. C")]
    [InlineData("Solo", "Solo")]
    public void NormalizeCollab_rules(string artist, string expected) => Assert.Equal(expected, TrackNormalizer.NormalizeCollab(artist));

    [Theory]
    [InlineData("Haggstrom - Minecraft", "C418", "C418", "Haggstrom - Minecraft")]  // known artist in neither side: no re-split
    [InlineData("C418 - Haggstrom", "C418", "C418", "Haggstrom")]                    // repeated artist dropped
    [InlineData("Haggstrom - C418", "C418", "C418", "Haggstrom")]                    // swapped: undone
    [InlineData("Muse Hits - Song", "Muse", "Muse", "Song")]                         // four letters is enough to be "the same artist"
    [InlineData("Abc Hits - Song", "Abc", "Abc", "Abc Hits - Song")]                 // three is not
    public void TidyWithKnownArtist_rules(string title, string known, string artist, string newTitle)
        => Assert.Equal((artist, newTitle), TrackNormalizer.TidyWithKnownArtist(title, known));

    [Theory]
    [InlineData("a ~ b")]
    [InlineData("a ∞ b")]
    [InlineData("a · b")]
    [InlineData("a • b")]
    [InlineData("a ⧸ b")]
    [InlineData("a /// b")]
    public void Every_exotic_separator_is_seen(string s) => Assert.True(TrackNormalizer.HasExoticSeparator(s));

    [Fact]
    public void A_plain_dash_is_not_exotic() => Assert.False(TrackNormalizer.HasExoticSeparator("a - b"));
}
