using System.Linq;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class SwappedTagsTests
{
    private static Track T(string title, string artist, string folder = "a") =>
        new() { Title = title, Artist = artist, FilePath = System.IO.Path.Combine(folder, title + artist + ".mp3") };

    [Fact]
    public void An_album_read_as_the_title_is_found_and_the_artist_taken_from_a_good_copy()
    {
        var group = Assert.Single(SwappedTags.Find(
        [
            T("Volume Alpha", "Wet Hands"), T("Volume Alpha", "Danny"), T("Volume Alpha", "Death"),
            T("Danny", "C418", "b"),
        ]));

        Assert.Equal("Volume Alpha", group.Album);
        Assert.Equal(3, group.Tracks.Count);
        Assert.Equal("C418", group.SuggestedArtist);
    }

    [Fact]
    public void Common_titles_and_real_artists_are_left_alone()
    {
        Assert.Empty(SwappedTags.Find([T("Intro", "A", "1"), T("Intro", "B", "2"), T("Intro", "C", "3")]));
        Assert.Empty(SwappedTags.Find([T("Intro", "A"), T("Intro", "B"), T("Intro", "C"), T("Other", "A", "z")]));
        Assert.Empty(SwappedTags.Find([T("Numb", "Linkin Park"), T("Numb", "Linkin Park"), T("Numb", "Linkin Park")]));
    }
}
