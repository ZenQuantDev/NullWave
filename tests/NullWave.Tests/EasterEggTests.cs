using Avalonia.Input;
using NullWave.Helpers;
using NullWave.Models;
using Xunit;

namespace NullWave.Tests;

public class EasterEggTests
{
    private static readonly Key[] Code =
        [Key.Up, Key.Up, Key.Down, Key.Down, Key.Left, Key.Right, Key.Left, Key.Right, Key.B, Key.A];

    private static bool FeedAll(KonamiCode k, params Key[] keys)
    {
        var done = false;
        foreach (var key in keys) done = k.Feed(key);
        return done;
    }

    [Fact]
    public void Konami_completes_only_on_the_last_key()
    {
        var k = new KonamiCode();
        for (var i = 0; i < Code.Length - 1; i++) Assert.False(k.Feed(Code[i]));
        Assert.True(k.Feed(Code[^1]));
    }

    [Fact]
    public void Konami_wrong_key_starts_over()
    {
        var k = new KonamiCode();
        Assert.False(FeedAll(k, Key.Up, Key.Up, Key.Down, Key.X));
        Assert.True(FeedAll(k, Code));
    }

    [Fact]
    public void Konami_can_be_entered_twice()
    {
        var k = new KonamiCode();
        Assert.True(FeedAll(k, Code));
        Assert.True(FeedAll(k, Code));
    }

    [Fact]
    public void Playlist_named_exactly_Null_has_its_own_cover_unless_the_user_picked_one()
    {
        var p = new Playlist { Name = "Null" };
        p.Tracks.Add(new Track { AlbumArtPath = "a.jpg" });
        Assert.True(p.IsNullCover);
        Assert.Null(p.ArtPath);
        Assert.Equal(Material.Icons.MaterialIconKind.CircleOffOutline, p.IconKind);

        p.CustomArtPath = "mine.jpg";
        Assert.Equal("mine.jpg", p.ArtPath);

        var other = new Playlist { Name = "null" };
        other.Tracks.Add(new Track { AlbumArtPath = "a.jpg" });
        Assert.False(other.IsNullCover);
        Assert.Equal("a.jpg", other.ArtPath);
    }
}
