using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NullWave.Services.Sync;
using Xunit;

namespace NullWave.Tests;

public sealed class SongLinksTests
{
    private static readonly Dictionary<Guid, Guid> None = new();

    private static SongCard Card(string title, string artist = "Band", double seconds = 200, string? hash = null, string? recording = null, string? acoust = null, string? url = null) =>
        new(Guid.NewGuid(), title, artist, seconds) { Hash = hash, Recording = recording, Acoust = acoust, Url = url };

    private static string How(SongCard ours, SongCard theirs)
    {
        var (sure, unsure) = SongLinks.Match([ours], [theirs], None);
        return sure.SingleOrDefault()?.How ?? (unsure.Count > 0 ? "unsure" : "none");
    }

    [Fact]
    public void Each_sign_joins_two_songs_even_when_the_names_differ()
    {
        Assert.Equal("sound", How(Card("a", hash: "h"), Card("b", hash: "h")));
        Assert.Equal("recording", How(Card("a", recording: "r"), Card("b", recording: "r")));
        Assert.Equal("acoustid", How(Card("a", acoust: "x"), Card("b", acoust: "x")));
        Assert.Equal("link", How(Card("a", url: "https://e.org/A"), Card("b", url: "https://e.org/A")));
        Assert.NotEqual("link", How(Card("a", url: "https://e.org/w?v=AbC"), Card("b", url: "https://e.org/w?v=aBc"))); // video ids differ only in case
        Assert.Equal("name", How(Card("Song", "The Band"), Card("song", "the band", 208)));
    }

    [Fact]
    public void Same_name_but_another_length_or_none_is_not_sure()
    {
        Assert.Equal("unsure", How(Card("Song"), Card("Song", seconds: 260)));
        Assert.Equal("unsure", How(Card("Song"), Card("Song", seconds: 0)));
    }

    [Fact]
    public void Two_songs_with_the_same_name_on_one_side_are_not_joined()
    {
        var (sure, unsure) = SongLinks.Match([Card("Song"), Card("Song", seconds: 205)], [Card("Song")], None);
        Assert.Empty(sure);
        Assert.NotEmpty(unsure);
    }

    [Fact]
    public void Another_version_of_a_song_is_another_song()
    {
        Assert.Equal("none", How(Card("Song"), Card("Song (Remix)")));
        Assert.Equal("none", How(Card("Song"), Card("Song (Live)")));
    }

    [Fact]
    public void A_stronger_sign_wins_and_every_song_is_used_once()
    {
        var (sound, name) = (Card("Song", hash: "h"), Card("Song", hash: "other"));
        var theirs = Card("Song", hash: "h");
        var (sure, _) = SongLinks.Match([name, sound], [theirs], None);
        Assert.Equal((sound.Id, theirs.Id), (sure.Single().Ours, sure.Single().Theirs));
    }

    [Fact]
    public void Known_pairs_stay_and_are_not_offered_again()
    {
        var (a, b) = (Card("One"), Card("Two"));
        var (sure, unsure) = SongLinks.Match([a], [b], new Dictionary<Guid, Guid> { [b.Id] = a.Id });
        Assert.Empty(sure);
        Assert.Empty(unsure);
    }

    [Fact]
    public void Five_thousand_songs_take_less_than_a_second()
    {
        var ours = Enumerable.Range(0, 5000).Select(i => Card($"Song {i}", $"Band {i % 300}", 100 + i % 200)).ToList();
        var theirs = ours.Select(c => c with { Id = Guid.NewGuid() }).ToList();
        var clock = Stopwatch.StartNew();
        Assert.Equal(5000, SongLinks.Match(ours, theirs, None).Sure.Count);
        Assert.True(clock.ElapsedMilliseconds < 1000, $"{clock.ElapsedMilliseconds} ms");
    }
}
