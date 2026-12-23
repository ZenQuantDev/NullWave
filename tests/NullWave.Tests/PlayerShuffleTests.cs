using System;
using System.Collections.Generic;
using System.IO;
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

    private static void CheckCrossfade(PlayerViewModel player) =>
        typeof(PlayerViewModel).GetMethod("CheckCrossfade", Private)!.Invoke(player, [0.99f]);

    /// <summary>A player at the end of the first song of a two-song playlist, crossfade on, no audio engine.</summary>
    private static Task WithPlayer(Action<Preferences> setup, Action<PlayerViewModel, LibraryService, Track, Track> test) => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        using var prefs = new PreferencesService(Path.Combine(Path.GetTempPath(), $"nw-shuffle-{Guid.NewGuid():N}.json"));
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
