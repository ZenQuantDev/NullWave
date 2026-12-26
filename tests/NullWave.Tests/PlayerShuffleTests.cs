using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.Integration;
using NullWave.Services.Plugins;
using NullWave.Services.Security;
using NullWave.Services.SmartSorting;
using NullWave.ViewModels;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class PlayerShuffleTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static void Set(object o, string field, object? value) => o.GetType().GetField(field, Private)!.SetValue(o, value);
    private static T Get<T>(object o, string field) => (T)o.GetType().GetField(field, Private)!.GetValue(o)!;

    [Fact]
    public Task A_shuffled_song_that_cannot_fade_in_is_still_the_next_one() => WithPlayer(_ => { }, (player, _, playing, notHere) =>
    {
        Set(player, "_shuffleMode", ShuffleMode.Normal);

        CheckCrossfade(player);

        Assert.True(Get<bool>(player, "_hasTriggeredCrossfade"));
        Assert.Same(playing, player.CurrentTrack);
        Assert.Equal(notHere.Id, Get<List<Guid>>(player, "_playlistDeck")[Get<int>(player, "_playlistDeckPos")]);
    });

    [Fact]
    public Task A_cover_changed_while_the_song_plays_is_shown() => WithPlayer(_ => { }, (player, _, playing, notHere) =>
    {
        var current = typeof(PlayerViewModel).GetProperty(nameof(PlayerViewModel.CurrentTrack))!;
        current.SetValue(player, playing);
        playing.AlbumArtPath = "trimmed.jpg";
        Assert.Equal("trimmed.jpg", player.AlbumArtPath);

        current.SetValue(player, notHere);
        player.AlbumArtPath = "other.jpg";
        playing.AlbumArtPath = "later.jpg"; // no longer the playing song
        Assert.Equal("other.jpg", player.AlbumArtPath);
    });

    [Fact]
    public Task A_song_whose_file_is_gone_says_so() => WithPlayer(_ => { }, (player, _, _, _) =>
    {
        ToastService.Instance.ResetForTests();
        player.PlayTrack(new Track { Title = "On the stick", FilePath = Path.Combine(Path.GetTempPath(), "nw-pulled-out", "a.mp3"), Source = TrackSource.Local });
        var toast = Assert.Single(ToastService.Instance.ActiveToasts);
        Assert.Equal(("On the stick", LocalizationService.Instance["Files_FileMissing"]), (toast.Title, toast.Message));
        ToastService.Instance.ResetForTests();
    });

    [Fact]
    public Task A_song_whose_file_is_gone_shows_its_own_length() => WithPlayer(_ => { }, (player, _, _, _) =>
    {
        player.PlayTrack(new Track { Title = "On the stick", Duration = TimeSpan.FromMinutes(3), FilePath = Path.Combine(Path.GetTempPath(), "nw-pulled-out", "b.mp3"), Source = TrackSource.Local });
        Assert.Equal("03:00", player.DurationDisplay);
        ToastService.Instance.ResetForTests();
    });

    [Fact]
    public Task Shuffled_library_songs_that_cannot_fade_in_all_get_their_turn() => WithPlayer(_ => { }, (player, library, _, _) =>
    {
        var songs = Songs(8).Tracks.ToList(); // no files yet
        foreach (var song in songs) Assert.True(library.Add(song));
        try
        {
            Set(player, "_activePlaylist", null);
            Set(player, "_shuffleMode", ShuffleMode.Normal);
            var navigator = Get<PlaybackNavigator>(player, "_navigator");
            navigator.IsShuffle = true;
            var round = library.GetAll().Count(t => t.MediaType == MediaType.Music);
            var heard = new HashSet<Guid>();
            for (var i = 0; i < round; i++)
            {
                Set(player, "_hasTriggeredCrossfade", false);
                Set(player, "_durationCache", TimeSpan.FromSeconds(100));
                Set(player, "_durationCacheAt", Environment.TickCount64);
                CheckCrossfade(player);
                heard.Add(Next(player).Id);
            }
            Assert.Equal(round, heard.Count);
        }
        finally { foreach (var song in songs) library.Remove(song.Id); }
    });

    [Fact]
    public Task With_auto_play_off_only_a_song_queued_by_hand_follows() => WithPlayer(p => p.AutoPlayNext = false, (player, library, playing, next) =>
    {
        library.FillQueue([next]); // put there by the app
        CheckCrossfade(player);
        typeof(PlayerViewModel).GetMethod("OnTrackFinished", Private)!.Invoke(player, null);
        Assert.False(Get<bool>(player, "_hasTriggeredCrossfade"));
        Assert.Equal(0, Get<long>(player, "_lastNavigationAt")); // "next" was never asked for
        Assert.Same(playing, player.CurrentTrack);

        playing.MediaType = MediaType.Audiobook; // the chapters of a book go on
        Assert.False((bool)typeof(PlayerViewModel).GetProperty("StopsAtEnd", Private)!.GetValue(player)!);
        playing.MediaType = MediaType.Music;

        Get<List<QueueEntry>>(library, "_queue").Insert(0, new QueueEntry(next, IsManual: true));
        CheckCrossfade(player);
        Assert.True(Get<bool>(player, "_hasTriggeredCrossfade"));
    });

    [Fact]
    public Task A_clock_that_jumped_back_does_not_block_the_player() => WithPlayer(_ => { }, (player, _, playing, _) =>
    {
        // The song started 5 seconds ago; since then the computer's clock was set back by 4 hours.
        Set(player, "_trackStartTime", DateTime.UtcNow.AddHours(4));
        Set(player, "_trackStartedAt", Environment.TickCount64 - 5000);

        typeof(PlayerViewModel).GetMethod("RecordSkipIfEarly", Private)!.Invoke(player, null);
        Assert.Equal(1, playing.SkipCount);

        var session = Get<Guid>(player, "_playSessionId");
        player.PlayTrack(playing);
        Assert.NotEqual(session, Get<Guid>(player, "_playSessionId")); // the click was not taken for a double click
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Next_plays_every_song_of_a_playlist_once(bool shuffled) => WithPlayer(p => p.QueueAutoFillSize = 5, (player, library, _, _) =>
    {
        var list = Songs(12);
        if (shuffled) Set(player, "_shuffleMode", ShuffleMode.Normal);
        player.PlayPlaylist(list);
        var heard = new List<Guid> { player.CurrentTrack!.Id };
        for (var i = 1; i < list.Tracks.Count; i++)
        {
            Assert.Equal(library.GetQueue().Count, library.GetQueue().Select(e => e.Track.Id).Distinct().Count());
            heard.Add(Next(player).Id);
        }

        Assert.Equal(list.Tracks.Count, heard.Distinct().Count());
        if (!shuffled) { Assert.Equal(list.Tracks.Select(t => t.Id), heard); return; }
        var last = player.CurrentTrack!.Id;
        Assert.NotEqual(last, Next(player).Id); // a new round, not the same song again
        Set(player, "_lastNavigationAt", 0L);
        typeof(PlayerViewModel).GetMethod("PlayPrevious", Private)!.Invoke(player, null);
        Assert.Equal(last, player.CurrentTrack!.Id); // back to what was really heard
    });

    [Fact]
    public Task A_song_queued_by_hand_plays_next_and_the_list_goes_on_where_it_was() => WithPlayer(p => p.QueueAutoFillSize = 5, (player, library, _, _) =>
    {
        var list = Songs(12);
        foreach (var t in list.Tracks) library.Add(t);
        player.PlayPlaylist(list);

        library.AddToQueue(list.Tracks[4].Id); // the app had it lined up already
        Assert.Single(library.GetQueue(), e => e.Track.Id == list.Tracks[4].Id);
        library.AddToQueue(list.Tracks[9].Id);
        Assert.Equal(new[] { 4, 9, 1, 2, 3, 5 }, Enumerable.Range(0, 6).Select(_ => list.Tracks.IndexOf(Next(player))));
        foreach (var t in list.Tracks) library.Remove(t.Id);
    });

    private static void Jobs() => Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    private static void Rebuild(PlayerViewModel p) => typeof(PlayerViewModel).GetMethod("RebuildAutoQueue", Private)!.Invoke(p, null);
    private static string Places(LibraryService l, IList<Track> songs) => string.Join(",", l.GetQueue().Select(e => songs.IndexOf(e.Track)));
    private static void Previous(PlayerViewModel p) { Set(p, "_lastNavigationAt", 0L); typeof(PlayerViewModel).GetMethod("PlayPrevious", Private)!.Invoke(p, null); }

    [Fact]
    public Task A_song_added_to_the_playing_playlist_keeps_a_queue_arranged_by_hand() => WithPlayer(p => p.QueueAutoFillSize = 20, (player, library, _, _) =>
    {
        var list = Songs(10); var songs = list.Tracks.ToList(); player.PlayPlaylist(list);
        library.RemoveFromQueue(library.GetQueue()[2]); // song 3
        library.MoveQueueItem(6, 0);
        var before = Places(library, songs);
        var added = new Track { Title = "New" }; list.Tracks.Add(added); songs.Add(added); Jobs();
        Assert.Equal(before + ",10", Places(library, songs));
    });

    [Fact]
    public Task A_song_taken_out_of_the_playing_playlist_keeps_a_queue_arranged_by_hand() => WithPlayer(p => p.QueueAutoFillSize = 20, (player, library, _, _) =>
    {
        var list = Songs(10); var songs = list.Tracks.ToList(); player.PlayPlaylist(list);
        library.MoveQueueItem(7, 0); // 8,1,2,3,4,5,6,7,9
        list.Tracks.RemoveAt(5); Jobs();
        Assert.Equal("8,1,2,3,4,6,7,9", Places(library, songs));
    });

    [Fact]
    public Task Removing_the_playing_song_loses_none_when_the_queue_was_arranged_by_hand() => WithPlayer(p => p.QueueAutoFillSize = 20, (player, library, _, _) =>
    {
        var list = Songs(10); var songs = list.Tracks.ToList(); player.PlayPlaylist(list);
        library.MoveQueueItem(7, 0);
        list.Tracks.RemoveAt(0); Jobs();
        Assert.Equal(Enumerable.Range(1, 9), Heard(player, songs).Order());
    });

    [Fact]
    public Task Removing_the_playing_song_skips_none_when_the_queue_was_cleared() => WithPlayer(p => p.QueueAutoFillSize = 20, (player, library, _, _) =>
    {
        var list = Songs(6); var songs = list.Tracks.ToList(); player.PlayPlaylist(list, songs[1]);
        library.ClearQueue();
        list.Tracks.RemoveAt(1); Jobs();
        Assert.Equal([2, 3, 4, 5], Heard(player, songs));
    });

    [Fact]
    public Task After_the_playing_song_was_removed_the_list_goes_on_in_its_place_when_shuffle_ends() => WithPlayer(p => p.QueueAutoFillSize = 20, (player, library, _, _) =>
    {
        var list = Songs(40); var songs = list.Tracks.ToList(); player.PlayPlaylist(list, songs[3]);
        list.Tracks.RemoveAt(3); Jobs();
        Set(player, "_shuffleMode", ShuffleMode.Normal); Rebuild(player);
        Set(player, "_shuffleMode", ShuffleMode.Off); Rebuild(player);
        Assert.Equal(4, songs.IndexOf(Next(player)));
    });

    [Fact]
    public Task Moving_the_next_song_to_the_end_after_the_playing_one_was_removed_skips_none() => WithPlayer(p => p.QueueAutoFillSize = 20, (player, library, _, _) =>
    {
        var list = Songs(8); var songs = list.Tracks.ToList(); player.PlayPlaylist(list, songs[1]);
        list.Tracks.RemoveAt(1); Jobs();
        list.Tracks.Move(1, 6); Jobs(); // song 2 to the end
        Assert.Equal([3, 4, 5, 6, 7, 2], Heard(player, songs));
    });

    [Fact]
    public Task Without_automatic_queue_songs_the_list_goes_on_after_the_playing_and_earlier_songs_were_removed() => WithPlayer(p => p.QueueAutoFillSize = 0, (player, library, _, _) =>
    {
        var list = Songs(6); var songs = list.Tracks.ToList(); player.PlayPlaylist(list, songs[2]);
        foreach (var i in new[] { 2, 0, 1 }) list.Tracks.Remove(songs[i]);
        Jobs();
        Assert.Equal([3, 4, 5], Heard(player, songs));
    });

    [Theory, InlineData(true), InlineData(false)]
    public Task Songs_taken_out_of_a_playlist_are_not_played_from_it_or_its_sorted_copy(bool own) => WithPlayer(p => p.QueueAutoFillSize = 20, (player, library, _, _) =>
    {
        var list = Songs(6); var songs = list.Tracks.ToList(); player.PlayPlaylist(list, songs[1]);
        foreach (var i in new[] { 0, 1, 3 }) { if (own) list.Tracks.Remove(songs[i]); player.ForgetTracksFrom(list.Id, [songs[i].Id]); }
        Jobs();
        Assert.Equal([2, 4, 5], Heard(player, songs));
    });

    [Fact]
    public Task Previous_at_the_start_of_a_new_shuffled_round_queues_no_song_twice() => WithPlayer(p => p.QueueAutoFillSize = 20, (player, library, _, _) =>
    {
        var list = Songs(3); Set(player, "_shuffleMode", ShuffleMode.Normal); player.PlayPlaylist(list);
        Next(player); Next(player); Previous(player);
        var ids = library.GetQueue().Select(e => e.Track.Title).ToList();
        Assert.True(ids.Count == ids.Distinct().Count(), string.Join(",", ids));
    });

    [Fact]
    public Task A_song_added_while_shuffled_plays_in_this_round() => WithPlayer(p => p.QueueAutoFillSize = 20, (player, library, _, _) =>
    {
        var list = Songs(5); var songs = list.Tracks.ToList(); Set(player, "_shuffleMode", ShuffleMode.Normal); player.PlayPlaylist(list);
        var added = new Track { Title = "New" }; list.Tracks.Add(added); songs.Add(added); Jobs();
        var heard = Enumerable.Range(0, 5).Select(_ => songs.IndexOf(Next(player))).ToList();
        Assert.Contains(5, heard);
    });

    [Fact]
    public Task A_song_removed_and_put_back_while_shuffled_plays_in_this_round() => WithPlayer(p => p.QueueAutoFillSize = 20, (player, library, _, _) =>
    {
        var list = Songs(6); var songs = list.Tracks.ToList(); Set(player, "_shuffleMode", ShuffleMode.Normal); player.PlayPlaylist(list);
        var t = songs[3]; list.Tracks.Remove(t); Jobs(); list.Tracks.Insert(3, t); Jobs();
        Assert.Contains(3, Enumerable.Range(0, 5).Select(_ => songs.IndexOf(Next(player))).ToList());
    });

    [Fact]
    public Task Removing_all_songs_not_dealt_yet_queues_no_song_twice() => WithPlayer(p => p.QueueAutoFillSize = 20, (player, library, _, _) =>
    {
        var list = Songs(30); Set(player, "_shuffleMode", ShuffleMode.Normal); player.PlayPlaylist(list);
        var waiting = library.GetQueue().Select(e => e.Track.Id).ToHashSet();
        foreach (var t in list.Tracks.Where(t => !waiting.Contains(t.Id) && t.Id != player.CurrentTrack!.Id).ToList()) list.Tracks.Remove(t);
        Jobs(); Next(player); Next(player);
        var ids = library.GetQueue().Select(e => e.Track.Title).ToList();
        Assert.True(ids.Count == ids.Distinct().Count(), string.Join(",", ids));
    });

    [Fact]
    public Task An_emptied_playlist_does_not_fill_the_queue_from_the_library() => WithPlayer(p => p.QueueAutoFillSize = 20, (player, library, _, _) =>
    {
        var other = Songs(3); foreach (var t in other.Tracks) library.Add(t);
        var list = new Playlist { Name = "One" }; list.Tracks.Add(new Track { Title = "Only" });
        player.PlayPlaylist(list);
        Assert.Empty(library.GetQueue());
        list.Tracks.RemoveAt(0); Jobs();
        var q = library.GetQueue().Select(e => e.Track.Title).ToList();
        foreach (var t in other.Tracks) library.Remove(t.Id);
        Assert.True(q.Count == 0, string.Join(",", q));
    });

    [Fact]
    public Task A_playlist_whose_first_song_still_downloads_leaves_the_playing_one() => WithPlayer(p => p.QueueAutoFillSize = 1, (player, library, _, _) =>
    {
        var a = Songs(5); var songs = a.Tracks.ToList(); var b = Songs(3);
        b.Tracks[0].Url = "https://example.org/x";
        player.PlayPlaylist(a);
        Get<HashSet<string>>(Get<DownloadService>(player, "_download"), "_activeDownloads").Add("https://example.org/x");
        player.PlayPlaylist(b);
        Assert.Same(songs[0], player.CurrentTrack);
        Assert.Equal([1, 2, 3, 4], Heard(player, songs));
    });

    [Fact]
    public Task Previous_during_a_crossfade_goes_back_one_song() => WithPlayer(p => p.QueueAutoFillSize = 20, (player, library, _, _) =>
    {
        var f = Path.GetTempFileName();
        var list = Songs(5); foreach (var t in list.Tracks) t.FilePath = f;
        var songs = list.Tracks.ToList(); Set(player, "_shuffleMode", ShuffleMode.Normal); player.PlayPlaylist(list);
        var one = player.CurrentTrack; var two = Next(player);
        Set(player, "_durationCache", TimeSpan.FromSeconds(100)); Set(player, "_durationCacheAt", Environment.TickCount64);
        CheckCrossfade(player);
        Assert.NotSame(two, player.CurrentTrack);
        var three = player.CurrentTrack;
        Previous(player);
        Assert.Same(two, player.CurrentTrack);
        Assert.Same(three, Next(player));
        File.Delete(f);
    });

    [Theory]
    [InlineData("queued", new[] { 3, 1, 2 })]  // queued by hand: heard there, not again in its place
    [InlineData("moved", new[] { 3, 1, 2 })]   // moved up in the queue
    [InlineData("removed", new[] { 1, 2 })]    // taken out of the queue: it does not come back
    public Task The_last_song_of_a_playlist_plays_at_most_once(string how, int[] expected) => WithPlayer(p => p.QueueAutoFillSize = 20, (player, library, _, _) =>
    {
        var list = Songs(4); var songs = list.Tracks.ToList(); foreach (var t in songs) library.Add(t);
        try
        {
            player.PlayPlaylist(list);
            if (how == "queued") library.AddToQueue(songs[3].Id);
            else if (how == "moved") library.MoveQueueItem(2, 0);
            else library.RemoveFromQueue(library.GetQueue()[2]);
            Assert.Equal(expected, Heard(player, songs));
        }
        finally { foreach (var t in songs) library.Remove(t.Id); }
    });

    [Theory, InlineData(0), InlineData(2)]
    public Task A_song_queued_by_hand_from_further_down_is_passed_over_when_the_list_gets_there(int autoFill) => WithPlayer(p => p.QueueAutoFillSize = autoFill, (player, library, _, _) =>
    {
        var list = Songs(6); var songs = list.Tracks.ToList(); foreach (var t in songs) library.Add(t);
        try
        {
            player.PlayPlaylist(list);
            library.AddToQueue(songs[4].Id);
            Assert.Equal([4, 1, 2, 3, 5], Heard(player, songs));
        }
        finally { foreach (var t in songs) library.Remove(t.Id); }
    });

    [Fact]
    public Task Repeat_all_brings_back_a_song_taken_out_of_the_queue_in_the_next_round() => WithPlayer(p => p.QueueAutoFillSize = 20, (player, library, _, _) =>
    {
        var list = Songs(3); var songs = list.Tracks.ToList();
        Get<PlaybackNavigator>(player, "_navigator").RepeatMode = RepeatMode.All;
        player.PlayPlaylist(list);
        library.RemoveFromQueue(library.GetQueue()[1]); // song 2
        Assert.Equal([1, 0, 1, 2], Enumerable.Range(0, 4).Select(_ => songs.IndexOf(Next(player))));
    });

    [Fact]
    public Task A_song_clicked_again_starts_the_list_anew_from_there() => WithPlayer(p => p.QueueAutoFillSize = 20, (player, library, _, _) =>
    {
        var list = Songs(4); var songs = list.Tracks.ToList(); player.PlayPlaylist(list);
        library.RemoveFromQueue(library.GetQueue()[1]); // song 2
        Next(player); Next(player);
        player.PlayTrack(songs[0]);
        Assert.Equal([1, 2, 3], Heard(player, songs));
    });

    [Fact]
    public Task A_song_queued_by_hand_from_earlier_in_the_library_does_not_start_those_songs_over() => WithPlayer(p => p.QueueAutoFillSize = 20, (player, library, _, _) =>
    {
        var songs = Songs(6).Tracks.ToList(); foreach (var t in songs) library.Add(t);
        try
        {
            player.PlayFromLibrary(songs[3]);
            library.AddToQueue(songs[1].Id);
            Assert.Equal([1, 4, 5], Heard(player, songs).Where(i => i >= 0));
        }
        finally { foreach (var t in songs) library.Remove(t.Id); }
    });

    [Theory]
    [InlineData(0, 4, "2,3,4,5,1,6,7")]  // the next song dragged to the end
    [InlineData(4, 0, "5,1,2,3,4,6,7")]  // the last one dragged to the top
    [InlineData(4, -1, "1,2,3,4,6,7,8")] // the last one taken out
    public Task A_queue_change_in_library_order_replays_nothing(int from, int to, string expected) => WithPlayer(p => p.QueueAutoFillSize = 5, (player, library, _, _) =>
    {
        var songs = Songs(12).Tracks.ToList(); foreach (var t in songs) library.Add(t);
        try
        {
            player.PlayFromLibrary(songs[0]);
            Call(player, "RebuildAutoQueue");
            if (to < 0) library.RemoveFromQueue(library.GetQueue()[from]);
            else library.MoveQueueItem(from, to);
            Assert.Equal(expected, string.Join(",", Heard(player, songs).Take(7)));
        }
        finally { foreach (var t in songs) library.Remove(t.Id); }
    });

    [Fact]
    public Task A_cleared_queue_goes_on_after_the_song_queued_by_hand() => WithPlayer(p => p.QueueAutoFillSize = 5, (player, library, _, _) =>
    {
        var songs = Songs(30).Tracks.ToList(); foreach (var t in songs) library.Add(t);
        try
        {
            player.PlayFromLibrary(songs[0]);
            Call(player, "RebuildAutoQueue");
            foreach (var entry in library.GetQueue().ToList()) library.RemoveFromQueue(entry);
            library.AddToQueue(songs[2].Id);
            Assert.Equal([2, 3, 4], Heard(player, songs).Take(3));
        }
        finally { foreach (var t in songs) library.Remove(t.Id); }
    });

    [Fact]
    public Task Previous_does_not_bring_back_a_song_taken_out_of_the_queue() => WithPlayer(p => p.QueueAutoFillSize = 20, (player, library, _, _) =>
    {
        var list = Songs(6); var songs = list.Tracks.ToList(); player.PlayPlaylist(list);
        library.RemoveFromQueue(library.GetQueue()[2]); // song 3
        Next(player); Next(player);
        Previous(player);
        Assert.Same(songs[1], player.CurrentTrack);
        Assert.Equal([2, 4, 5], Heard(player, songs));
    });

    [Theory, InlineData(true), InlineData(false)]
    public Task A_move_or_a_put_back_in_the_playing_playlist_keeps_a_queue_arranged_by_hand(bool move) => WithPlayer(p => p.QueueAutoFillSize = 20, (player, library, _, _) =>
    {
        var list = Songs(8); var songs = list.Tracks.ToList(); player.PlayPlaylist(list);
        library.MoveQueueItem(6, 0); // 7,1,2,3,4,5,6
        if (move) list.Tracks.Move(2, 5);
        else { list.Tracks.Remove(songs[3]); Jobs(); list.Tracks.Insert(3, songs[3]); }
        Jobs();
        Assert.Equal("7,1,2,3,4,5,6", Places(library, songs));
    });

    [Fact]
    public Task A_song_added_to_the_playlist_reaches_the_queue_while_a_sorted_page_of_it_plays() => WithPlayer(p => p.QueueAutoFillSize = 20, (player, library, _, _) =>
    {
        using var db = new DatabaseService();
        var playlists = new PlaylistService(db, library);
        playlists.TracksPutIn += player.AddedToList; // as the window wires it
        var songs = Songs(4).Tracks.ToList(); foreach (var t in songs) library.Add(t);
        var real = playlists.Create($"Sorted {Guid.NewGuid():N}");
        try
        {
            playlists.AddTracks(real.Id, songs.Take(2));
            player.PlayPlaylist(new Playlist { Id = real.Id, Name = real.Name, Tracks = new(real.Tracks.Reverse()) });
            playlists.AddTrack(real.Id, songs[2]);
            playlists.AddTracks(real.Id, [songs[3]]);
            Jobs();
            Assert.Equal("0,2,3", Places(library, songs));
        }
        finally
        {
            playlists.Remove(real.Id);
            foreach (var t in songs) library.Remove(t.Id);
        }
    });

    [Fact]
    public Task After_the_playing_playlist_was_emptied_Next_stays() => WithPlayer(p => p.QueueAutoFillSize = 20, (player, library, _, _) =>
    {
        var other = Songs(3); foreach (var t in other.Tracks) library.Add(t);
        try
        {
            var list = new Playlist { Name = "One" }; list.Tracks.Add(other.Tracks[0]); // the library goes on after it
            player.PlayPlaylist(list);
            var only = player.CurrentTrack;
            list.Tracks.RemoveAt(0); Jobs();
            Assert.Same(only, Next(player));
        }
        finally { foreach (var t in other.Tracks) library.Remove(t.Id); }
    });

    // The songs heard with Next until nothing new comes, as places in the original list.
    private static List<int> Heard(PlayerViewModel player, IList<Track> songs)
    {
        var heard = new List<int>();
        for (var before = player.CurrentTrack; !ReferenceEquals(Next(player), before) && heard.Count < 60; before = player.CurrentTrack) heard.Add(songs.IndexOf(player.CurrentTrack!));
        return heard;
    }

    [Theory]
    [InlineData(20, 39)] // the last one waiting in the queue goes to the end
    [InlineData(30, 1)]
    public Task Moving_a_song_in_the_playing_playlist_loses_none(int from, int to) => WithPlayer(p => p.QueueAutoFillSize = 20, (player, _, _, _) =>
    {
        var list = Songs(40);
        var songs = list.Tracks.ToList();
        player.PlayPlaylist(list);
        list.Tracks.Move(from, to);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.Equal(list.Tracks.Skip(1).Select(t => songs.IndexOf(t)), Heard(player, songs));
    });

    [Fact]
    public Task A_song_taken_out_of_the_playing_playlist_does_not_play_or_end_it() => WithPlayer(p => p.QueueAutoFillSize = 20, (player, _, _, _) =>
    {
        var list = Songs(6);
        var songs = list.Tracks.ToList();
        player.PlayPlaylist(list);
        list.Tracks.RemoveAt(1);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.Equal([2, 3, 4, 5], Heard(player, songs));
    });

    [Theory]
    [InlineData(true)]  // the playlist itself, changed before the player hears of it
    [InlineData(false)] // a copy of what a page showed
    public Task Removing_the_playing_song_and_earlier_ones_goes_on_with_the_next(bool ownList) => WithPlayer(p => p.QueueAutoFillSize = 20, (player, library, _, _) =>
    {
        var list = Songs(8);
        var songs = list.Tracks.ToList();
        player.PlayPlaylist(list, songs[3]);
        int[] gone = [0, 1, 3];
        if (ownList) foreach (var i in gone) list.Tracks.Remove(songs[i]);
        foreach (var i in gone) player.ForgetTrack(songs[i].Id);
        Assert.Equal([4, 5, 6, 7], Heard(player, songs));
    });

    [Fact]
    public Task Songs_removed_and_merged_together_leave_the_right_ones_to_play() => WithPlayer(p => p.QueueAutoFillSize = 20, (player, library, _, _) =>
    {
        var list = Songs(10);
        var songs = list.Tracks.ToList();
        player.PlayPlaylist(list, songs[4]);
        var kept = new Track { Title = "Kept" };
        player.ForgetTracks([(songs[1].Id, null), (songs[6].Id, kept), (songs[6].Id, null), (songs[8].Id, null), (songs[2].Id, songs[9]), (songs[2].Id, null), (Guid.NewGuid(), null)]); Jobs();
        Assert.Equal([songs[0], songs[3], songs[4], songs[5], kept, songs[7], songs[9]], list.Tracks);
        Assert.Equal([songs[5], kept, songs[7], songs[9]], Enumerable.Range(0, 4).Select(_ => Next(player)!));
    });

    [Fact]
    public Task A_song_listed_twice_leaves_no_copy_to_play_after_a_merge() => WithPlayer(p => p.QueueAutoFillSize = 20, (player, _, _, _) =>
    {
        var list = Songs(4);
        var songs = list.Tracks.ToList();
        list.Tracks.Add(songs[1]);
        player.PlayPlaylist(list, songs[0]);
        var kept = new Track { Title = "Kept" };
        player.ForgetTracks([(songs[1].Id, kept), (songs[1].Id, null)]); Jobs();
        Assert.Equal([songs[0], kept, songs[2], songs[3]], list.Tracks);
    });

    [Fact]
    public Task Merging_the_playing_song_into_a_later_one_skips_nothing() => WithPlayer(p => p.QueueAutoFillSize = 20, (player, _, _, _) =>
    {
        var list = Songs(6);
        var songs = list.Tracks.ToList();
        player.PlayPlaylist(list, songs[1]);
        player.ForgetTrack(songs[1].Id, songs[4]);
        player.ForgetTrack(songs[1].Id);
        Assert.Equal([2, 3, 4, 5], Heard(player, songs));
    });

    [Fact]
    public Task Next_after_Previous_returns_to_the_shuffled_songs_that_were_left() => WithPlayer(p => p.QueueAutoFillSize = 5, (player, _, _, _) =>
    {
        void Previous() { Set(player, "_lastNavigationAt", 0L); typeof(PlayerViewModel).GetMethod("PlayPrevious", Private)!.Invoke(player, null); }
        var list = Songs(9);
        Set(player, "_shuffleMode", ShuffleMode.Normal);
        player.PlayPlaylist(list);
        var a = Next(player); var b = Next(player); var c = Next(player);
        Previous(); Previous();
        Assert.Same(a, player.CurrentTrack);
        var rest = Enumerable.Range(0, 7).Select(_ => Next(player)).ToList();
        Assert.Equal([b, c], rest.Take(2));
        Assert.Equal(7, rest.Distinct().Count());
    });

    [Fact]
    public Task A_song_that_cannot_fade_in_is_the_next_one_after_the_last_with_repeat_all() => WithPlayer(p => p.QueueAutoFillSize = 20, (player, _, _, _) =>
    {
        var list = Songs(3);
        Get<PlaybackNavigator>(player, "_navigator").RepeatMode = RepeatMode.All;
        player.PlayPlaylist(list, list.Tracks[2]);
        Set(player, "_nothingLoaded", false); // as if its file were there and playing
        Set(player, "_durationCache", TimeSpan.FromSeconds(100));
        Set(player, "_durationCacheAt", Environment.TickCount64);
        CheckCrossfade(player);
        Assert.True(Get<bool>(player, "_hasTriggeredCrossfade"));
        Assert.Same(list.Tracks[0], Next(player));
    });

    [Fact]
    public Task Shuffle_switched_on_during_a_song_queued_by_hand_leaves_out_the_one_just_heard() => WithPlayer(p => p.QueueAutoFillSize = 20, (player, library, _, visitor) =>
    {
        var list = Songs(6);
        player.PlayPlaylist(list);
        Get<List<QueueEntry>>(library, "_queue").Insert(0, new QueueEntry(visitor, IsManual: true));
        Assert.Same(visitor, Next(player));
        Set(player, "_shuffleMode", ShuffleMode.Normal);
        typeof(PlayerViewModel).GetMethod("RebuildAutoQueue", Private)!.Invoke(player, null);
        Assert.DoesNotContain(list.Tracks[0].Id, library.GetQueue().Select(e => e.Track.Id));
    });

    [Fact]
    public Task The_list_survives_a_removed_first_song_and_a_merged_one() => WithPlayer(p => p.QueueAutoFillSize = 0, (player, _, _, _) =>
    {
        var list = Songs(4);
        var second = list.Tracks[1];
        player.PlayPlaylist(list);
        player.ForgetTrack(list.Tracks[0].Id);
        Assert.Same(second, Next(player));

        var kept = new Track { Title = "Kept" };
        player.ForgetTrack(list.Tracks[1].Id, kept);
        Assert.Same(kept, Next(player));
    });

    [Fact]
    public Task A_play_is_saved_once_and_gets_its_final_seconds() => WithPlayer(_ => { }, (player, library, playing, _) =>
    {
        ClearRows();
        library.Add(playing);
        try
        {
            Set(player, "_heardSeconds", 31d);
            Call(player, "CheckPlayRecorded"); Call(player, "CheckPlayRecorded");
            Assert.Equal(31, Assert.Single(Rows()).Seconds);
            Set(player, "_heardSeconds", 95d);
            Call(player, "ResetHeard"); // the next song starts, also at a crossfade
            Assert.Equal(95, Assert.Single(Rows()).Seconds);
            Assert.Null(Get<string?>(player, "_openPlay"));
        }
        finally { library.Remove(playing.Id); }
    });

    [Fact]
    public Task Closing_NullWave_saves_the_seconds_of_the_running_song() => WithPlayer(_ => { }, (player, library, playing, _) =>
    {
        ClearRows();
        library.Add(playing);
        try
        {
            Set(player, "_heardSeconds", 31d);
            Call(player, "CheckPlayRecorded");
            Set(player, "_heardSeconds", 60d);
            Call(player, "StopListeningTracking");
            Assert.Equal(60, Assert.Single(Rows()).Seconds);
        }
        finally { library.Remove(playing.Id); }
    });

    [Fact]
    public Task A_repeated_song_gives_one_row_per_play() => WithPlayer(_ => { }, (player, library, playing, _) =>
    {
        ClearRows();
        library.Add(playing);
        try
        {
            foreach (var seconds in new[] { 40d, 70d })
            {
                Set(player, "_playRecorded", false); // as PlayTrack does when the song starts again
                Set(player, "_heardSeconds", 31d);
                Call(player, "CheckPlayRecorded");
                Set(player, "_heardSeconds", seconds);
                Call(player, "FinishCurrentTrack");
                Call(player, "ResetHeard");
            }
            Assert.Equal([40d, 70d], Rows().Select(r => r.Seconds).Order());
            Assert.Equal(2, playing.PlayCount);
        }
        finally { library.Remove(playing.Id); }
    });

    [Fact]
    public Task A_song_that_is_only_counted_at_its_end_is_saved_too() => WithPlayer(_ => { }, (player, library, playing, _) =>
    {
        ClearRows();
        library.Add(playing);
        try
        {
            Set(player, "_heardSeconds", 29d);
            Set(player, "_heardFrom", 0.98f); // the last report came 2 s before the end
            Call(player, "FinishCurrentTrack");
            Assert.Equal(31, Assert.Single(Rows()).Seconds, 0.01);
            Assert.Null(Get<string?>(player, "_openPlay"));
        }
        finally { library.Remove(playing.Id); }
    });

    // The first song (100 s) ends at 60 s and overlaps 2 s with the second one, which starts at 5 s.
    private static Task WithPair(Action<Preferences> setup, Action<PlayerViewModel, LibraryService, Track, Track> test) => WithPlayer(setup, (player, library, a, b) =>
    {
        var (shown, file) = (DevMode.ShowFutureFeatures, Path.GetTempFileName());
        using var db = new DatabaseService();
        DevMode.ShowFutureFeatures = true;
        (a.FilePath, a.Duration, b.FilePath, b.Duration) = (file, TimeSpan.FromSeconds(100), file, TimeSpan.FromSeconds(200));
        library.Add(a); // the file of b is the same one, which the library would not take
        try
        {
            player.Transitions = new TransitionService(db, library);
            player.Transitions.Save(a, b, new Transition(TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(2)));
            test(player, library, a, b);
        }
        finally
        {
            DevMode.ShowFutureFeatures = shown;
            library.Remove(a.Id);
            File.Delete(file);
        }
    });

    private static Track At(PlayerViewModel player, double seconds)
    {
        Set(player, "_durationCacheAt", Environment.TickCount64);
        typeof(PlayerViewModel).GetMethod("CheckCrossfade", Private)!.Invoke(player, [(float)(seconds / 100)]);
        return player.CurrentTrack!;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)] // crossfade and gapless off: the pair still counts
    public Task A_pair_changes_the_song_early(bool crossfade) => WithPair(p => (p.CrossfadeEnabled, p.GaplessEnabled) = (crossfade, false), (player, _, a, b) =>
    {
        Assert.Same(a, At(player, 57.9));
        Assert.Same(b, At(player, 58.1));
    });

    [Fact]
    public Task A_pair_that_starts_as_late_as_possible_still_counts() => WithPair(_ => { }, (player, _, a, b) =>
    {
        player.Transitions!.Save(a, b, new Transition(TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(200), TimeSpan.FromSeconds(2)));
        b.Duration = TimeSpan.FromSeconds(199.5); // the same file, measured again
        Assert.Same(b, At(player, 58.1));
    });

    [Fact]
    public Task A_pair_over_half_of_a_short_song_still_counts_when_it_is_measured_a_hair_shorter() => WithPair(p => (p.CrossfadeEnabled, p.GaplessEnabled) = (false, false), (player, _, a, b) =>
    {
        a.Duration = TimeSpan.FromSeconds(20);
        player.Transitions!.Save(a, b, new Transition(TimeSpan.FromSeconds(20), TimeSpan.Zero, TimeSpan.FromSeconds(10)));
        Set(player, "_durationCache", TimeSpan.FromSeconds(19.9));
        Assert.Same(b, At(player, 52)); // per cent of the song
    });

    [Fact]
    public Task A_pair_wins_over_the_album_rule() => WithPair(_ => { }, (player, _, a, b) =>
    {
        (a.Album, a.TrackNumber, b.Album, b.TrackNumber) = ("Live", 1, "Live", 2);
        Assert.Same(b, At(player, 58.1));
    });

    [Fact]
    public Task Jumping_past_the_end_of_a_pair_changes_at_once() => WithPair(_ => { }, (player, _, _, b) => Assert.Same(b, At(player, 80)));

    [Fact]
    public Task Another_next_song_uses_no_pair() => WithPair(_ => { }, (player, library, a, _) =>
    {
        Get<List<QueueEntry>>(library, "_queue").Insert(0, new QueueEntry(new Track { Title = "Other", FilePath = a.FilePath, Duration = TimeSpan.FromSeconds(200) }, IsManual: true));
        Assert.Same(a, At(player, 58.1));
        Assert.Equal("Other", At(player, 99).Title); // the general crossfade
    });

    [Fact]
    public Task Repeating_a_song_uses_no_pair() => WithPair(_ => { }, (player, _, a, _) =>
    {
        Get<PlaybackNavigator>(player, "_navigator").RepeatMode = RepeatMode.One;
        Assert.Same(a, At(player, 58.1));
    });

    [Fact]
    public Task Heard_seconds_do_not_count_what_a_pair_cut_off() => WithPair(_ => { }, (player, _, _, b) =>
    {
        ClearRows();
        Set(player, "_heardSeconds", 58d);
        Call(player, "CheckPlayRecorded");
        Assert.Same(b, At(player, 58.1));
        Assert.Equal(60, Assert.Single(Rows()).Seconds, 0.01); // and the 2 s of the overlap
    });

    [Fact]
    public Task A_pair_whose_next_song_cannot_be_opened_plays_the_first_to_its_end() => WithPair(_ => { }, (player, _, a, b) =>
    {
        b.FilePath = Path.Combine(Path.GetTempPath(), "nw-pulled-out", "b.mp3");
        Assert.Same(a, At(player, 58.1));
        Assert.Same(a, At(player, 99));
        Assert.False(Get<bool>(player, "_isCrossfading"));
    });

    private static void Call(PlayerViewModel player, string method) => typeof(PlayerViewModel).GetMethod(method, Private)!.Invoke(player, null);

    private static List<PlayRecord> Rows()
    {
        using var db = new SQLite.SQLiteConnection(NullWavePaths.DatabasePath);
        return db.Table<PlayRecord>().ToList();
    }

    private static void ClearRows()
    {
        using var db = new SQLite.SQLiteConnection(NullWavePaths.DatabasePath);
        db.DeleteAll<PlayRecord>();
    }

    private static Playlist Songs(int count)
    {
        var list = new Playlist { Name = "List" };
        for (var i = 0; i < count; i++) list.Tracks.Add(new Track { Title = $"Song {i}", Artist = $"Artist {i}" });
        return list;
    }

    private static Track Next(PlayerViewModel player)
    {
        Set(player, "_lastNavigationAt", 0L); // two presses this close together count as one
        typeof(PlayerViewModel).GetMethod("PlayNext", Private)!.Invoke(player, null);
        return player.CurrentTrack!;
    }

    private static void CheckCrossfade(PlayerViewModel player) =>
        typeof(PlayerViewModel).GetMethod("CheckCrossfade", Private)!.Invoke(player, [0.99f]);

    /// <summary>A player at the end of the first song of a two-song playlist, crossfade on, no audio engine.</summary>
    private static Task WithPlayer(Action<Preferences> setup, Action<PlayerViewModel, LibraryService, Track, Track> test) => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        using var prefs = new PreferencesService(Path.Combine(NullWavePaths.DataDir, $"nw-shuffle-{Guid.NewGuid():N}.json"));
        prefs.Update(p => { p.CrossfadeEnabled = true; p.CrossfadeDurationSeconds = 3; p.QueueAutoFillSize = 0; setup(p); });
        using var db = new DatabaseService(prefs);
        using var library = new LibraryService(db, null, prefs, startBackgroundWork: false);
        library.ClearQueue();
        var keys = new KeyStoreService(Path.Combine(NullWavePaths.DataDir, "keys.enc"));
        using var ai = new LocalAIService();
        using var settings = new SettingsViewModel(keys, new SecureDeleteService(keys), prefs, ai, new PluginManager(),
            new ProviderRegistry(prefs), new PluginHostFactory(prefs, keys, library));
        using var playback = new PlaybackService(() => throw new InvalidOperationException("no engine in tests"), action => action());
        using var player = new PlayerViewModel(playback, new DownloadService(library, prefs, null!), library, settings,
            new MetadataService(new ConfigService(keys), new MetadataLookup(() => null)));
        Track playing = new() { Title = "Playing" }, notHere = new() { Title = "Not downloaded" };
        var playlist = new Playlist { Name = "Two" };
        playlist.Tracks.Add(playing); playlist.Tracks.Add(notHere);
        Set(player, "_currentTrack", playing);
        Set(player, "_activePlaylist", playlist);
        Set(player, "_durationCache", TimeSpan.FromSeconds(100)); // the length comes from VLC, which tests do not start
        Set(player, "_durationCacheAt", Environment.TickCount64);

        test(player, library, playing, notHere);
        library.ClearQueue();
        return true;
    }, default);
}
