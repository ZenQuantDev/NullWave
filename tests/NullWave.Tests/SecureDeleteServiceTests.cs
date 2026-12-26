using System;
using System.IO;
using System.Linq;
using NullWave.Helpers;
using NullWave.Services;
using NullWave.Services.Security;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public class SecureDeleteServiceTests : IDisposable
{
    private readonly string _dataDir = NullWavePaths.DataDir;

    public SecureDeleteServiceTests()
    {
        if (!_dataDir.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Refusing to run: data folder is not a temp folder.");

        Directory.CreateDirectory(_dataDir);
        Cleanup();
    }

    public void Dispose() => Cleanup();

    private void Cleanup()
    {
        try
        {
            foreach (var entry in Directory.GetFileSystemEntries(_dataDir))
            {
                if (Directory.Exists(entry)) Directory.Delete(entry, recursive: true);
                else File.Delete(entry);
            }
        }
        catch { /* best effort between tests */ }
    }

    private KeyStoreService MakeStore() =>
        new(Path.Combine(_dataDir, "keys.enc"), System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

    [Fact]
    public void DeleteApiKeys_removes_the_keystore_file()
    {
        var store = MakeStore();
        store.SaveKey("A", "1");
        var service = new SecureDeleteService(store);

        service.DeleteApiKeys();

        Assert.False(File.Exists(Path.Combine(_dataDir, "keys.enc")));
    }

    [Fact]
    public void DeleteLogs_removes_every_log_file_but_leaves_the_folder()
    {
        var logDir = NullWavePaths.LogsDir;
        Directory.CreateDirectory(logDir);
        File.WriteAllText(Path.Combine(logDir, "a.log"), "x");
        File.WriteAllText(Path.Combine(logDir, "b.log"), "y");
        var service = new SecureDeleteService(MakeStore());

        service.DeleteLogs();

        Assert.Empty(Directory.GetFiles(logDir, "*.log"));
        Assert.True(Directory.Exists(logDir));
    }

    [Fact]
    public void A_pending_wipe_empties_the_folder_at_the_next_start_but_keeps_the_lock()
    {
        var dir = Path.Combine(Path.GetTempPath(), "nw-pending-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(dir, "art"));
        try
        {
            File.WriteAllText(Path.Combine(dir, "library.db"), "db");
            File.WriteAllText(Path.Combine(dir, "art", "a.jpg"), "x");
            File.WriteAllText(Path.Combine(dir, "single.instance.lock"), "");
            Assert.False(SecureDeleteService.FinishPendingWipe(dir));          // no marker: nothing is touched
            Assert.True(File.Exists(Path.Combine(dir, "library.db")));

            File.WriteAllText(Path.Combine(dir, "wipe.pending"), "1");
            File.WriteAllText(Path.Combine(dir, "library.db.pre-restore-wal"), "old");
            Assert.True(SecureDeleteService.FinishPendingWipe(dir));

            Assert.Equal(["single.instance.lock"], Directory.GetFileSystemEntries(dir).Select(f => Path.GetFileName(f)).ToArray());
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    [Fact]
    public void The_backup_before_a_wipe_copies_the_library_and_settings_but_not_keys()
    {
        var data = Path.Combine(Path.GetTempPath(), "nw-wipe-data-" + Guid.NewGuid().ToString("N"));
        var root = Path.Combine(Path.GetTempPath(), "nw-wipe-root-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(data);
        try
        {
            File.WriteAllText(Path.Combine(data, "library.db"), "db");
            File.WriteAllText(Path.Combine(data, "library.db-wal"), "wal");
            File.WriteAllText(Path.Combine(data, "prefs.json"), "{}");
            File.WriteAllText(Path.Combine(data, "keys.enc"), "secret");

            var target = SecureDeleteService.BackupBeforeWipe(data, root, new DateTime(2026, 12, 14, 18, 30, 0));

            Assert.Equal(Path.Combine(root, "NullWave-before-wipe-20261214-183000"), target);
            Assert.Equal(["library.db", "library.db-wal", "library.settings.zip", "prefs.json"], Directory.GetFiles(target!).Select(f => Path.GetFileName(f)!).OrderBy(n => n).ToArray());
            Assert.Null(SecureDeleteService.BackupBeforeWipe(Path.Combine(data, "nothing-here"), root));   // nothing to copy: no empty folder

            // A copy that fails must be heard of, and leaves no half copy: the caller stops the wipe.
            var copies = Directory.GetDirectories(root).Length;
            using (new FileStream(Path.Combine(data, "prefs.json"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Assert.ThrowsAny<IOException>(() => SecureDeleteService.BackupBeforeWipe(data, root, new DateTime(2026, 12, 14, 18, 31, 0)));
            Assert.Equal(copies, Directory.GetDirectories(root).Length);
        }
        finally
        {
            try { Directory.Delete(data, true); } catch (IOException) { }
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    [Fact]
    public void DeleteEverything_removes_files_inside_subfolders_not_just_top_level()
    {
        Directory.CreateDirectory(NullWavePaths.BackupsDir);
        Directory.CreateDirectory(NullWavePaths.DownloadsDir);
        var backupFile = Path.Combine(NullWavePaths.BackupsDir, "library-20260101-000000.db");
        var downloadFile = Path.Combine(NullWavePaths.DownloadsDir, "song.mp3");
        File.WriteAllText(backupFile, "fake backup");
        File.WriteAllText(downloadFile, "fake mp3");
        var service = new SecureDeleteService(MakeStore());

        var recycled = new System.Collections.Generic.List<string>();

        var (moved, failed) = service.DeleteEverything(recycle: f => { recycled.Add(f); File.Delete(f); return true; });

        Assert.False(File.Exists(backupFile));
        Assert.False(File.Exists(downloadFile));
        Assert.Equal([downloadFile], recycled);
        Assert.Equal((1, 0), (moved, failed)); // the song went through the Recycle Bin hook, not a hard delete
    }

    [Fact]
    public void Kept_music_and_settings_survive_and_a_song_that_cannot_be_recycled_is_not_deleted()
    {
        Directory.CreateDirectory(NullWavePaths.DownloadsDir);
        var song = Path.Combine(NullWavePaths.DownloadsDir, "a.mp3");
        var prefs = Path.Combine(_dataDir, "prefs.json");
        File.WriteAllText(song, "x"); File.WriteAllText(prefs, "{}"); File.WriteAllText(Path.Combine(_dataDir, "library.db"), "db");
        var service = new SecureDeleteService(MakeStore());

        service.DeleteEverything(new WipeOptions(KeepMusic: true, KeepSettings: true), recycle: _ => throw new InvalidOperationException("must not be called"));
        Assert.True(File.Exists(song)); Assert.True(File.Exists(prefs)); Assert.False(File.Exists(Path.Combine(_dataDir, "library.db")));

        var (moved, failed) = service.DeleteEverything(recycle: _ => false);   // the Recycle Bin refuses
        Assert.Equal((0, 1), (moved, failed));
        Assert.True(File.Exists(song));   // left in place, never hard-deleted
        Assert.False(File.Exists(prefs));
    }

    [Fact]
    public void Songs_moved_to_the_trash_folder_on_a_drive_without_a_recycle_bin_survive_the_wipe()
    {
        Directory.CreateDirectory(NullWavePaths.DownloadsDir);
        File.WriteAllText(Path.Combine(NullWavePaths.DownloadsDir, "a.mp3"), "x");
        var service = new SecureDeleteService(MakeStore());

        Assert.Equal((1, 0), service.DeleteEverything(recycle: RecycleBin.FallbackRecycle));
        service.ScheduleLeftoverWipe(new WipeOptions());
        SecureDeleteService.FinishPendingWipe(_dataDir);

        Assert.Single(Directory.GetFiles(Path.Combine(NullWavePaths.DownloadsDir, RecycleBin.FallbackFolder)));
        Directory.Delete(NullWavePaths.DownloadsDir, true);
    }

    [Fact]
    public void The_wipe_marker_carries_what_to_spare_to_the_next_start()
    {
        var service = new SecureDeleteService(MakeStore());
        File.WriteAllText(Path.Combine(_dataDir, "prefs.json"), "{}");
        File.WriteAllText(Path.Combine(_dataDir, "library.db"), "db");
        service.ScheduleLeftoverWipe(new WipeOptions(KeepSettings: true));

        Assert.True(SecureDeleteService.FinishPendingWipe(_dataDir));

        Assert.True(File.Exists(Path.Combine(_dataDir, "prefs.json")));
        Assert.False(File.Exists(Path.Combine(_dataDir, "library.db")));
    }

    [Fact]
    public void Every_folder_NullWave_makes_is_removed_from_a_data_folder_the_user_chose()
    {
        var folders = typeof(NullWavePaths).GetProperties().Where(p => p.Name.EndsWith("Dir", StringComparison.Ordinal) && p.PropertyType == typeof(string))
            .Select(p => (string)p.GetValue(null)!)
            .Where(d => string.Equals(Path.GetDirectoryName(d), Path.TrimEndingDirectorySeparator(_dataDir), StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.Contains(NullWavePaths.SoundPrintsDir, folders);
        foreach (var folder in folders) Directory.CreateDirectory(folder);
        var service = new SecureDeleteService(MakeStore());

        service.ScheduleLeftoverWipe();
        SecureDeleteService.FinishPendingWipe(_dataDir);

        Assert.DoesNotContain(folders, d => Directory.Exists(d));
    }

    [Fact]
    public void DeleteEverything_handles_large_files_without_throwing()
    {
        var bigFile = Path.Combine(_dataDir, "library.db");
        File.WriteAllBytes(bigFile, new byte[3 * 1024 * 1024]);
        var service = new SecureDeleteService(MakeStore());

        var ex = Record.Exception(() => service.DeleteEverything());

        Assert.Null(ex);
        Assert.False(File.Exists(bigFile));
    }

    [Fact]
    public void A_folder_the_user_chose_loses_only_NullWave_files_and_links_are_not_followed()
    {
        var dir = Path.Combine(Path.GetTempPath(), "nw-shared-" + Guid.NewGuid().ToString("N"));
        var outside = Path.Combine(Path.GetTempPath(), "nw-outside-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(dir, "Album"));
        Directory.CreateDirectory(Path.Combine(dir, "art"));
        Directory.CreateDirectory(outside);
        try
        {
            string[] mine = [Path.Combine(dir, "my.mp3"), Path.Combine(dir, "library.m3u"), Path.Combine(dir, "Album", "x.mp3"), Path.Combine(outside, "far.mp3")];
            foreach (var file in mine) File.WriteAllText(file, "x");
            File.WriteAllText(Path.Combine(dir, "library.db"), "db");
            File.WriteAllText(Path.Combine(dir, "wipe.pending"), "1");
            File.WriteAllText(Path.Combine(dir, "library.db.pre-restore-wal"), "old");
            File.WriteAllText(Path.Combine(dir, "removed-files.txt"), "x"); // or removed tracks stay hidden after a wipe
            File.WriteAllText(Path.Combine(dir, "sync-counter"), "x");
            LinkFolder(Path.Combine(dir, "art", "link"), outside);

            Assert.True(SecureDeleteService.FinishPendingWipe(dir));

            Assert.All(mine, file => Assert.True(File.Exists(file), file));
            Assert.False(File.Exists(Path.Combine(dir, "library.db")));
            Assert.False(Directory.Exists(Path.Combine(dir, "art")));
            Assert.False(File.Exists(Path.Combine(dir, "library.db.pre-restore-wal")));
            Assert.False(File.Exists(Path.Combine(dir, "removed-files.txt")));
            Assert.False(File.Exists(Path.Combine(dir, "sync-counter")));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
            try { Directory.Delete(outside, true); } catch (IOException) { }
        }
    }

    // A junction on Windows, which unlike a symbolic link needs no extra rights.
    private static void LinkFolder(string link, string target)
    {
        if (!OperatingSystem.IsWindows()) { Directory.CreateSymbolicLink(link, target); return; }
        using var mklink = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"")
            { CreateNoWindow = true, UseShellExecute = false })!;
        mklink.WaitForExit();
        Assert.True(Directory.Exists(link));
    }

    [Fact]
    public void DeleteEverything_refuses_outside_a_temp_or_data_folder()
    {
        var outsidePath = Path.Combine(Path.GetTempPath(), "..", "not-nullwave-data");
        Assert.Throws<InvalidOperationException>(() => SecureDeleteService.EnsureSafeToWipe(outsidePath));
    }
}