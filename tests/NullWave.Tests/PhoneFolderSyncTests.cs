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
        foreach (var p in _playlists.GetAll().ToList()) _playlists.Remove(p.Id); // before the library closes the database
        _library.Dispose();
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
    public async Task Only_the_copies_that_were_asked_about_leave()
    {
        var songs = new[] { "One", "Two", "Three", "Four", "Five" }.Select(n => Song(n)).ToList();
        await First();
        foreach (var t in songs.Take(3)) _library.Remove(t.Id);
        var asked = (await _sync.RunNowAsync(PhoneRemoval.Few)).Waiting;
        Assert.Equal(3, asked.Count);

        _library.Remove(songs[3].Id); // while the question waits
        await _sync.RunNowAsync(PhoneRemoval.All, only: asked);

        Assert.Equal(["Five.mp3", "Four.mp3"], Files());
    }

    [Fact]
    public async Task A_chosen_artist_that_goes_while_the_question_waits_is_asked_about_too()
    {
        var songs = new[] { "One", "Two", "Three", "Four", "Five" }.Select(n => Song(n)).ToList();
        var other = Song("Gone", "Other");
        _prefs.Update(p => { p.PhoneFolderMode = "artists"; p.PhoneFolderChosen = [TrackCollections.ArtistKey(songs[0]), TrackCollections.ArtistKey(other)]; });
        await First();
        foreach (var t in songs.Take(3)) _library.Remove(t.Id);
        var asked = (await _sync.RunNowAsync(PhoneRemoval.Few)).Waiting;

        _library.Remove(other.Id); // while the question waits
        await _sync.RunNowAsync(PhoneRemoval.All, only: asked);
        await _sync.RunNowAsync(PhoneRemoval.Few);

        Assert.Contains("Gone.mp3", Files());
    }

    [Fact]
    public async Task A_copy_that_is_changed_during_the_run_is_not_removed()
    {
        var one = Song("One");
        Song("Two");
        await First();
        _library.Remove(one.Id);
        Song("Three");
        var copy = Path.Combine(Out, "Artist", "One.mp3");

        await _sync.RunNowAsync(PhoneRemoval.Few, progress: new Now(() => File.WriteAllText(copy, "changed by somebody")));

        Assert.Equal("changed by somebody", File.ReadAllText(copy));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // the library knows it by another path to the same file
    public async Task A_copy_that_joins_the_library_during_the_run_is_not_removed(bool throughALink)
    {
        if (throughALink && OperatingSystem.IsWindows()) return; // making a link needs a right there
        var one = Song("One");
        Song("Two");
        await First();
        _library.Remove(one.Id);
        Song("Three");
        var copy = Path.Combine(Out, "Artist", "One.mp3");
        var path = copy;
        if (throughALink) path = Path.Combine(Directory.CreateSymbolicLink(Path.Combine(_dir, "link"), Path.Combine(Out, "Artist")).FullName, "One.mp3");
        var joined = false;

        await _sync.RunNowAsync(PhoneRemoval.Few, progress: new Now(() =>
        {
            if (!joined) joined = _library.Add(new Track { Title = "One again", Artist = "Elsewhere", FilePath = path });
        }));

        Assert.True(joined);
        Assert.True(File.Exists(copy));
    }

    [Fact]
    public async Task A_copy_the_library_reaches_through_two_links_is_not_removed()
    {
        if (OperatingSystem.IsWindows()) return; // making a link needs a right there
        var one = Song("One");
        Song("Two");
        await First();
        _library.Remove(one.Id);
        var disk = Directory.CreateSymbolicLink(Path.Combine(_dir, "disk"), Path.GetDirectoryName(Out)!).FullName;
        var lib = Directory.CreateSymbolicLink(Path.Combine(_dir, "lib"), Path.Combine(disk, Path.GetFileName(Out), "Artist")).FullName;
        Assert.True(_library.Add(new Track { Title = "One again", Artist = "Elsewhere", FilePath = Path.Combine(lib, "One.mp3") }));

        await _sync.RunNowAsync(PhoneRemoval.Few);

        Assert.True(File.Exists(Path.Combine(Out, "Artist", "One.mp3")));
    }

    [Fact]
    public async Task A_copy_the_library_reaches_through_a_link_is_not_replaced_after_a_rename()
    {
        if (OperatingSystem.IsWindows()) return;
        var one = Song("One");
        await First();
        var lib = Directory.CreateSymbolicLink(Path.Combine(_dir, "lib"), Path.Combine(Out, "Artist")).FullName;
        Assert.True(_library.Add(new Track { Title = "One again", Artist = "Elsewhere", FilePath = Path.Combine(lib, "One.mp3") }));

        one.Title = "Renamed";
        await _sync.RunNowAsync(PhoneRemoval.Few);

        Assert.True(File.Exists(Path.Combine(lib, "One.mp3")));
    }

    private sealed class Now(Action action) : IProgress<int>
    {
        public void Report(int value) => action();
    }

    [Fact]
    public async Task A_rename_that_only_changes_case_does_not_take_another_file_name()
    {
        if (OperatingSystem.IsWindows()) return; // there the two names are one file
        var t = Song("Song");
        await First();
        var theirs = Path.Combine(Out, "Artist", "song.mp3");
        File.WriteAllText(theirs, "somebody's file");

        t.Title = "song";
        Assert.Equal(0, (await _sync.RunNowAsync(PhoneRemoval.Few)).Failed);
        t.Title = "Another";
        await _sync.RunNowAsync(PhoneRemoval.Few);

        Assert.Equal("somebody's file", File.ReadAllText(theirs));
        Assert.Equal(["Another.mp3", "song.mp3"], Files()); // our copy still follows the song
    }

    [Fact]
    public void A_removed_copy_is_not_parked_inside_the_synced_folder()
    {
        var copy = Path.Combine(_dir, "copy.mp3");
        File.WriteAllText(copy, "x");

        Assert.True(ExportService.RemovePhoneCopy(copy, hasRecycleBin: true, trash: _ => false)); // no trash tool

        Assert.False(File.Exists(copy));
        Assert.False(Directory.Exists(Path.Combine(_dir, ".trash")));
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
    public async Task Another_recording_under_the_same_file_name_reaches_the_phone()
    {
        var t = Song("One");
        t.Duration = TimeSpan.FromSeconds(260);
        await First();
        File.WriteAllText(t.FilePath!, "the album version"); // as "Find the album version" does when the file type stays the same
        t.Duration = TimeSpan.FromSeconds(214);
        _sync.Kick();
        _clock.Advance(TimeSpan.FromMinutes(3));
        await _sync.Running;
        Assert.Equal("the album version", File.ReadAllText(Directory.GetFiles(Out, "One.mp3", SearchOption.AllDirectories).Single()));
    }

    [Fact]
    public async Task A_library_that_was_read_only_in_part_takes_nothing_off_the_phone()
    {
        Song("One"); Song("Two"); Song("Three"); Song("Four");
        var unread = Song("Unread");
        await First();
        _results.Clear();
        _library.Remove(unread.Id); // stands for a row that could not be read
        typeof(DatabaseService).GetProperty(nameof(DatabaseService.LoadFailed))!.SetValue(_db, true);
        _sync.Kick();
        _clock.Advance(TimeSpan.FromMinutes(3));
        await _sync.Running;
        Assert.Empty(_results);
        await _sync.RunNowAsync(PhoneRemoval.All);
        Assert.Equal(["Unread.mp3"], Assert.Single(_results).Waiting.Select(w => Path.GetFileName(w)));
        Assert.Contains("Unread.mp3", Files());
    }

    [Fact]
    public async Task A_library_that_was_read_only_in_part_keeps_the_playlists_on_the_phone_whole()
    {
        var (one, unread) = (Song("One"), Song("Unread"));
        var list = _playlists.CreateFrom("Whole mix", [one, unread]);
        await First();
        var m3u = Directory.GetFiles(Out, "Whole mix.m3u*").Single();
        var before = File.ReadAllText(m3u);
        Assert.Contains("Unread", before);

        _playlists.RemoveTrack(list.Id, unread.Id); // stands for a row that could not be read
        typeof(DatabaseService).GetProperty(nameof(DatabaseService.LoadFailed))!.SetValue(_db, true);
        await _sync.RunNowAsync(PhoneRemoval.Few);
        Assert.Equal(before, File.ReadAllText(m3u));
    }

    private sealed class Direct(Action<int> report) : IProgress<int> { public void Report(int value) => report(value); }

    [Fact]
    public async Task Tags_changed_during_the_copying_do_not_end_it_and_reach_the_phone_later()
    {
        var (one, two) = (Song("One"), Song("Two"));
        await _sync.RunNowAsync(PhoneRemoval.Few, create: true, new Direct(n =>
        {
            if (n == 2) one.Artist = two.Artist = "Somebody"; // one of them is copied already, the other one is next
        }));
        Assert.Equal((2, 0), (Assert.Single(_results).Copied, _results[0].Failed));

        _sync.Kick();
        _clock.Advance(TimeSpan.FromMinutes(3));
        await _sync.Running;
        Assert.Equal(["One.mp3", "Two.mp3"], Directory.GetFiles(Path.Combine(Out, "Somebody")).Select(f => Path.GetFileName(f)).Order());
        Assert.Equal(2, Files().Length);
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
