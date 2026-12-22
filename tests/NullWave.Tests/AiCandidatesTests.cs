using System;
using System.Linq;
using NullWave.Models;
using NullWave.Services.SmartSorting;
using Xunit;

namespace NullWave.Tests;

/// <summary>Which songs the AI gets to see for a mood mix or an "ai:" search.</summary>
public class AiCandidatesTests
{
    private static Track Song(string title, string artist = "Someone", int plays = 0, params string[] tags)
    {
        var track = new Track { Title = title, Artist = artist, PlayCount = plays };
        foreach (var tag in tags) track.Tags.Add(tag);
        return track;
    }

    [Theory]
    [InlineData("rock", "Rock/Metal", true)]     // Last.fm writes "rock", moods ask for "Rock/Metal"
    [InlineData("Acoustic", "Ambient/Chill", true)]
    [InlineData("winter", "winter", true)]
    [InlineData("rock", "Jazz/Classical", false)]
    public void A_tag_matches_by_its_common_name_too(string tag, string wanted, bool expected) =>
        Assert.Equal(expected, AiCandidates.HasTag(Song("x", tags: tag), new[] { wanted }));

    [Fact]
    public void A_mood_mix_keeps_the_most_played_and_leaves_room_for_others()
    {
        var songs = Enumerable.Range(0, 400).Select(i => Song($"s{i}", plays: i, tags: "chill")).ToList();
        var pool = AiCandidates.ForMood(songs, songs, 25);

        Assert.Equal(AiCandidates.Max, pool.Distinct().Count());
        Assert.All(songs.TakeLast(AiCandidates.Max / 2), t => Assert.Contains(t, pool));
        Assert.Contains(pool, t => t.PlayCount < 400 - AiCandidates.Max); // the old list stopped at the 150 most played
    }

    [Fact]
    public void Songs_without_tags_only_fill_up_a_short_mood_list()
    {
        var plain = Song("plain");
        var few = new[] { Song("a", tags: "chill") };
        var enough = Enumerable.Range(0, 25).Select(i => Song($"c{i}", tags: "chill")).ToArray();
        Assert.Contains(plain, AiCandidates.ForMood(few, few.Append(plain), 25));
        Assert.DoesNotContain(plain, AiCandidates.ForMood(enough, enough.Append(plain), 25));
    }

    [Fact]
    public void A_search_finds_songs_by_the_suggested_tags_and_puts_the_best_match_first()
    {
        var both = Song("Night Rain", tags: "synthwave");
        var library = new[] { Song("Polka", tags: "polka"), Song("Neon", tags: "retro"), both, Song("Untagged") };
        var found = AiCandidates.ForSearch(library, "rain drive", new[] { "synthwave" }, 25);

        Assert.Same(both, found[0]);
        Assert.Equal(new[] { "Neon", "Night Rain", "Untagged" }, found.Select(t => t.Title).Order());
    }

    [Fact]
    public void A_search_for_an_artist_is_not_filled_up_with_other_songs()
    {
        var library = new[] { Song("One", "Metallica"), Song("Untagged") };
        Assert.Equal("One", Assert.Single(AiCandidates.ForSearch(library, "metallica ballads", Array.Empty<string>(), 25)).Title);
    }

    [Theory]
    [InlineData("songs for the gym", 1)]    // "the" is not the artist
    [InlineData("weeknd songs", 0)]         // the artist without "The"
    public void Filler_words_do_not_name_an_artist(string request, int untagged)
    {
        var library = new[] { Song("Starboy", "The Weeknd"), Song("Untagged") };
        Assert.Equal(untagged, AiCandidates.ForSearch(library, request, Array.Empty<string>(), 25).Count(t => t.Title == "Untagged"));
    }

    [Theory]
    [InlineData("""{ "indices": [3, "1", 3] }""", new[] { 3, 1 })]
    [InlineData("[2]", new[] { 2 })]
    [InlineData("""{ "indices": [] }""", new int[0])] // nothing fits: an answer
    [InlineData("""{ "indices": [3, 1""", null)]      // cut off: not an answer
    [InlineData("""{ "songs": [3] }""", null)]
    [InlineData("", null)]
    public void An_unreadable_ranking_is_told_apart_from_an_empty_one(string text, int[]? expected) =>
        Assert.Equal(expected, LocalAIService.ParseTrackIndicesFromResponse(text));
}
