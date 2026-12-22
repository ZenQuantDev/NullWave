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
    public Task A_shuffled_song_that_cannot_fade_in_is_still_the_next_one() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        using var prefs = new PreferencesService(Path.Combine(Path.GetTempPath(), $"nw-shuffle-{Guid.NewGuid():N}.json"));
        prefs.Update(p => { p.CrossfadeEnabled = true; p.CrossfadeDurationSeconds = 3; p.QueueAutoFillSize = 0; });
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
        Set(player, "_shuffleMode", ShuffleMode.Normal);
        Set(player, "_currentTrack", playing);
        Set(player, "_activePlaylist", playlist);
        Set(player, "_durationCache", TimeSpan.FromSeconds(100)); // the length comes from VLC, which tests do not start
        Set(player, "_durationCacheAt", Environment.TickCount64);

        typeof(PlayerViewModel).GetMethod("CheckCrossfade", Private)!.Invoke(player, [0.99f]);

        Assert.True(Get<bool>(player, "_hasTriggeredCrossfade"));
        Assert.Same(playing, player.CurrentTrack);
        Assert.Equal(notHere.Id, Get<List<Guid>>(player, "_playlistDeck")[Get<int>(player, "_playlistDeckPos")]);
        return true;
    }, default);
}
