using NullWave.Models;
using NullWave.Services;

namespace NullWave.Tests;

public class LibraryHealthTests
{
    private static Track Good(string path = "a.mp3") => new()
    {
        Title = "t", Artist = "Someone", FilePath = path, AlbumArtPath = "c.jpg", Duration = TimeSpan.FromMinutes(3),
    };

    [Fact]
    public void An_empty_library_is_fully_healthy() =>
        Assert.Equal(100, LibraryHealth.Compute([], _ => true).Score);

    [Fact]
    public void Each_problem_is_counted_and_a_song_with_one_is_not_healthy()
    {
        var noCover = Good(); noCover.AlbumArtPath = null;
        var noArtist = Good(); noArtist.Artist = "Unknown";
        var noLength = Good(); noLength.Duration = TimeSpan.Zero;
        var gone = Good("gone.mp3");
        var radio = new Track { Title = "r", MediaType = MediaType.Radio };

        var h = LibraryHealth.Compute([Good(), noCover, noArtist, noLength, gone, radio], p => p != "gone.mp3");

        Assert.Equal((5, 1, 1, 1, 1, 1), (h.Total, h.Healthy, h.MissingFiles, h.NoCover, h.NoArtist, h.NoLength));
        Assert.Equal(20, h.Score);
    }

    [Fact]
    public void One_problem_in_a_big_library_never_rounds_up_to_100()
    {
        var tracks = Enumerable.Range(0, 1000).Select(i => Good($"{i}.mp3")).ToList();
        tracks[0].AlbumArtPath = null;

        Assert.Equal(99, LibraryHealth.Compute(tracks, _ => true).Score);
    }
}
