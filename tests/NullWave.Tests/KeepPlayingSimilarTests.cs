using NullWave.Models;
using NullWave.Services;

namespace NullWave.Tests;

public class KeepPlayingSimilarTests
{
    private static Track T(string title, string artist = "Other", params string[] tags) =>
        new() { Id = Guid.NewGuid(), Title = title, Artist = artist, Tags = tags.ToList() };

    private static PlaybackNavigator Navigator(params Track[] lib) => new(() => lib, () => 1, new Random(1));

    [Fact]
    public void Ranks_same_artist_then_shared_tags_and_skips_queued()
    {
        var current = T("now", "A", "rock");
        var plain = T("plain", "B");
        var tagged = T("tagged", "C", "rock");
        var same = T("same", "A");
        var queued = T("queued", "A", "rock");
        var nav = Navigator(current, plain, tagged, same, queued);
        nav.CurrentTrack = current;

        Assert.Equal(new[] { same, tagged, plain }, nav.GenerateSimilar(5, new[] { queued.Id }));
        Assert.Equal(new[] { same }, nav.GenerateSimilar(1, new[] { queued.Id }));
    }

    [Fact]
    public void Tags_match_in_any_case_and_the_same_year_is_not_similar()
    {
        var current = T("now", "A", "Rock", "1999");
        var year = T("year", "B", "jazz", "1999");
        var genre = T("genre", "C", "rock");
        var nav = Navigator(year, genre, current);
        nav.CurrentTrack = current;
        Assert.Equal(genre, nav.GenerateSimilar(5, []).First());
    }

    [Fact]
    public void Recently_played_go_last_so_a_small_library_never_runs_dry()
    {
        var current = T("now", "A");
        var played = T("played", "A");
        var fresh = T("fresh", "B");
        var nav = Navigator(current, played, fresh);
        nav.CurrentTrack = current;
        nav.RecordPlay(played);

        Assert.Equal(new[] { fresh, played }, nav.GenerateSimilar(5, Array.Empty<Guid>()));
    }

    [Fact]
    public void Nothing_playing_gives_nothing() =>
        Assert.Empty(Navigator(T("a")).GenerateSimilar(5, Array.Empty<Guid>()));
}
