using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.P2P;
using NullWave.Services.Security;
using NullWave.Services.Sync;
using NullWave.ViewModels.Settings;
using SQLite;
using Xunit;

namespace NullWave.Tests;

/// <summary>Library sync with the real database. The other device is a table without one.</summary>
[Collection("Database")]
public sealed class SyncServiceTests : IDisposable
{
    private const string Peer = "PEERKEY";
    private readonly string _dir = Directory.CreateTempSubdirectory("nw-sync-").FullName;
    private readonly PreferencesService _prefs;
    private DatabaseService _db = null!;
    private LibraryService _library = null!;
    private PlaylistService _playlists = null!;
    private SyncService _sync = null!;

    private readonly SyncBook _there = new("there1", "there1");
    private readonly SyncLive _theirs = new();

    public SyncServiceTests()
    {
        _prefs = new PreferencesService(Path.Combine(_dir, "prefs.json"));
        _prefs.Update(p => p.PairedDevices = [new PairedDevice("Laptop", Peer, DateTime.UtcNow) { IsMine = true, Sync = SyncKinds.All }]);
        Clean();
        Open();
    }

    private static string DbPath => NullWavePaths.DatabasePath;

    private static void Clean()
    {
        foreach (var file in new[] { DbPath, DbPath + "-wal", DbPath + "-shm", Path.Combine(Path.GetDirectoryName(DbPath)!, "sync-counter") }) File.Delete(file);
        if (Directory.Exists(NullWavePaths.BackupsDir)) foreach (var file in Directory.GetFiles(NullWavePaths.BackupsDir, "before-sync-*")) File.Delete(file);
    }

    private void Open()
    {
        _db = new DatabaseService();
        _library = new LibraryService(_db, null, null, startBackgroundWork: false);
        _playlists = new PlaylistService(_db, _library);
        _sync = new SyncService(_db, _library, _playlists, _prefs, "MYKEY");
    }

    private void Close()
    {
        _db.FlushWrites();
        _library.Dispose();
        _db.Dispose();
    }

    public void Dispose()
    {
        Close();
        Clean();
        _prefs.Dispose();
        try { Directory.Delete(_dir, true); } catch { }
    }

    private Track Song(string title)
    {
        var track = new Track { Title = title, Artist = "Band", Duration = TimeSpan.FromSeconds(200), Url = "https://example.org/" + title };
        Assert.True(_library.Add(track));
        return _library.GetAll().First(t => t.Id == track.Id);
    }

    private Guid Theirs(string title, bool favorite = false, int plays = 0)
    {
        var id = Guid.NewGuid();
        _theirs.Songs[id] = new SyncSong(new SongCard(id, title, "Band", 200) { Url = "https://example.org/" + title, Last = 1_700_000_000_000 }, favorite, plays);
        return id;
    }

    private Guid TheirList(string name, params Guid[] songs)
    {
        var id = Guid.NewGuid();
        _theirs.Lists[id] = new SyncList(name, null, songs);
        return id;
    }

    private SyncSnapshot Sent()
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        _there.Scan(_theirs, SyncKinds.All, now);
        return SyncSnapshot.Decode(_there.Snapshot(_theirs, "me", SyncKinds.All, now).Encode());
    }

    [Fact]
    public async Task Nothing_is_written_before_the_preview_was_accepted_and_then_there_is_a_backup()
    {
        Song("a");
        TheirList("Mix", Theirs("a", favorite: true, plays: 2), Theirs("not here"));
        var sent = Sent();
        var preview = _sync.Preview(Peer, sent);
        Assert.Equal((1, 1, 1, 1, 2), (preview.Matched, preview.Missing, preview.NewLists, preview.FavoritesAdded, preview.MorePlays));
        Assert.Throws<InvalidOperationException>(() => _sync.Run(Peer, sent));
        Assert.Empty(_playlists.GetAll());

        await _sync.AcceptAsync(Peer);
        var backup = Assert.Single(Directory.GetFiles(NullWavePaths.BackupsDir, "before-sync-*.db"));
        Assert.True(new FileInfo(backup).Length > 0);
        _sync.Run(Peer, sent);
        Assert.Equal("a", Assert.Single(_playlists.GetAll()).Tracks.Single().Title);
        Assert.NotNull(_prefs.Current.PairedDevices.Single().SyncedUtc);
    }

    [Fact]
    public async Task What_was_taken_over_is_there_after_a_restart_and_is_not_seen_as_a_change()
    {
        var a = Song("a");
        a.PlayCount = 3; _library.Update(a);
        Song("b");
        await _sync.AcceptAsync(Peer);
        var (x, y) = (Theirs("b"), Theirs("a", favorite: true, plays: 2));
        TheirList("Mix", x, y);
        _sync.Run(Peer, Sent());
        Close();
        Open();

        var saved = _library.GetAll().First(t => t.Title == "a");
        Assert.Equal((true, 5), (saved.IsFavorite, saved.PlayCount));
        Assert.NotNull(saved.LastPlayed);
        Assert.Equal(["b", "a"], _playlists.GetAll().Single().Tracks.Select(t => t.Title));
        Assert.True(_sync.IsAccepted(Peer));
        Assert.False(_sync.Scan());
        Assert.True(_sync.Run(Peer, Sent()).IsNothing);
        Assert.Equal(5, _library.GetAll().First(t => t.Title == "a").PlayCount);
    }

    [Fact]
    public async Task A_playlist_in_use_stays_the_same_object_and_says_what_was_taken_out()
    {
        var songs = new[] { Song("a"), Song("b"), Song("c") };
        var mine = _playlists.CreateFrom("Mix", songs);
        await _sync.AcceptAsync(Peer);
        var ids = new[] { Theirs("a"), Theirs("b"), Theirs("c") };
        _sync.Run(Peer, Sent());
        var mineSent = SyncSnapshot.Decode((await _sync.GiveAsync(Peer))!);
        _there.Merge(mineSent, "me", _theirs, SyncKinds.All, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        foreach (var (id, list) in _there.ListsOf([mine.Id], _theirs)) _theirs.Lists[id] = list!;
        _theirs.Lists[mine.Id] = _theirs.Lists[mine.Id] with { Songs = [ids[2], ids[0]], Name = "Best" };

        var taken = new List<Guid>();
        _playlists.TracksTakenOut += (_, ids) => taken.AddRange(ids);
        _sync.Run(Peer, Sent());
        Assert.Same(mine, _playlists.GetAll().Single());
        Assert.Equal(("Best", "c a"), (mine.Name, string.Join(" ", mine.Tracks.Select(t => t.Title))));
        Assert.Same(songs[0], mine.Tracks[1]);
        Assert.Equal([songs[1].Id], taken);
    }

    [Fact]
    public async Task When_writing_fails_in_the_middle_nothing_has_changed()
    {
        var a = Song("a");
        await _sync.AcceptAsync(Peer);
        TheirList("Mix", Theirs("a", favorite: true, plays: 2));
        var sent = Sent();
        using (var other = new SQLiteConnection(DbPath))
        {
            other.Execute("CREATE TRIGGER full BEFORE INSERT ON PlaylistTracks BEGIN SELECT RAISE(ABORT, 'disk full'); END");
            Assert.ThrowsAny<Exception>(() => _sync.Run(Peer, sent));
            Assert.Equal((false, 0, 0), (a.IsFavorite, a.PlayCount, _playlists.GetAll().Count));
            Assert.Equal(0, other.ExecuteScalar<int>("SELECT COUNT(*) FROM Playlists") + other.ExecuteScalar<int>("SELECT COUNT(*) FROM SyncItems"));
            other.Execute("DROP TRIGGER full");
        }
        _sync.Run(Peer, sent);
        Assert.Equal((true, 2, 1), (a.IsFavorite, a.PlayCount, _playlists.GetAll().Count));
    }

    [Fact]
    public async Task After_a_restored_backup_the_preview_is_asked_again()
    {
        Song("a");
        await _sync.AcceptAsync(Peer);
        _sync.Scan();
        var backup = Path.Combine(_dir, "backup.db");
        _db.BackupToPath(backup);
        var a = _library.GetAll().Single();
        _library.ToggleFavorite(a.Id);
        _sync.Scan();
        Close();
        Open();
        Assert.True(_sync.IsAccepted(Peer)); // an ordinary restart

        Close();
        foreach (var file in new[] { DbPath, DbPath + "-wal", DbPath + "-shm" }) File.Delete(file);
        File.Copy(backup, DbPath);
        Open();
        Assert.False(_sync.IsAccepted(Peer));
        Assert.Throws<InvalidOperationException>(() => _sync.Run(Peer, Sent()));
    }

    [Fact]
    public async Task A_song_deleted_there_is_removed_here_only_after_a_yes_and_an_own_file_stays()
    {
        var file = Path.Combine(_dir, "a.mp3");
        File.WriteAllText(file, "x");
        var a = Song("a");
        a.FilePath = file; _library.Update(a);
        Song("b");
        await _sync.AcceptAsync(Peer);
        var gone = Theirs("a");
        Theirs("b");
        _sync.Run(Peer, Sent());
        _there.Merge(SyncSnapshot.Decode((await _sync.GiveAsync(Peer))!), "me", _theirs, SyncKinds.All, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        _theirs.Songs.Remove(gone);
        _sync.Run(Peer, Sent());
        Assert.Equal(2, _library.GetAll().Count);
        _sync.Answer(Assert.Single(_sync.Questions).Id, takeTheirs: true);
        Assert.Equal("b", _library.GetAll().Single().Title);
        Assert.True(File.Exists(file));
        Assert.Empty(_sync.Questions);
        Assert.False(_sync.Scan());
    }

    [Fact]
    public async Task Settings_are_used_and_checked()
    {
        Song("a");
        await _sync.AcceptAsync(Peer);
        Theirs("a");
        var there = SyncSettings.Read(new Preferences { CrossfadeEnabled = true, CrossfadeDurationSeconds = 6 });
        _theirs.Settings["transitions"] = there["transitions"];
        _sync.UseSettings = values => _prefs.Update(p => SettingsFile.Apply(values, p));
        _sync.Run(Peer, Sent());
        Assert.Equal((true, 6d), (_prefs.Current.CrossfadeEnabled, (double)_prefs.Current.CrossfadeDurationSeconds));
        Assert.False(_sync.Scan()); // the same text again, or two devices would correct each other for ever
    }

    [Fact]
    public async Task Nobody_else_gets_anything_and_no_path_is_sent()
    {
        var file = Path.Combine(_dir, "secret folder.mp3");
        File.WriteAllText(file, "x");
        var a = Song("a");
        a.FilePath = file; a.Notes = "my note"; _library.Update(a);
        var sent = SyncSnapshot.Decode((await _sync.GiveAsync(Peer))!);
        Assert.DoesNotContain("secret", System.Text.Json.JsonSerializer.Serialize(sent));
        Assert.DoesNotContain("my note", System.Text.Json.JsonSerializer.Serialize(sent));
        _sync.Update(Peer, d => d with { IsMine = false });
        Assert.Null(await _sync.GiveAsync(Peer));
        Assert.Null(await _sync.GiveAsync("SOMEBODY"));
        _sync.Update(Peer, d => d with { IsMine = true, Sync = SyncKinds.None });
        Assert.Null(await _sync.GiveAsync(Peer));
        Assert.False(_sync.Scan());
    }

    [Fact]
    public void What_makes_no_sense_is_left_out()
    {
        var id = Guid.NewGuid();
        SyncItem Item(string? value, string versions = "abcd:1") => new(value, versions, 5);
        var snapshot = new SyncSnapshot(SyncKinds.All, 5)
        {
            Items = new Dictionary<string, SyncItem>
            {
                [$"fav:{id:N}"] = Item("1"), [$"fav:{Guid.NewGuid():N}"] = Item("yes"), ["fav:x"] = Item("1"), ["other:1"] = Item("1"),
                [$"in:{id:N}:{id:N}"] = Item("NaN"), [$"in:{id:N}:{Guid.NewGuid():N}"] = Item("1e300"), [$"list:{id:N}"] = Item("{"),
                [$"song:{id:N}"] = Item("gone", "abcd:1,abcd:2"), ["set:look"] = Item("""{"ThemeMode":"Pink"}"""), ["set:DownloadDirectory"] = Item("""{"DownloadDirectory":"C:/"}"""),
                [$"list:{Guid.NewGuid():N}"] = Item("""{"N":"a\u202Eb"}"""),
            },
            Plays = [new SyncPlay(id, "abcd", -4), new SyncPlay(id, "ABC D", 4), new SyncPlay(id, "abcd", 4)],
        };
        var clean = SyncSnapshot.Decode(snapshot.Encode());
        Assert.Equal(2, clean.Items.Count);
        Assert.Equal("ab", SyncBook.ReadList(clean.Items.First(i => i.Key.StartsWith("list")).Value.Value)!.Value.Name);
        Assert.Equal(4, Assert.Single(clean.Plays).Count);
        Assert.Throws<InvalidDataException>(() => SyncSnapshot.Decode([1, 2, 3]));
    }

    [Theory]
    [InlineData(4500, "1:15:00")]
    [InlineData(1e300, "0:00")]
    [InlineData(-1e300, "0:00")]
    public void Any_length_from_the_other_device_can_be_shown(double seconds, string shown)
    {
        Song("a");
        var id = Guid.NewGuid();
        _theirs.Songs[id] = new SyncSong(new SongCard(id, "a", "Band", seconds), false, 0);
        Assert.Equal($"Band - a ({shown})", _sync.Preview(Peer, Sent()).Names[id]);
    }

    [Fact]
    public async Task What_changes_there_while_the_preview_is_open_comes_after_the_yes()
    {
        IdentityService Identity() => new(new KeyStoreService(Path.Combine(_dir, Guid.NewGuid().ToString("N") + ".enc"), RandomNumberGenerator.GetBytes(32)));
        var (shown, future, hostId, id) = (DevMode.ShowV07Features, DevMode.ShowFutureFeatures, Identity(), Identity());
        (DevMode.ShowV07Features, DevMode.ShowFutureFeatures) = (true, true);
        _prefs.Update(p => p.PairedDevices = []);
        using var hostPrefs = new PreferencesService(Path.Combine(_dir, "host.json"));
        using var host = new PeerNode(hostId, hostPrefs, () => Task.FromResult(""), name: "host") { ConfirmPair = _ => Task.FromResult(true), GiveSync = _ => Task.FromResult<byte[]?>(Sent().Encode()) };
        using var node = new PeerNode(id, _prefs, () => Task.FromResult(""), name: "guest");
        using var vm = new DevicesViewModel(_prefs, () => id) { SyncFactory = _ => _sync };
        try
        {
            var key = hostId.PublicKeyHash;
            host.Start(IPAddress.Loopback, 0);
            await node.JoinAsync(host.CreateInvite());
            host.SetMine(id.PublicKeyHash, true);
            _sync.Update(key, d => d with { IsMine = true, Sync = SyncKinds.All, SyncByItself = true });
            host.StartLinks();
            node.StartLinks();
            typeof(DevicesViewModel).GetField("_node", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(vm, node);
            async Task Until(Func<bool> done, string what) { for (var i = 0; i < 100 && !done(); i++) await Task.Delay(50); Assert.True(done(), what); }
            await Until(() => node.Can(key, PeerProtocol.CanSync), "online");

            Song("a");
            TheirList("Early", Theirs("a"));
            var preview = await vm.SyncNowAsync(key);
            Assert.NotNull(preview.Waiting);
            TheirList("Late", _theirs.Songs.Keys.Single()); // their note about it comes before the yes, and is not acted on
            await vm.AcceptSyncAsync(key, preview.Waiting);
            await Until(() => _playlists.GetAll().Count == 2, "the later list");
        }
        finally { (DevMode.ShowV07Features, DevMode.ShowFutureFeatures) = (shown, future); }
    }

    [Fact]
    public async Task Sync_says_why_it_does_nothing_when_the_library_was_only_partly_read()
    {
        var key = new string('a', 64);
        _prefs.Update(p => p.PairedDevices = [.. p.PairedDevices.Select(d => d with { KeyHash = key })]);
        var id = new IdentityService(new KeyStoreService(Path.Combine(_dir, "why.enc"), RandomNumberGenerator.GetBytes(32)));
        var (shown, future) = (DevMode.ShowV07Features, DevMode.ShowFutureFeatures);
        (DevMode.ShowV07Features, DevMode.ShowFutureFeatures) = (true, true);
        try
        {
            using var vm = new DevicesViewModel(_prefs, () => id) { SyncFactory = _ => _sync };
            typeof(DatabaseService).GetProperty(nameof(DatabaseService.LoadFailed))!.SetValue(_db, true);
            var why = LocalizationService.Instance["Library_PartlyRead"];
            Assert.Equal(why, (await vm.SyncNowAsync(key)).Status);
            Assert.Equal(why, (await vm.AcceptSyncAsync(key, Sent())).Status);
            Assert.False(_sync.IsAccepted(key));
        }
        finally { (DevMode.ShowV07Features, DevMode.ShowFutureFeatures) = (shown, future); }
    }

    [Fact]
    public async Task Keeping_everything_answers_all_questions_at_once()
    {
        foreach (var title in (string[])["a", "b", "c", "d", "e", "f"]) Song(title);
        await _sync.AcceptAsync(Peer);
        var gone = new[] { Theirs("a"), Theirs("b"), Theirs("c") };
        foreach (var title in (string[])["d", "e", "f"]) Theirs(title);
        _sync.Run(Peer, Sent());
        _there.Merge(SyncSnapshot.Decode((await _sync.GiveAsync(Peer))!), "me", _theirs, SyncKinds.All, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        foreach (var id in gone) _theirs.Songs.Remove(id);
        _sync.Run(Peer, Sent());
        Assert.Equal(3, _sync.Questions.Count);
        var changed = 0;
        _sync.Changed += () => changed++;
        _sync.KeepMine(_sync.Questions.Select(q => q.Id).ToList());
        Assert.Equal((0, 6, 1), (_sync.Questions.Count, _library.GetAll().Count, changed));
        _sync.Run(Peer, Sent());
        Assert.Empty(_sync.Questions); // and they do not come back
    }

    // ---- Review of 27-Dec-2026 (docs/PLAN-0.7.2.md) ----

    [Fact]
    public async Task No_question_is_answered_while_the_library_is_only_partly_read()
    {
        Song("a"); Song("b");
        await _sync.AcceptAsync(Peer);
        var gone = Theirs("a");
        Theirs("b");
        _sync.Run(Peer, Sent());
        _there.Merge(SyncSnapshot.Decode((await _sync.GiveAsync(Peer))!), "me", _theirs, SyncKinds.All, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        _theirs.Songs.Remove(gone);
        _sync.Run(Peer, Sent());
        var question = Assert.Single(_sync.Questions);

        typeof(DatabaseService).GetProperty(nameof(DatabaseService.LoadFailed))!.SetValue(_db, true);
        // Thrown, so that the window says that it did not work.
        Assert.Throws<InvalidOperationException>(() => _sync.KeepMine([question.Id]));
        Assert.Throws<InvalidOperationException>(() => _sync.Answer(question.Id, takeTheirs: true));

        Assert.Single(_sync.Questions);
        Assert.Equal(2, _library.GetAll().Count);
    }

    [Fact]
    public async Task A_rename_that_gives_two_playlists_one_name_keeps_both_after_a_restart()
    {
        var (a, b) = (Song("a"), Song("b"));
        _playlists.CreateFrom("Mix", [a]);
        var other = _playlists.CreateFrom("Other", [b]);
        await _sync.AcceptAsync(Peer);
        Theirs("a"); Theirs("b");
        _sync.Run(Peer, Sent());
        _there.Merge(SyncSnapshot.Decode((await _sync.GiveAsync(Peer))!), "me", _theirs, SyncKinds.All, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        foreach (var (id, list) in _there.ListsOf([.. _playlists.GetAll().Select(p => p.Id)], _theirs)) _theirs.Lists[id] = list!;
        _theirs.Lists[other.Id] = _theirs.Lists[other.Id] with { Name = "Mix" };
        _sync.Run(Peer, Sent());

        Close();
        Open();

        Assert.Equal(2, _playlists.GetAll().Count);
        Assert.False(_sync.Scan()); // nothing was merged, so nothing is taken back there
    }

    [Fact]
    public async Task A_favorite_is_not_written_when_favorites_are_not_synced()
    {
        var a = Song("a");
        await _sync.AcceptAsync(Peer);
        var theirs = Theirs("a", favorite: true);
        _sync.Run(Peer, Sent());
        Assert.True(a.IsFavorite);

        _sync.Update(Peer, d => d with { Sync = SyncKinds.All & ~SyncKinds.Favorites });
        _library.ToggleFavorite(a.Id);
        _theirs.Songs[theirs] = _theirs.Songs[theirs] with { Plays = 4 };
        _sync.Run(Peer, Sent());

        Assert.Equal((false, 4), (a.IsFavorite, a.PlayCount));
    }

    [Fact]
    public async Task A_backup_from_before_changes_that_only_came_in_is_noticed()
    {
        Song("a");
        await _sync.AcceptAsync(Peer);
        Theirs("a");
        _sync.Run(Peer, Sent());
        _sync.Scan();
        var backup = Path.Combine(_dir, "backup.db");
        _db.BackupToPath(backup);
        TheirList("Mix", _theirs.Songs.Keys.Single());
        _sync.Run(Peer, Sent()); // nothing changed here by hand

        Close();
        foreach (var file in new[] { DbPath, DbPath + "-wal", DbPath + "-shm" }) File.Delete(file);
        File.Copy(backup, DbPath);
        Open();

        Assert.False(_sync.IsAccepted(Peer));
    }

    [Fact]
    public async Task A_sync_table_that_is_read_only_in_part_is_not_used()
    {
        Song("a");
        await _sync.AcceptAsync(Peer);
        _sync.Run(Peer, Sent());
        using (var raw = new SQLite.SQLiteConnection(DbPath))
        {
            // Two rows by COUNT, but reading the second one fails: sqlite-net then just stops.
            raw.Execute("DROP TABLE SyncPlays");
            raw.Execute("CREATE VIEW SyncPlays AS SELECT 'ffffffffffffffffffffffffffffffff|x' AS Key, 1 AS Count UNION ALL SELECT 'x', abs(-9223372036854775808)");
        }

        Assert.ThrowsAny<Exception>(() => _db.LoadSync());
    }

    [Fact]
    public async Task A_last_played_in_the_future_is_not_taken_over()
    {
        var a = Song("a");
        await _sync.AcceptAsync(Peer);
        var id = Theirs("a");
        _theirs.Songs[id] = _theirs.Songs[id] with { Card = _theirs.Songs[id].Card with { Last = DateTimeOffset.UtcNow.AddYears(5).ToUnixTimeMilliseconds() } };
        var before = a.LastPlayed;

        _sync.Run(Peer, Sent());

        Assert.Equal(before, a.LastPlayed); // not "now" at every sync either
    }

    [Theory]
    [InlineData(true, false, 1)]
    [InlineData(false, false, 0)]
    [InlineData(true, true, 0)] // with a locked keyring the key is another one, and the sync notes would be thrown away
    public void Sync_is_made_at_the_start_when_it_is_on_or_joined_songs_would_go_unnoticed(bool on, bool locked, int made)
    {
        var (shown, future) = (DevMode.ShowV07Features, DevMode.ShowFutureFeatures);
        (DevMode.ShowV07Features, DevMode.ShowFutureFeatures) = (true, true);
        try
        {
            _sync.Update(Peer, d => d with { KeyHash = new string('a', 64), Sync = on ? SyncKinds.All : SyncKinds.None });
            var count = 0;
            var keys = Path.Combine(_dir, "id.enc");
            if (locked) File.WriteAllBytes(keys, [(byte)'N', (byte)'W', (byte)'K', (byte)'S', 2, 3, 0, 0, 0, 0]); // written by a key store that is not there
            using var vm = new DevicesViewModel(_prefs, () => new IdentityService(new KeyStoreService(keys, RandomNumberGenerator.GetBytes(32))))
                { SyncFactory = _ => { count++; return _sync; } };

            vm.StartSyncNotes();

            Assert.Equal(made, count);
        }
        finally { (DevMode.ShowV07Features, DevMode.ShowFutureFeatures) = (shown, future); }
    }

    [Fact]
    public void Settings_have_one_form_only()
    {
        foreach (var prefs in new[] { new Preferences(), new Preferences { EqualizerEnabled = true, EqualizerPreset = "Custom", EqualizerPreamp = 1.5f, EqualizerBands = [1.1f, 0, 0, 0, 0, 0, 0, 0, 0, -3.3f], CrossfadeDurationSeconds = 5 } })
            foreach (var (group, setting) in SyncSettings.Read(prefs)) Assert.Equal(setting.Value, SyncSettings.Clean(group, setting.Value));
        Assert.Equal(4, SyncSettings.Read(new Preferences()).Count);
        Assert.All(SyncSettings.Read(new Preferences()).Values, s => Assert.True(s.IsDefault));
    }
}
