using System.Linq;
using NullWave.Helpers;
using Xunit;

namespace NullWave.Tests;

public sealed class KnownIssueTests
{
    [Fact]
    public void An_unknown_channel_still_gets_the_swap()
        => Assert.Equal(("Adele", "All I Ask"), TrackNormalizer.ResolveArtistTitle("All I Ask - Adele (Lyrics) 🎵", null, TrackNormalizer.ArtistKeys(["Adele"])));

    [Theory]
    [InlineData("All I Ask - Adele (Lyrics) 🎵", "Adele", "Adele", "All I Ask")]   // reversed, artist known
    [InlineData("All I Ask - Adele (Lyrics) 🎵", "Muse", "All I Ask", "Adele")]    // artist unknown: leave the order
    [InlineData("Adele - Hello (Lyrics)", "Adele", "Adele", "Hello")]              // already right
    [InlineData("Grimes - Genesis", "Genesis", "Grimes", "Genesis")]               // not a lyrics upload
    public void Lyrics_uploads_are_unswapped_only_when_the_library_knows_the_artist(
        string raw, string known, string artist, string title)
        => Assert.Equal((artist, title),
            TrackNormalizer.ResolveArtistTitle(raw, "Pillow", TrackNormalizer.ArtistKeys([known])));
}
