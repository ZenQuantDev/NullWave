using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class SongFinderTests
{
    private static SearchHit Hit(string title, string channel, int seconds = 200) =>
        new(TrackSource.YouTube, "https://www.youtube.com/watch?v=" + (title + channel).GetHashCode(), title, channel, TimeSpan.FromSeconds(seconds), null);

    private static string? Best(string title, string artist, params SearchHit[] hits) => SongFinder.Best(title, artist, hits)?.Title;

    [Fact]
    public void The_official_upload_is_taken()
    {
        Assert.Equal("Radiohead - Creep", Best("Creep", "Radiohead", Hit("Creep cover", "Somebody"), Hit("Radiohead - Creep", "Radiohead")));
        Assert.Equal("Creep (Official Music Video) [4K]", Best("Creep", "Radiohead", Hit("Creep (Official Music Video) [4K]", "RadioheadVEVO")));
        Assert.Equal("Let You Down", Best("Let You Down", "NF", Hit("Let You Down", "NFrealmusic")));
    }

    [Fact]
    public void The_topic_channel_comes_first()
    {
        SearchHit[] hits = [Hit("Radiohead - Creep", "Lyrics Land"), Hit("Radiohead - Creep (Official Video)", "Radiohead"), Hit("Creep", "Radiohead - Topic"), Hit("Radiohead - Creep (Official Audio)", "Radiohead")];
        Assert.Equal("Creep", Best("Creep", "Radiohead", hits));
        Assert.Equal("Radiohead - Creep (Official Audio)", Best("Creep", "Radiohead", [.. hits.Where(h => h.Uploader != "Radiohead - Topic")]));
        Assert.Equal("Radiohead - Creep", Best("Creep", "Radiohead", hits[0]));
    }

    [Theory]
    [InlineData("Numb / Encore (Official Audio) - Linkin Park / Jay-Z", "Linkin Park")]
    [InlineData("Linkin Park - Numb (Doomer Wave)", "Someone")]
    [InlineData("Linkin Park - Numb (𝙨𝙥𝙚𝙚𝙙 𝙪𝙥)", "Someone")]
    [InlineData("Linkin Park - Numb (Live)", "Linkin Park")]
    [InlineData("Linkin Park - Numb (Live Official Video)", "Linkin Park")]
    [InlineData("Linkin Park - Numb ft. Somebody Live", "Linkin Park")]
    [InlineData("Linkin Park - Numb (Karaoke)", "Sing")]
    [InlineData("Linkin Park - Numb", "Karaoke Land")]
    [InlineData("Linkin Park - Numb (1 Hour)", "Someone")]
    [InlineData("Linkin Park - Numb Piano", "Someone")]
    [InlineData("Numb", "Someone")]
    [InlineData("Linkin Park", "Linkin Park")]
    public void A_changed_version_or_a_mashup_is_not_taken(string title, string channel) => Assert.Null(Best("Numb", "Linkin Park", Hit(title, channel)));

    [Theory]
    [InlineData(44)]
    [InlineData(901)]
    [InlineData(0)]
    public void A_clip_and_a_loop_are_not_the_song(int seconds) => Assert.Null(Best("Numb", "Linkin Park", Hit("Linkin Park - Numb", "Linkin Park", seconds)));

    [Fact]
    public void The_wanted_version_is_taken()
    {
        SearchHit[] hits = [Hit("Creep", "Radiohead - Topic"), Hit("Creep (Acoustic)", "Radiohead - Topic")];
        Assert.Equal("Creep (Acoustic)", Best("Creep - Acoustic", "Radiohead", hits));
        Assert.Equal("Creep", Best("Creep", "Radiohead", hits));
        Assert.Null(Best("Creep - Live", "Radiohead", hits));
    }

    [Theory]
    [InlineData("1979", "The Smashing Pumpkins", "The Smashing Pumpkins - 1979 (Official Music Video)", "The Smashing Pumpkins")]
    [InlineData("1979 - Remastered 2012", "The Smashing Pumpkins", "1979 (Remastered 2012)", "The Smashing Pumpkins - Topic")]
    [InlineData("Video Killed the Radio Star", "The Buggles", "The Buggles - Video Killed The Radio Star (Official Music Video)", "BugglesVEVO")]
    [InlineData("Live Forever", "Oasis", "Oasis - Live Forever (Official Video)", "Oasis")]
    [InlineData("Lightning Crashes", "Live", "Live - Lightning Crashes (Official Video)", "Live")]
    [InlineData("Dancing With Myself", "Billy Idol", "Billy Idol - Dancing With Myself (Official Music Video)", "Billy Idol")]
    [InlineData("Get Lucky", "Daft Punk", "Daft Punk - Get Lucky (Official Audio) ft. Pharrell Williams, Nile Rodgers", "Daft Punk")]
    [InlineData("Get Lucky", "Daft Punk", "Daft Punk ft. Pharrell Williams - Get Lucky", "Somebody")]
    [InlineData("Искала", "Земфира", "Земфира — Искала (Official Video)", "Земфира")]
    [InlineData("夜に駆ける", "YOASOBI", "YOASOBI「夜に駆ける」 Official Music Video", "Ayase / YOASOBI")]
    [InlineData("Halo", "Beyoncé", "Beyonce - Halo", "BeyoncéVEVO")]
    public void Unusual_titles_work(string title, string artist, string hit, string channel) => Assert.Equal(hit, Best(title, artist, Hit(hit, channel)));

    [Fact]
    public void The_same_title_by_someone_else_is_not_taken()
    {
        Assert.Null(Best("Hurt", "Johnny Cash", Hit("Hurt", "Nine Inch Nails - Topic"), Hit("Nine Inch Nails - Hurt", "Nine Inch Nails")));
        Assert.Null(Best("Time", "NF", Hit("Time", "Confetti"), Hit("Confetti - Time", "Confetti")));
        Assert.Null(Best("Time", "The Band", Hit("Time", "The Music Channel"))); // nothing is left of either name
        Assert.Null(Best("", "NF", Hit("NF", "NF")));
        Assert.Null(Best("Time", " ", Hit("Time", "NF")));
    }

    private static M3uEntry Song(string title, string artist = "Artist", string? album = null) => new("", false, title, artist, null) { Album = album };
    private static SearchOutcome Answer(string query) => new([Hit("Artist - " + query["Artist ".Length..], "Artist")], false);

    [Fact]
    public async Task Three_searches_at_most_at_once()
    {
        int now = 0, most = 0, reported = 0;
        var asked = new System.Collections.Concurrent.ConcurrentBag<string>();
        var found = await SongFinder.FindAsync([.. Enumerable.Range(0, 12).Select(i => Song("Song " + (char)('a' + i))), Song("SONG A", album: "Other")], async (query, ct) =>
        {
            asked.Add(query);
            lock (asked) most = Math.Max(most, ++now);
            await Task.Delay(20, ct);
            lock (asked) now--;
            return Answer(query);
        }, new Direct(n => { lock (asked) reported = Math.Max(reported, n); }), default);
        Assert.Equal((3, 12, 12, false), (most, asked.Count, found.Found.Count, found.Blocked)); // the same song is searched once
        Assert.Equal(12, reported);
        Assert.Equal("Artist - Song c", found.Found[SongFinder.Key(Song("Song c", album: "Any"))].Title);
    }

    private sealed class Direct(Action<int> report) : IProgress<int> { public void Report(int value) => report(value); }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Five_failures_in_a_row_stop_the_search(bool throws)
    {
        var asked = 0;
        var answered = new Counted(4); // the failures wait for the four answers: an answer that comes late rightly starts the count again
        var found = await SongFinder.FindAsync([.. Enumerable.Range(0, 60).Select(i => Song($"Song {i}"))], async (query, _) =>
        {
            if (Interlocked.Increment(ref asked) <= 4) return Answer(query);
            await answered.Reached;
            return throws ? throw new InvalidOperationException("no yt-dlp") : new SearchOutcome([], true);
        }, answered, default);
        Assert.True(found.Blocked);
        Assert.Equal(4, found.Found.Count);
        Assert.InRange(asked, 9, 12);
    }

    private sealed class Counted(int wanted) : IProgress<int>
    {
        private readonly TaskCompletionSource _reached = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task Reached => _reached.Task;
        public void Report(int value) { if (value >= wanted) _reached.TrySetResult(); }
    }

    [Fact]
    public async Task Single_failures_do_not_stop_the_search()
    {
        var asked = 0;
        var found = await SongFinder.FindAsync([.. Enumerable.Range(0, 30).Select(i => Song($"Song {i}"))], (query, _) =>
            Task.FromResult(Interlocked.Increment(ref asked) % 6 == 0 ? new SearchOutcome([], true) : Answer(query)), null, default);
        Assert.Equal((false, 25), (found.Blocked, found.Found.Count));
    }

    [Fact]
    public async Task Cancelling_returns_what_was_found()
    {
        using var stop = new CancellationTokenSource();
        var asked = 0;
        var found = await SongFinder.FindAsync([.. Enumerable.Range(0, 30).Select(i => Song($"Song {i}"))], async (query, ct) =>
        {
            if (Interlocked.Increment(ref asked) <= 2) return Answer(query);
            if (asked >= 5) stop.Cancel();
            await Task.Delay(-1, ct);
            return Answer(query);
        }, null, stop.Token);
        Assert.Equal((false, 2), (found.Blocked, found.Found.Count));
    }
}
