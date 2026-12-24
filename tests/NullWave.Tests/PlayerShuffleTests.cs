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
    public Task Shuffled_library_songs_that_cannot_fade_in_all_get_their_turn() => WithPlayer(_ => { }, (player, library, _, _) =>
    {
        var songs = Songs(8).Tracks.ToList(); // no files yet
        foreach (var song in songs) Assert.True(library.Add(song));
        try
        {
            Set(player, "_activePlaylist", null);
            Set(player, "_shuffleMode", ShuffleMode.Normal);
            Get<PlaybackNavigator>(player, "_navigator").IsShuffle = true;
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
