using System;
using System.IO;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class OrphanSweepTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "nw-orphan-sweep-" + Guid.NewGuid().ToString("N"));
    private readonly DatabaseService _db;
    private readonly LibraryService _library;

    public OrphanSweepTests()
    {
        Directory.CreateDirectory(_root);
        _db = new DatabaseService();
        foreach (var track in _db.LoadAll())
            _db.Delete(track.Id);
        _library = new LibraryService(_db, null, null, startBackgroundWork: false);
    }

    public void Dispose()
    {
        _library.Dispose();
        foreach (var track in _db.LoadAll())
            _db.Delete(track.Id);
        _db.Dispose();
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    [Fact]
    public async Task Guard_refuses_empty_library_without_moving_files_or_asking_confirmation()
    {
        var orphan = Path.Combine(_root, "orphan.mp3");
        File.WriteAllText(orphan, "orphan");
        var askedForConfirmation = false;

        var result = await OrphanSweepCoordinator.SweepAsync(
            _library, _root, _root, (_, _) =>
            {
                askedForConfirmation = true;
                return Task.FromResult(true);
            });

        Assert.True(result.GuardRefused);
        Assert.Equal(0, result.Moved);
        Assert.False(askedForConfirmation);
        Assert.True(File.Exists(orphan));
    }

    [Fact]
    public async Task Confirmed_sweep_moves_only_orphans_and_preserves_collision_destination()
    {
        var known = Path.Combine(_root, "known.mp3");
        var orphan = Path.Combine(_root, "orphan.mp3");
        var orphanDirectory = Path.Combine(_root, "_orphans");
        var collision = Path.Combine(orphanDirectory, "orphan.mp3");
        Directory.CreateDirectory(orphanDirectory);
        File.WriteAllText(known, "known");
        File.WriteAllText(orphan, "orphan");
        File.WriteAllText(collision, "existing");
        _library.Add(new Track { Title = "Known", Artist = "Artist", FilePath = known, Source = TrackSource.Local });

        var result = await OrphanSweepCoordinator.SweepAsync(
            _library, _root, _root, (_, _) => Task.FromResult(true));

        Assert.False(result.GuardRefused);
        Assert.False(result.Cancelled);
        Assert.Equal(1, result.Moved);
        Assert.True(File.Exists(known));
        Assert.False(File.Exists(orphan));
        Assert.Equal("existing", File.ReadAllText(collision));
        Assert.Equal(2, Directory.GetFiles(orphanDirectory).Length);
        var movedFile = Assert.Single(Array.FindAll(Directory.GetFiles(orphanDirectory), path => path != collision));
        Assert.Equal("orphan", File.ReadAllText(movedFile));
        Assert.Equal("orphan_1.mp3", Path.GetFileName(movedFile));
    }

    [Fact]
    public async Task A_library_that_was_read_only_in_part_moves_and_relinks_nothing()
    {
        var known = Path.Combine(_root, "known.mp3");
        var unread = Path.Combine(_root, "Artist - Song.mp3"); // its song could not be read
        File.WriteAllText(known, "known");
        File.WriteAllText(unread, "unread");
        _library.Add(new Track { Title = "Known", Artist = "Artist", FilePath = known, Source = TrackSource.Local });
        var missing = new Track { Title = "Song", Artist = "Artist", FilePath = Path.Combine(_root, "gone.mp3"), Source = TrackSource.Local };
        _library.Add(missing);
        typeof(DatabaseService).GetProperty(nameof(DatabaseService.LoadFailed))!.SetValue(_db, true);

        var result = await OrphanSweepCoordinator.SweepAsync(_library, _root, _root, (_, _) => Task.FromResult(true));

        Assert.True(result.GuardRefused);
        Assert.True(File.Exists(unread));
        Assert.False(_library.TryRelink(missing));
    }

    [Fact]
    public void Dry_run_changes_nothing_and_known_files_are_not_swept()
    {
        var known = Path.Combine(_root, "known.mp3");
        var orphan = Path.Combine(_root, "orphan.mp3");
        File.WriteAllText(known, "known");
        File.WriteAllText(orphan, "orphan");
        _library.Add(new Track { Title = "Known", Artist = "Artist", FilePath = known, Source = TrackSource.Local });

        var result = _library.SweepOrphanedFiles(_root, dryRun: true);

        Assert.Equal(2, result.Scanned);
        Assert.Equal(1, result.Orphaned);
        Assert.Equal(0, result.Moved);
        Assert.True(File.Exists(known));
        Assert.True(File.Exists(orphan));
        Assert.False(Directory.Exists(Path.Combine(_root, "_orphans")));
    }

    [Fact]
    public async Task Sweeping_a_user_picked_folder_moves_only_files_NullWave_wrote()
    {
        // The user pointed downloads at their own music folder. Their songs there are not NullWave's.
        var userFolder = Path.Combine(_root, "my-music");
        var defaultFolder = Path.Combine(_root, "default");
        Directory.CreateDirectory(userFolder);
        Directory.CreateDirectory(defaultFolder);
        var known = Path.Combine(userFolder, "known [nw-11111111].mp3");
        var ourOrphan = Path.Combine(userFolder, "left over [nw-22222222].mp3");
        var usersOwnSong = Path.Combine(userFolder, "my own song.mp3");
        foreach (var f in new[] { known, ourOrphan, usersOwnSong }) File.WriteAllText(f, "audio");
        _library.Add(new Track { Title = "Known", Artist = "Artist", FilePath = known, Source = TrackSource.Local });

        var result = await OrphanSweepCoordinator.SweepAsync(_library, userFolder, defaultFolder, (_, _) => Task.FromResult(true));

        Assert.Equal(1, result.Moved);
        Assert.False(File.Exists(ourOrphan));
        Assert.True(File.Exists(usersOwnSong));
        Assert.True(File.Exists(known));
    }

    [Fact]
    public async Task Picking_a_folder_still_sweeps_old_downloads_in_the_default_folder()
    {
        var userFolder = Path.Combine(_root, "my-music");
        var defaultFolder = Path.Combine(_root, "default");
        Directory.CreateDirectory(userFolder);
        Directory.CreateDirectory(defaultFolder);
        var known = Path.Combine(defaultFolder, "known.mp3");
        var oldOrphan = Path.Combine(defaultFolder, "old download.mp3"); // from before the setting worked
        var usersOwnSong = Path.Combine(userFolder, "my own song.mp3");
        foreach (var f in new[] { known, oldOrphan, usersOwnSong }) File.WriteAllText(f, "audio");
        _library.Add(new Track { Title = "Known", Artist = "Artist", FilePath = known, Source = TrackSource.Local });

        var result = await OrphanSweepCoordinator.SweepAsync(_library, userFolder, defaultFolder, (_, _) => Task.FromResult(true));

        Assert.Equal(1, result.Moved);
        Assert.False(File.Exists(oldOrphan));
        Assert.True(File.Exists(Path.Combine(defaultFolder, "_orphans", "old download.mp3")));
        Assert.True(File.Exists(usersOwnSong));
        Assert.True(File.Exists(known));
    }

    [Fact]
    public async Task Stale_old_folder_is_skipped_and_the_chosen_folder_is_still_swept()
    {
        var userFolder = Path.Combine(_root, "my-music");
        var defaultFolder = Path.Combine(_root, "default");
        Directory.CreateDirectory(userFolder);
        Directory.CreateDirectory(defaultFolder);
        var known = Path.Combine(userFolder, "known [nw-11111111].mp3");
        var ourOrphan = Path.Combine(userFolder, "left over [nw-22222222].mp3");
        File.WriteAllText(known, "audio");
        File.WriteAllText(ourOrphan, "audio");
        // Old folder: 10 files, none in the library -> its safety check trips.
        for (var i = 0; i < 10; i++) File.WriteAllText(Path.Combine(defaultFolder, $"old {i}.mp3"), "audio");
        _library.Add(new Track { Title = "Known", Artist = "Artist", FilePath = known, Source = TrackSource.Local });

        var result = await OrphanSweepCoordinator.SweepAsync(_library, userFolder, defaultFolder, (_, _) => Task.FromResult(true));

        Assert.False(result.GuardRefused);
        Assert.Equal(1, result.SkippedFolders);
        Assert.Equal(1, result.Moved);
        Assert.False(File.Exists(ourOrphan));
        Assert.Equal(10, Directory.GetFiles(defaultFolder).Length); // skipped folder untouched
    }

    [Fact]
    public async Task Stale_links_are_repaired_automatically_instead_of_refusing()
    {
        // The user's files moved (new drive letter, copied folder); the library still points at the old place.
        var prefs = new PreferencesService();
        var previous = prefs.Current.DownloadDirectory;
        var chosen = Path.Combine(NullWavePaths.DownloadsDir, "moved-" + Guid.NewGuid().ToString("N"));
        var oldPlace = Path.Combine(_root, "old-place");
        Directory.CreateDirectory(chosen);
        Directory.CreateDirectory(oldPlace);
        try
        {
            prefs.Update(p => p.DownloadDirectory = chosen);
            var library = new LibraryService(_db, null, prefs, startBackgroundWork: false); // not disposed: it would close the shared _db
            for (var i = 0; i < 10; i++)
            {
                var oldPath = Path.Combine(oldPlace, $"song {i}.mp3");
                File.WriteAllText(oldPath, "audio");
                var track = new Track { Title = $"Song {i}", Artist = "Artist", FilePath = oldPath, Source = TrackSource.Local };
                Assert.True(library.Add(track));
                File.Move(oldPath, Path.Combine(chosen, $"Song {i} [nw-{track.Id.ToString("N")[..8]}].mp3"));
            }

            var result = await OrphanSweepCoordinator.SweepAsync(
                library, chosen, Path.Combine(_root, "default"), (_, _) => Task.FromResult(true));

            Assert.False(result.GuardRefused);
            Assert.Equal(10, result.Relinked);
            Assert.Equal(0, result.Orphaned);
            Assert.Equal(10, Directory.GetFiles(chosen).Length); // nothing moved: they were never orphans
            Assert.All(library.GetAll(), t => Assert.True(File.Exists(t.FilePath)));
        }
        finally
        {
            prefs.Update(p => p.DownloadDirectory = previous);
            try { Directory.Delete(chosen, recursive: true); } catch { }
        }
    }

    [Fact]
    public void A_chosen_folder_keeps_the_built_in_folder_in_the_list()
    {
        var def = Path.Combine(_root, "default");
        var builtIn = Assert.Single(NullWavePaths.ManagedDownloadFolders(def + Path.DirectorySeparatorChar, def));
        Assert.False(builtIn.OnlyMarked); // trailing slash still counts as the same folder
        var picked = NullWavePaths.ManagedDownloadFolders(Path.Combine(_root, "mine"), def);
        Assert.Equal(2, picked.Count);
        Assert.True(picked[0].OnlyMarked);
        Assert.Equal((def, false), picked[1]);
    }

    [Fact]
    public async Task Missing_configured_directory_uses_default_and_reports_fallback()
    {
        var configured = Path.Combine(_root, "missing");
        var fallback = Path.Combine(_root, "default");
        Directory.CreateDirectory(fallback);
        var known = Path.Combine(fallback, "known.mp3");
        File.WriteAllText(known, "known");
        File.WriteAllText(Path.Combine(fallback, "orphan.mp3"), "orphan");
        _library.Add(new Track { Title = "Known", Artist = "Artist", FilePath = known, Source = TrackSource.Local });
        var result = await OrphanSweepCoordinator.SweepAsync(
            _library,
            configured,
            fallback,
            (_, _) => Task.FromResult(false));

        Assert.True(result.UsedFallback);
        Assert.True(Directory.Exists(fallback));
        Assert.True(result.Cancelled);
    }
}
