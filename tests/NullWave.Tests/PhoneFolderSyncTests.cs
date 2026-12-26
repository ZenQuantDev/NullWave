using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Time.Testing;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class PhoneFolderSyncTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("nw-phonesync-").FullName;
    private readonly DatabaseService _db = new();
    private readonly LibraryService _library;
    private readonly PlaylistService _playlists;
    private readonly PreferencesService _prefs;
    private readonly FakeTimeProvider _clock = new();
    private readonly List<PhoneSyncResult> _results = [];
    private readonly PhoneFolderSync _sync;
    private readonly bool _shown = DevMode.ShowFutureFeatures;
    private bool _battery;

    public PhoneFolderSyncTests()
    {
        DevMode.ShowFutureFeatures = true;
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        _library = new LibraryService(_db, null, null, startBackgroundWork: false);
        _playlists = new PlaylistService(_db, _library);
        _prefs = new PreferencesService(Path.Combine(_dir, "prefs.json"));
        _prefs.Update(p => { p.PhoneFolderAuto = true; p.PhoneFolderPath = Out; });
        _sync = new PhoneFolderSync(_library, _playlists, new ExportService { RemoveCopy = f => { File.Delete(f); return true; } }, _prefs, _results.Add, _clock, a => a(), () => _battery);
    }

    private string Out => Path.Combine(_dir, "out");
    private string[] Files() => Directory.Exists(Out) ? Directory.GetFiles(Out, "*.mp3", SearchOption.AllDirectories).Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal).ToArray() : [];

    public void Dispose()
    {
        DevMode.ShowFutureFeatures = _shown;
        _sync.Dispose();
        _library.Dispose();
        foreach (var p in _playlists.GetAll().ToList()) _playlists.Remove(p.Id);
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        _db.Dispose();
        try { Directory.Delete(_dir, true); } catch { }
    }

    private Track Song(string name, string artist = "Artist")
    {
        var file = Path.Combine(_dir, name + ".mp3");
        File.WriteAllText(file, name);
        var track = new Track { Title = name, Artist = artist, FilePath = file };
        Assert.True(_library.Add(track));
        return track;
    }

    private Task First() => _sync.RunNowAsync(PhoneRemoval.Few, create: true);

    [Fact]
    public async Task Many_changes_in_the_quiet_time_give_one_run()
    {
        Song("One");
        await First();
        _results.Clear();
        Song("Two");
        _sync.Kick();
        _clock.Advance(TimeSpan.FromMinutes(1));
        Song("Three");
        _sync.Kick();
        _clock.Advance(TimeSpan.FromMinutes(1.5));
        Assert.Empty(_results);
        _clock.Advance(TimeSpan.FromMinutes(1));
        await _sync.Running;
        Assert.Equal(2, Assert.Single(_results).Copied);
    }

    [Fact]
    public async Task A_copy_that_is_now_the_file_of_a_song_is_left_alone()
    {
        var (kept, renamed, gone) = (Song("Kept"), Song("Renamed"), Song("Gone"));
        await First();
        renamed.FilePath = Path.Combine(Out, "Artist", "Renamed.mp3"); // "Import folder" found the lost file here
        renamed.Title = "New title";
        gone.FilePath = Path.Combine(Out, "Artist", "Gone.mp3");
        Assert.True(File.Exists(renamed.FilePath) && File.Exists(gone.FilePath), string.Join(", ", Files()));
        var list = _playlists.Create("Mine");
        _playlists.AddTracks(list.Id, [kept, renamed]);
        _prefs.Update(p => { p.PhoneFolderMode = "playlists"; p.PhoneFolderChosen = [list.Id.ToString()]; });
        await _sync.RunNowAsync(PhoneRemoval.All);
        Assert.True(File.Exists(renamed.FilePath));
        Assert.True(File.Exists(gone.FilePath));
    }

    [Fact]
    public async Task Nothing_changed_means_no_run()
    {
        var t = Song("One");
        await First();
        _results.Clear();
        t.PlayCount++; // a counted play also raises LibraryChanged
        _sync.Kick();
        _clock.Advance(TimeSpan.FromMinutes(3));
        await _sync.Running;
        Assert.Empty(_results);
    }

    [Fact]
    public async Task Two_runs_never_overlap()
    {
        for (var i = 0; i < 20; i++) Song("S" + i);
        await Task.WhenAll(First(), _sync.RunNowAsync(PhoneRemoval.Few, create: true));
        Assert.Equal(20, _results.Sum(r => r.Copied));
        Assert.Equal(20, Files().Length);
    }

    [Theory]
    [InlineData(false, true, false)] // switched off
    [InlineData(true, false, false)] // hidden
    [InlineData(true, true, true)]   // on battery
    public async Task Off_hidden_or_on_battery_nothing_runs(bool on, bool shown, bool battery)
    {
        Song("One");
        await First();
        _results.Clear();
        _prefs.Update(p => p.PhoneFolderAuto = on);
        DevMode.ShowFutureFeatures = shown;
        _battery = battery;
        Song("Two");
        _sync.Kick();
        _clock.Advance(TimeSpan.FromMinutes(10));
        await _sync.Running;
        Assert.Empty(_results);
        Assert.Equal(["One.mp3"], Files());
    }

    [Fact]
    public async Task A_chosen_playlist_that_was_deleted_removes_nothing_by_itself()
    {
        var (a, b, c) = (Song("One"), Song("Two"), Song("Three"));
        var keep = _playlists.CreateFrom("Keep", [a, b]);
        var gone = _playlists.CreateFrom("Gone", [c]);
        _prefs.Update(p => { p.PhoneFolderMode = "playlists"; p.PhoneFolderChosen = [keep.Id.ToString(), gone.Id.ToString()]; });
        await First();
        Assert.Equal(3, Files().Length);

        _playlists.Remove(gone.Id);
        await _sync.RunNowAsync(PhoneRemoval.Few);
        Assert.Single(_results[^1].Waiting);
        Assert.Equal(3, Files().Length);

        await _sync.RunNowAsync(PhoneRemoval.All);
        Assert.Equal(["One.mp3", "Two.mp3"], Files());
        Assert.Equal([keep.Id.ToString()], _prefs.Current.PhoneFolderChosen);
    }

    [Fact]
    public async Task Only_the_chosen_artists_go_there()
    {
        Song("One", "Queen");
        Song("Two", "ABBA");
        _prefs.Update(p => { p.PhoneFolderMode = "artists"; p.PhoneFolderChosen = [TrackCollections.ArtistKey(new Track { Artist = "Queen" })]; });
        await First();
        Assert.Equal(["One.mp3"], Files());
    }

    [Fact]
    public async Task A_changed_playlist_starts_a_run()
    {
        var (a, b) = (Song("One"), Song("Two"));
        var list = _playlists.CreateFrom("Mix", [a]);
        await First();
        _sync.Start();
        _clock.Advance(TimeSpan.FromMinutes(3));
        await _sync.Running;
        _results.Clear();
        _playlists.AddTrack(list.Id, b);
        _clock.Advance(TimeSpan.FromMinutes(3));
        await _sync.Running;
        Assert.Single(_results);
        Assert.Contains("Two", File.ReadAllText(Directory.GetFiles(Out, "Mix.m3u*").Single()));
    }

    [Fact]
    public async Task A_failed_run_is_tried_again_without_a_change()
    {
        var t = Song("One");
        using (new FileStream(t.FilePath!, FileMode.Open, FileAccess.Read, FileShare.None)) await First();
        Assert.Equal(1, _results[^1].Failed);
        _sync.Kick();
        _clock.Advance(TimeSpan.FromMinutes(3));
        await _sync.Running;
        Assert.Equal(["One.mp3"], Files());
    }
}
