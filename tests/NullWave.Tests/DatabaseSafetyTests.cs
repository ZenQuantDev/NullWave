using System;
using System.IO;
using System.Linq;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using SQLite;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public class DatabaseSafetyTests : IDisposable
{
    private readonly string _dbPath = NullWavePaths.DatabasePath;
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "nw-db-" + Guid.NewGuid().ToString("N"));

    public DatabaseSafetyTests()
    {
        if (!NullWavePaths.DataDir.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Refusing to run: data folder is not a temp folder.");

        Directory.CreateDirectory(_tempDir);
        Cleanup();
    }

    public void Dispose()
    {
        Cleanup();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }

    private void Cleanup()
    {
        File.Delete(Path.Combine(Path.GetDirectoryName(_dbPath)!, "keep-covers"));
        foreach (var file in Directory.GetFiles(Path.GetDirectoryName(_dbPath)!, "library.db*"))
            try { File.Delete(file); } catch { }
    }

    private void CreateDbWithTrack(string path, string title)
    {
        using var conn = new SQLiteConnection(path);
        conn.CreateTable<TrackRecord>();
        conn.Insert(new TrackRecord { Id = Guid.NewGuid().ToString(), Title = title, Artist = "A" });
    }

    [Fact]
    public void A_damaged_database_never_becomes_a_backup()
    {
        var source = Path.Combine(_tempDir, "source.db");
        var target = Path.Combine(_tempDir, "backup.db");
        File.WriteAllText(source, "this is not a database");

        bool copied;
        try { copied = DatabaseService.CopyIfValid(source, target); }
        catch (SQLiteException) { copied = false; } // callers log this
        Assert.False(copied);
        Assert.Empty(Directory.GetFiles(_tempDir, "backup.db*"));

        File.Delete(source);
        CreateDbWithTrack(source, "Good");
        Assert.True(DatabaseService.CopyIfValid(source, target));
        Assert.True(DatabaseService.IsValidDatabase(target));
        Assert.Equal([target], Directory.GetFiles(_tempDir, "backup.db*"));
    }

    [Fact]
    public void A_backup_of_a_WAL_library_leaves_no_journal_files()
    {
        var source = Path.Combine(_tempDir, "source.db");
        var target = Path.Combine(_tempDir, "backup.db");
        CreateDbWithTrack(source, "Good");
        using (var conn = new SQLiteConnection(source)) conn.ExecuteScalar<string>("PRAGMA journal_mode=WAL;");

        Assert.True(DatabaseService.CopyIfValid(source, target));
        Assert.Equal([target], Directory.GetFiles(_tempDir, "backup.db*"));
    }

    [Fact]
    public void An_invalid_restore_file_is_rejected_and_the_current_database_is_kept()
    {
        CreateDbWithTrack(_dbPath, "Current");
        File.WriteAllText(_dbPath + ".restoring", "this is not a database");

        using var db = new DatabaseService();

        Assert.Equal("Current", db.LoadAll().Single().Title);
        Assert.False(File.Exists(_dbPath + ".restoring"));
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(_dbPath)!, "library.db.restoring.rejected-*"));
    }

    [Fact]
    public void A_valid_restore_replaces_the_database_and_keeps_the_previous_one()
    {
        CreateDbWithTrack(_dbPath, "Current");
        CreateDbWithTrack(_dbPath + ".restoring", "Restored");

        using var db = new DatabaseService();

        Assert.Equal("Restored", db.LoadAll().Single().Title);
        Assert.True(DatabaseService.IsValidDatabase(
            Directory.GetFiles(Path.Combine(Path.GetDirectoryName(_dbPath)!, "backups"), "before-restore-*.db").Last()));
    }

    private string Touch(string path, DateTime lastWrite)
    {
        File.WriteAllText(path, "x");
        File.SetLastWriteTime(path, lastWrite);
        return path;
    }

    [Fact]
    public void A_new_version_gets_its_own_backup_once()
    {
        var path = Path.Combine(_tempDir, "library.db");
        var backups = Path.Combine(_tempDir, "backups");
        CreateDbWithTrack(path, "Old");

        DatabaseService.BackupBeforeUpgrade(path, backups, "0.6.6");
        DatabaseService.BackupBeforeUpgrade(path, backups, "0.6.6");
        var first = Assert.Single(Directory.GetFiles(backups));
        DatabaseService.BackupBeforeUpgrade(path, backups, "0.7.0");

        Assert.True(DatabaseService.IsValidDatabase(first));
        Assert.Equal(2, Directory.GetFiles(backups, "before-*.db").Length);
        Assert.Null(DatabaseService.TryParseBackupTime(first)); // so pruning leaves it alone
    }

    [Fact]
    public void Only_the_newest_upgrade_backups_are_kept_and_other_copies_are_left_alone()
    {
        var path = Path.Combine(_tempDir, "library.db");
        var backups = Directory.CreateDirectory(Path.Combine(_tempDir, "backups")).FullName;
        CreateDbWithTrack(path, "Now");
        for (var i = 1; i <= 7; i++)
        {
            File.WriteAllText(Path.Combine(backups, $"before-0.{10 - i}.0-schema1-2020010{i}-000000.db"), "old");
            File.WriteAllText(Path.Combine(backups, $"before-0.{10 - i}.0-schema1-2020010{i}-000000.settings.zip"), "old");
        }
        var others = new[] { "before-restore-20200101-000000.db", "before-sync-20200101-000000.db", "library-20200101-000000.db" };
        foreach (var name in others) File.WriteAllText(Path.Combine(backups, name), "kept");

        DatabaseService.BackupBeforeUpgrade(path, backups, "9.0.0-schema9");

        var left = Directory.GetFiles(backups).Select(f => Path.GetFileName(f)!).ToList();
        Assert.All(others, name => Assert.Contains(name, left));
        Assert.Equal(["20200104", "20200105", "20200106", "20200107"], left.Where(n => n.Contains("-schema1-") && n.EndsWith(".db")).Select(n => n.Split('-')[^2]).Order());
        Assert.Equal(4, left.Count(n => n.Contains("-schema1-") && n.EndsWith(".settings.zip")));
        Assert.Single(left, n => n.StartsWith("before-9.0.0-schema9-") && n.EndsWith(".db"));
    }

    [Fact]
    public void A_picture_over_100_MB_comes_back_with_its_backup()
    {
        var root = Directory.CreateTempSubdirectory("nw-big-").FullName;
        try
        {
            var data = Directory.CreateDirectory(Path.Combine(root, "data")).FullName;
            var backup = Path.Combine(root, "mine.db");
            CreateDbWithTrack(backup, "Saved");
            var picture = Path.Combine(Directory.CreateDirectory(Path.Combine(data, "art")).FullName, "custom_big.gif");
            using (var file = File.Create(picture)) file.SetLength(101L * 1024 * 1024);
            Assert.True(SettingsSnapshot.Write(data, SettingsSnapshot.PathFor(backup)));
            File.Delete(picture);

            Assert.Equal(RestoreCheck.Ready, DatabaseService.StageRestore(backup, Path.Combine(data, "library.db.restoring")));
            SettingsSnapshot.ApplyPending(data);

            Assert.Equal(101L * 1024 * 1024, new FileInfo(picture).Length);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void Covers_are_kept_when_the_library_could_not_be_read()
    {
        using var db = new DatabaseService();
        using (var other = new SQLiteConnection(_dbPath)) other.Execute("DROP TABLE Tracks");
        using var library = new LibraryService(db, null, null, startBackgroundWork: false);
        Directory.CreateDirectory(NullWavePaths.ArtCacheDir);
        var cover = Path.Combine(NullWavePaths.ArtCacheDir, "custom_keep.jpg");
        File.WriteAllText(cover, "x");

        Assert.True(db.LoadFailed);
        Assert.Equal(0, library.SweepUnusedUserArt());
        Assert.True(File.Exists(cover));
        File.Delete(cover);
    }

    [Fact]
    public void Saving_a_playlist_keeps_the_songs_that_were_not_read()
    {
        using var db = new DatabaseService();
        Track read = new() { Title = "Read" }, unread = new() { Title = "Unread" }, taken = new() { Title = "Taken out" };
        foreach (var t in new[] { read, unread, taken }) db.Insert(t);
        var list = new Playlist { Name = "Mix", Tracks = [read, unread, taken] };
        db.SavePlaylist(list);

        typeof(DatabaseService).GetProperty(nameof(DatabaseService.LoadFailed))!.SetValue(db, true);
        var partly = Assert.Single(db.LoadPlaylists([read, taken]));
        partly.Tracks.Remove(taken);
        db.SavePlaylist(partly);

        Assert.Equal([read.Id, unread.Id], Assert.Single(db.LoadPlaylists([read, unread, taken])).Tracks.Select(t => t.Id));
    }

    [Fact]
    public void Saving_a_playlist_keeps_rows_the_load_did_not_reach()
    {
        using var db = new DatabaseService();
        Track one = new() { Title = "One" }, two = new() { Title = "Two" };
        db.Insert(one);
        db.Insert(two);
        var list = new Playlist { Name = "Mix", Tracks = [one] };
        db.SavePlaylist(list);
        typeof(DatabaseService).GetProperty(nameof(DatabaseService.LoadFailed))!.SetValue(db, true);
        var partly = Assert.Single(db.LoadPlaylists([one, two]));
        // A row the load stopped before: its song was read, the row was not.
        using (var other = new SQLiteConnection(_dbPath))
            other.Insert(new PlaylistTrackRecord { PlaylistId = list.Id.ToString(), TrackId = two.Id.ToString(), SortOrder = 1 });

        db.SavePlaylist(partly);

        Assert.Equal([one.Id, two.Id], Assert.Single(db.LoadPlaylists([one, two])).Tracks.Select(t => t.Id));
    }

    [Fact]
    public void An_old_upgrade_copy_that_cannot_be_deleted_does_not_make_new_ones_at_every_start()
    {
        var backups = Path.Combine(_tempDir, "backups");
        var path = Path.Combine(_tempDir, "library.db");
        Directory.CreateDirectory(backups);
        CreateDbWithTrack(path, "A");
        for (var day = 1; day <= 5; day++) File.WriteAllText(Path.Combine(backups, $"before-0.1.{day}-schema1-2000010{day}-000000.db"), "x");
        // Its settings copy is a folder, which File.Delete refuses.
        Directory.CreateDirectory(SettingsSnapshot.PathFor(Path.Combine(backups, "before-0.1.1-schema1-20000101-000000.db")));

        DatabaseService.BackupBeforeUpgrade(path, backups, "9.9.9-schema1");

        Assert.Equal("9.9.9-schema1", File.ReadAllText(Path.Combine(_tempDir, "last-version.txt")));
    }

    [Fact]
    public void Playlists_with_the_same_name_are_not_merged_when_the_songs_could_not_be_read()
    {
        using var db = new DatabaseService();
        Track one = new() { Title = "One" }, two = new() { Title = "Two" };
        db.Insert(one);
        db.Insert(two);
        db.SavePlaylist(new Playlist { Name = "Mix", Tracks = new([one]) });
        db.SavePlaylist(new Playlist { Name = "Mix", Tracks = new([two]) });
        using var other = new SQLiteConnection(db.DbPath);
        other.Execute("ALTER TABLE Tracks RENAME TO Unreadable");
        try
        {
            using var library = new LibraryService(db, null, null, startBackgroundWork: false);
            _ = new PlaylistService(db, library);
        }
        finally { other.Execute("ALTER TABLE Unreadable RENAME TO Tracks"); }

        Assert.Equal(2, other.ExecuteScalar<int>("SELECT COUNT(*) FROM Playlists WHERE Name = 'Mix'"));
        Assert.Equal(2, other.ExecuteScalar<int>("SELECT COUNT(*) FROM PlaylistTracks WHERE TrackId IN (?, ?)", one.Id.ToString(), two.Id.ToString()));
        foreach (var list in db.LoadPlaylists([]).Where(p => p.Name == "Mix")) db.DeletePlaylist(list.Id);
        db.Delete(one.Id);
        db.Delete(two.Id);
    }

    [Fact]
    public void A_damaged_library_is_set_aside_and_the_newest_good_backup_opens()
    {
        var backups = NullWavePaths.BackupsDir;
        Directory.CreateDirectory(backups);
        foreach (var other in Directory.GetFiles(backups, "*.db")) File.Delete(other); // left by other tests
        var good = Path.Combine(backups, "library-20260101-000000.db");
        var bad = Path.Combine(backups, "library-20260102-000000.db");
        try
        {
            CreateDbWithTrack(good, "From backup");
            File.WriteAllText(bad, "newer, but not a database");
            File.WriteAllText(_dbPath, new string('x', 20000));

            using var db = new DatabaseService();

            Assert.True(db.Recovery!.FromBackup);
            Assert.Equal("From backup", db.LoadAll().Single().Title);
            Assert.Single(Directory.GetFiles(Path.GetDirectoryName(_dbPath)!, "library.db.damaged-*"));
        }
        finally { File.Delete(good); File.Delete(bad); }
    }

    [Fact]
    public void A_backup_brings_its_settings_back_and_writes_only_known_files()
    {
        var root = Directory.CreateTempSubdirectory("nw-snap-").FullName;
        try
        {
            var data = Directory.CreateDirectory(Path.Combine(root, "data")).FullName;
            var backup = Path.Combine(root, "mine.db");
            CreateDbWithTrack(backup, "Saved");
            Directory.CreateDirectory(Path.Combine(data, "art"));
            File.WriteAllText(Path.Combine(data, "prefs.json"), "old");
            File.WriteAllText(Path.Combine(data, "art", "custom_1.jpg"), "cover");
            File.WriteAllText(Path.Combine(data, "art", "thumb.jpg"), "downloadable");
            File.WriteAllText(Path.Combine(data, "keys.enc"), "secret");
            Assert.True(SettingsSnapshot.Write(data, SettingsSnapshot.PathFor(backup)));

            using (var zip = System.IO.Compression.ZipFile.Open(SettingsSnapshot.PathFor(backup), System.IO.Compression.ZipArchiveMode.Update))
            {
                Assert.Equal(["art/custom_1.jpg", "prefs.json"], zip.Entries.Select(e => e.FullName).Order());
                zip.CreateEntry("../outside.txt");
                zip.CreateEntry("keys.enc");
            }

            File.WriteAllText(Path.Combine(data, "prefs.json"), "new");
            File.Delete(Path.Combine(data, "art", "custom_1.jpg"));
            Assert.Equal(RestoreCheck.Ready, DatabaseService.StageRestore(backup, Path.Combine(data, "library.db.restoring")));
            SettingsSnapshot.ApplyPending(data);

            Assert.Equal("old", File.ReadAllText(Path.Combine(data, "prefs.json")));
            Assert.Equal("cover", File.ReadAllText(Path.Combine(data, "art", "custom_1.jpg")));
            Assert.Equal("secret", File.ReadAllText(Path.Combine(data, "keys.enc")));
            Assert.False(File.Exists(Path.Combine(root, "outside.txt")));
            Assert.Single(Directory.GetFiles(Path.Combine(data, "backups"), "before-restore-*.settings.zip"));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void A_read_only_settings_copy_and_an_earlier_restore_are_both_left_alone()
    {
        var root = Directory.CreateTempSubdirectory("nw-ro-").FullName;
        var zip = SettingsSnapshot.PathFor(Path.Combine(root, "mine.db"));
        try
        {
            File.WriteAllText(zip, "not a zip");
            File.SetAttributes(zip, FileAttributes.ReadOnly);
            SettingsSnapshot.Stage(Path.Combine(root, "mine.db"), root);
            SettingsSnapshot.ApplyPending(root); // must not throw
            Assert.False(File.Exists(Path.Combine(root, "settings.restoring.zip")));

            var earlier = Path.Combine(root, "before-restore-1.db");
            File.WriteAllText(earlier, "db");
            File.WriteAllText(SettingsSnapshot.PathFor(earlier), "its settings");
            SettingsSnapshot.PairWith(Path.Combine(root, "before-restore-2.db"));
            Assert.True(File.Exists(SettingsSnapshot.PathFor(earlier)));
        }
        finally
        {
            File.SetAttributes(zip, FileAttributes.Normal);
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Recovery_prefers_automatic_backups_over_a_manual_one()
    {
        var dir = Directory.CreateTempSubdirectory("nw-pick-").FullName;
        try
        {
            var db = Path.Combine(dir, "library.db");
            var backups = Directory.CreateDirectory(Path.Combine(dir, "backups")).FullName;
            CreateDbWithTrack(Path.Combine(backups, "nullwave_backup_20260101_0900.db"), "Old manual");
            CreateDbWithTrack(Path.Combine(backups, "library-20261201-000000.db"), "Automatic");
            File.WriteAllText(db, "damaged");

            Assert.True(DatabaseService.ReplaceDamaged(db, backups).FromBackup);

            using var conn = new SQLiteConnection(db);
            Assert.Equal("Automatic", conn.Table<TrackRecord>().Single().Title);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Recovery_takes_the_copy_made_before_the_first_sync_when_it_is_the_newest()
    {
        var dir = Directory.CreateTempSubdirectory("nw-presync-").FullName;
        try
        {
            var db = Path.Combine(dir, "library.db");
            var backups = Directory.CreateDirectory(Path.Combine(dir, "backups")).FullName;
            CreateDbWithTrack(Path.Combine(backups, "before-0.7.1-schema13-20260118-120000.db"), "January");
            CreateDbWithTrack(Path.Combine(backups, "before-sync-20260301-120000.db"), "March");
            File.WriteAllText(db, "damaged");

            Assert.True(DatabaseService.ReplaceDamaged(db, backups).FromBackup);

            using var conn = new SQLiteConnection(db);
            Assert.Equal("March", conn.Table<TrackRecord>().Single().Title);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Backups_from_a_wrong_clock_neither_push_out_real_ones_nor_win_a_recovery()
    {
        var dir = Directory.CreateTempSubdirectory("nw-future-").FullName;
        try
        {
            var db = Path.Combine(dir, "library.db");
            var backups = Directory.CreateDirectory(Path.Combine(dir, "backups")).FullName;
            foreach (var day in new[] { "01", "02", "03" })
                CreateDbWithTrack(Path.Combine(backups, $"library-209906{day}-120000.db"), "Wrong clock");
            CreateDbWithTrack(Path.Combine(backups, "library-20260102-120000.db"), "Real");

            DatabaseService.PruneOldBackups(backups, 3);
            Assert.Equal(["library-20260102-120000.db", "library-20990602-120000.db", "library-20990603-120000.db"],
                Directory.GetFiles(backups).Select(Path.GetFileName).Order());

            File.WriteAllText(db, "damaged");
            Assert.True(DatabaseService.ReplaceDamaged(db, backups).FromBackup);
            using var conn = new SQLiteConnection(db);
            Assert.Equal("Real", conn.Table<TrackRecord>().Single().Title);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Theory]
    [InlineData(99, RestoreCheck.NewerVersion)]
    [InlineData(null, RestoreCheck.Damaged)]
    public void A_backup_that_cannot_be_used_is_refused_when_chosen(int? version, RestoreCheck expected)
    {
        var backup = _dbPath + ".chosen";
        var staged = _dbPath + ".restoring";
        if (version is null) File.WriteAllText(backup, "not a database");
        else
        {
            CreateDbWithTrack(backup, "Future");
            using var conn = new SQLiteConnection(backup);
            conn.Execute($"PRAGMA user_version = {version};");
        }

        Assert.Equal(expected, DatabaseService.StageRestore(backup, staged));
        Assert.False(File.Exists(staged));
    }

    [Fact]
    public void A_library_with_damaged_pages_is_recovered_too()
    {
        using (var conn = new SQLiteConnection(_dbPath))
        {
            conn.CreateTable<TrackRecord>();
            conn.RunInTransaction(() =>
            {
                for (var i = 0; i < 500; i++)
                    conn.Insert(new TrackRecord { Id = Guid.NewGuid().ToString(), Title = new string('t', 200), Artist = "A" });
            });
        }
        // Keep the start (the schema), junk the rest: what a half-finished copy or a sync tool leaves.
        var bytes = File.ReadAllBytes(_dbPath);
        Array.Fill(bytes, (byte)0x5A, bytes.Length / 2, bytes.Length - bytes.Length / 2);
        File.WriteAllBytes(_dbPath, bytes);

        using var db = new DatabaseService();

        Assert.NotNull(db.Recovery);
    }

    [Fact]
    public void A_library_left_at_version_11_with_full_paths_gets_them_tokenized()
    {
        var full = Path.Combine(NullWavePaths.DataDir, "downloads", "a.mp3");
        using (var conn = new SQLiteConnection(_dbPath))
        {
            conn.CreateTable<TrackRecord>();
            conn.Insert(new TrackRecord { Id = Guid.NewGuid().ToString(), Title = "Old", Artist = "A", FilePath = full });
            conn.Execute("PRAGMA user_version = 11;");
        }

        using var db = new DatabaseService();

        Assert.Equal(DatabaseService.CurrentSchemaVersion, db.SchemaVersion);
        using var check = new SQLiteConnection(_dbPath);
        Assert.StartsWith(PathHelper.DataToken, check.Table<TrackRecord>().Single().FilePath);
    }

    private static readonly string[] IdentityColumns = { "ContentHash", "Fingerprint", "AcoustId", "MbRecordingId" };

    [Fact]
    public void A_version_12_library_gets_the_identity_columns_and_keeps_its_data()
    {
        CreateDbWithTrack(_dbPath, "Old");
        using (var conn = new SQLiteConnection(_dbPath))
        {
            conn.Execute("DROP INDEX Tracks_ContentHash;");
            foreach (var column in IdentityColumns) conn.Execute($"ALTER TABLE Tracks DROP COLUMN {column};");
            conn.Execute("PRAGMA user_version = 12;");
        }

        for (var open = 0; open < 2; open++) // the second start must change nothing
        {
            using var db = new DatabaseService();
            Assert.Equal(13, db.SchemaVersion);
            var track = db.LoadAll().Single();
            Assert.Equal("Old", track.Title);
            Assert.Null(track.ContentHash);
            Assert.Null(TrackKey.For(track));
        }

        using var check = new SQLiteConnection(_dbPath);
        Assert.Empty(IdentityColumns.Except(check.GetTableInfo("Tracks").Select(c => c.Name)));
        Assert.Equal(1, check.ExecuteScalar<int>("SELECT COUNT(*) FROM sqlite_master WHERE type = 'index' AND name = 'Tracks_ContentHash';"));
    }

    // The marker 0.6.6 leaves: a build with the same version number but a newer schema skipped the backup.
    [Fact]
    public void A_schema_change_gets_a_backup_even_when_the_app_version_is_the_same()
    {
        CreateDbWithTrack(_dbPath, "Old");
        using (var conn = new SQLiteConnection(_dbPath)) conn.Execute("PRAGMA user_version = 12;");
        var marker = Path.Combine(Path.GetDirectoryName(_dbPath)!, "last-version.txt");
        File.WriteAllText(marker, AppVersionInfo.Current);
        var before = Directory.Exists(NullWavePaths.BackupsDir) ? Directory.GetFiles(NullWavePaths.BackupsDir, "before-*-schema13-*.db") : [];
        foreach (var file in before) File.Delete(file);

        using (new DatabaseService()) { }

        var backup = Assert.Single(Directory.GetFiles(NullWavePaths.BackupsDir, "before-*-schema13-*.db"));
        using (var conn = new SQLiteConnection(backup, SQLiteOpenFlags.ReadOnly))
            Assert.Equal(12, conn.ExecuteScalar<int>("PRAGMA user_version;"));
        File.Delete(backup);
    }

    [Fact]
    public void Identity_values_survive_a_backup_and_restore()
    {
        var backup = Path.Combine(_tempDir, "backup.db");
        using (var conn = new SQLiteConnection(backup))
        {
            conn.CreateTable<TrackRecord>();
            conn.Insert(TrackRecord.FromTrack(new Track { Title = "T", ContentHash = "c", Fingerprint = "f", AcoustId = "a", MbRecordingId = "m" }));
            conn.Execute("PRAGMA user_version = 13;");
        }

        Assert.Equal(RestoreCheck.Ready, DatabaseService.StageRestore(backup, _dbPath + ".restoring"));
        using var db = new DatabaseService();

        var track = db.LoadAll().Single();
        Assert.Equal(("c", "f", "a", "m"), (track.ContentHash, track.Fingerprint, track.AcoustId, track.MbRecordingId));
    }

    [Fact]
    public void No_backup_yet_means_one_is_due()
    {
        var db = Touch(Path.Combine(_tempDir, "library.db"), new DateTime(2026, 9, 1));
        Assert.True(DatabaseService.BackupIsDue(db, _tempDir, new DateTime(2026, 9, 21, 9, 0, 0)));
    }

    [Fact]
    public void A_backup_under_24_hours_old_is_enough()
    {
        var db = Touch(Path.Combine(_tempDir, "library.db"), new DateTime(2026, 9, 21, 8, 0, 0));
        Touch(Path.Combine(_tempDir, "library-20260920-120000.db"), DateTime.Now);
        Assert.False(DatabaseService.BackupIsDue(db, _tempDir, new DateTime(2026, 9, 21, 9, 0, 0)));
    }

    [Fact]
    public void An_old_backup_is_not_replaced_if_the_database_did_not_change()
    {
        var db = Touch(Path.Combine(_tempDir, "library.db"), new DateTime(2026, 9, 1));
        Touch(Path.Combine(_tempDir, "library-20260915-120000.db"), DateTime.Now);
        Assert.False(DatabaseService.BackupIsDue(db, _tempDir, new DateTime(2026, 9, 21, 9, 0, 0)));
    }

    [Fact]
    public void An_old_backup_is_replaced_once_the_database_changed()
    {
        var db = Touch(Path.Combine(_tempDir, "library.db"), new DateTime(2026, 9, 20));
        Touch(Path.Combine(_tempDir, "library-20260915-120000.db"), DateTime.Now);
        Assert.True(DatabaseService.BackupIsDue(db, _tempDir, new DateTime(2026, 9, 21, 9, 0, 0)));
    }

    [Fact]
    public void A_backup_dated_in_the_future_does_not_stop_new_ones()
    {
        var db = Touch(Path.Combine(_tempDir, "library.db"), new DateTime(2026, 9, 21, 8, 0, 0));
        Touch(Path.Combine(_tempDir, "library-20260918-120000.db"), DateTime.Now);
        Touch(Path.Combine(_tempDir, "library-20270921-120000.db"), DateTime.Now); // made while the clock was a year ahead
        Assert.True(DatabaseService.BackupIsDue(db, _tempDir, new DateTime(2026, 9, 21, 9, 0, 0)));
    }

    [Fact]
    public void Schema_version_advances_and_misclassified_radio_is_repaired()
    {
        // 1. Setup: create a raw DB with a misclassified track and an old schema version
        Guid trackId = Guid.NewGuid();
        using (var rawConn = new SQLiteConnection(_dbPath))
        {
            rawConn.CreateTable<TrackRecord>();
            rawConn.Insert(new TrackRecord
            {
                Id = trackId.ToString(),
                Title = "Radiohead - Creep",
                Artist = "Radiohead",
                Source = "YouTube",
                MediaType = "Radio" // Wrongly classified by the old buggy logic
            });
            // Simulate an old DB that hasn't run migration 8 yet
            rawConn.Execute("PRAGMA user_version = 7;");
        }

        // 2. Re-open via DatabaseService to trigger the repair migration
        using (var db = new DatabaseService())
        {
            Assert.True(db.SchemaVersion >= 8, $"Schema version should be >= 8, but was {db.SchemaVersion}");

            var loaded = db.LoadAll().FirstOrDefault(t => t.Id == trackId);
            Assert.NotNull(loaded);
            
            // 2.6 Verify the repair migration fixed it
            Assert.Equal(MediaType.Music, loaded.MediaType);
        }
    }

    [Fact]
    public async Task Schema_migrations_run_only_once_across_reopens()
    {
        // First open: runs migrations 1-8 synchronously, 9 asynchronously
        using (var db = new DatabaseService())
        {
            var v1 = db.SchemaVersion;
            Assert.True(v1 >= 8);
        }

        // Wait for the async migration 9 (path tokenization) to complete
        await Task.Delay(300);

        int v2;
        using (var db = new DatabaseService())
        {
            // Wait for migration 9 to complete on this open as well
            await Task.Delay(300);
            v2 = db.SchemaVersion;
            Assert.True(v2 >= 8);
        }

        // Third open: should not run any migrations
        using (var db = new DatabaseService())
        {
            await Task.Delay(100); // Give migration 9 a chance to complete if it's still running
            Assert.Equal(v2, db.SchemaVersion);
        }
    }

    [Fact]
    public void Playlist_cover_and_creation_date_survive_a_round_trip()
    {
        var cover = Path.Combine(NullWavePaths.ArtCacheDir, "cover-test.jpg");
        // Ensure directory exists for the test file path construction
        Directory.CreateDirectory(NullWavePaths.ArtCacheDir); 
        
        var created = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

        using var db = new DatabaseService();
        
        // Save a playlist with a custom art path inside the data dir
        db.SavePlaylist(new Playlist 
        { 
            Name = "Test Playlist", 
            DateCreated = created, 
            CustomArtPath = cover 
        });

        // Verify raw DB storage uses the <NW_DATA> token
        using (var raw = new SQLiteConnection(_dbPath, SQLiteOpenFlags.ReadOnly))
        {
            var record = raw.Table<PlaylistRecord>().Single();
            Assert.NotNull(record.CustomArtPath);
            Assert.StartsWith(PathHelper.DataToken, record.CustomArtPath);
        }

        // Load back via service and verify resolution + date persistence
        var loaded = db.LoadPlaylists(new()).Single();
        
        Assert.Equal(Path.GetFullPath(cover), loaded.CustomArtPath);
        Assert.Equal(created, loaded.DateCreated);
    }
}