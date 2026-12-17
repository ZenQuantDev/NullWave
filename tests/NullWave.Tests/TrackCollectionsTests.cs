using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class TrackCollectionsTests
{
    private static Track T(string artist, string? album) => new() { Title = "t", Artist = artist, Album = album };

    [Fact]
    public void Albums_group_by_name_and_first_artist_and_leave_out_the_untagged()
    {
        var albums = TrackCollections.Albums([T("A", null), T("A", "Meteora"), T("a , C", " meteora "), T("B", "Meteora"), T("B", "")]);

        Assert.Equal(2, albums.Count);
        Assert.Equal(2, albums[0].Count);
    }

    [Fact]
    public void Guests_stay_on_the_first_artists_card()
    {
        var artists = TrackCollections.Artists([T("Eminem", null), T("Eminem, Juice WRLD", null), T("eminem feat. Dido", null)]);

        Assert.Equal(3, Assert.Single(artists).Count);
    }

    [Fact]
    public void Artists_ignore_case_and_spaces()
    {
        var artists = TrackCollections.Artists([T("Linkin Park", null), T(" linkin park", "x")]);

        Assert.Equal(2, Assert.Single(artists).Count);
    }
}
