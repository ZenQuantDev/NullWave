using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class VersionPickerTests
{
    private const string Own = "https://www.youtube.com/watch?v=aaaaaaaaaaa";

    private static Track Song(string title = "Paper Boats", int seconds = 251, string artist = "The Lanterns") =>
        new() { Title = title, Artist = artist, Url = Own, Source = TrackSource.YouTube, Duration = TimeSpan.FromSeconds(seconds) };

    private static TrackDetails Found(string title = "Paper Boats", string artist = "The Lanterns", int? seconds = 213) =>
        new(title, artist) { Duration = seconds is { } s ? TimeSpan.FromSeconds(s) : null };

    private static SearchHit Hit(string title, int seconds, string channel = "Someone", string id = "bbbbbbbbbbb") =>
        new(TrackSource.YouTube, "https://www.youtube.com/watch?v=" + id, title, channel, TimeSpan.FromSeconds(seconds), null);

    private static double? Album(Track song, TrackDetails? found) => VersionPicker.AlbumLength(song, found)?.TotalSeconds;

    [Theory]
    [InlineData(214, null)]
    [InlineData(227, null)]
    [InlineData(228, 213.0)]
    public void Only_much_longer_files_count(int seconds, double? expected) => Assert.Equal(expected, Album(Song(seconds: seconds), Found()));

    [Fact]
    public void Another_song_is_ignored()
    {
        Assert.Null(Album(Song(), null));
        Assert.Null(Album(Song(), Found(title: "Paper Boats and Kites")));
        Assert.Null(Album(Song(), Found(artist: "The Lantern Band")));
        Assert.Null(Album(Song(), Found(title: "Paper Boats (Live)")));
        Assert.Null(Album(Song(), Found(seconds: null)));
        Assert.Null(Album(Song(), Found(seconds: 0)));
    }

    [Theory]
    [InlineData("Paper Boats (Live)")]
    [InlineData("Paper Boats [Remix]")]
    [InlineData("Paper Boats - Sped Up")]
    [InlineData("Paper Boats (slowed + reverb)")]
    public void Titles_that_name_a_version_are_left_alone(string title)
    {
        Assert.True(VersionPicker.NamesVersion(title));
        Assert.Null(Album(Song(title), Found(title)));
    }

    [Theory]
    [InlineData("Live Forever")]
    [InlineData("Remix Culture")]
    [InlineData("Paper Boats (Album Version)")]
    public void A_word_of_the_title_itself_is_no_version(string title) => Assert.False(VersionPicker.NamesVersion(title));

    [Theory]
    [InlineData("Paper Boats (Official Music Video)", "The Lanterns")]
    [InlineData("Paper Boats", "The Lanterns - Topic")]
    [InlineData("Paper Boats", "The Lanterns, Ann Guest")]
    public void Official_video_in_the_title_does_not_matter(string title, string artist) =>
        Assert.Equal(213, Album(Song(title, artist: artist), Found("Paper Boats (feat. Ann Guest)")));

    private static List<double> Lengths(Track song, params SearchHit[] hits) =>
        VersionPicker.Candidates(song, TimeSpan.FromSeconds(213), hits).Select(h => h.Duration.TotalSeconds).ToList();

    [Fact]
    public void Hits_outside_three_seconds_are_out() =>
        Assert.Equal([210, 216], Lengths(Song(), Hit("Paper Boats", 209), Hit("Paper Boats", 210), Hit("Paper Boats", 216), Hit("Paper Boats", 217)));

    [Fact]
    public void Live_karaoke_covers_and_other_songs_are_out() => Assert.Empty(Lengths(Song(),
        Hit("The Lanterns - Paper Boats (Live at the Pier)", 213), Hit("Paper Boats Karaoke", 213), Hit("Paper Boats - cover by Ann", 213),
        Hit("Paper Boats 8D AUDIO", 213), Hit("Paper Boats nightcore", 213), Hit("The Lanterns - Another Song", 213)));

    [Fact]
    public void A_title_with_such_a_word_still_finds_its_song()
    {
        var song = Song("Live Forever", 260);
        Assert.Equal([213], Lengths(song, Hit("The Lanterns - Live Forever (Official Audio)", 213), Hit("The Lanterns - Live Forever (Live)", 214)));
    }

    [Fact]
    public void Topic_channels_come_first_then_official_audio_then_the_closest() => Assert.Equal([216, 215, 213, 211], Lengths(Song(),
        Hit("Paper Boats", 211), Hit("Paper Boats", 213), Hit("Paper Boats (Official Audio)", 215), Hit("Paper Boats", 216, "The Lanterns - Topic")));

    [Fact]
    public void The_artists_own_channel_comes_before_strangers() => Assert.Equal([216, 213], Lengths(Song(),
        Hit("Paper Boats (Official Audio)", 213), Hit("Paper Boats", 216, "The Lanterns")));

    [Fact]
    public void A_channel_that_names_another_version_is_out() => Assert.Empty(Lengths(Song(),
        Hit("Paper Boats", 213, "Someone Acoustic")));

    [Fact]
    public void The_same_link_is_not_offered()
    {
        var song = Song();
        song.Url = "https://youtu.be/aaaaaaaaaaa";
        Assert.Empty(Lengths(song, Hit("Paper Boats", 213, id: "aaaaaaaaaaa")));
    }

    [Fact]
    public async Task A_song_without_a_length_counts_as_unknown() => // MusicBrainz was busy, only ListenBrainz knew it
        Assert.Equal((0, 1), await VersionPicker.CountAsync([Song()], (_, _, _) => Task.FromResult<TrackDetails?>(new("Paper Boats", "The Lanterns") { Tags = ["pop"] }), null, default));

    [Fact]
    public async Task Counting_asks_once_per_song_and_can_be_stopped()
    {
        var songs = new[] { Song(), Song("Unknown one"), Song("Short", 214), Song("Party (Live)") };
        var asked = new List<string>();
        Task<TrackDetails?> Ask(string title, string artist, CancellationToken _) { asked.Add(title); return Task.FromResult(title == "Unknown one" ? null : Found(title)); }
        Assert.Equal((1, 1), await VersionPicker.CountAsync(songs, Ask, null, default));
        Assert.Equal(["Paper Boats", "Unknown one", "Short"], asked);

        using var stop = new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => VersionPicker.CountAsync(songs, (title, artist, t) => { stop.Cancel(); return Ask(title, artist, t); }, null, stop.Token));
        Assert.Equal(4, asked.Count);
    }
}
