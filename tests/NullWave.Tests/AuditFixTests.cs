using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class AuditFixTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "nw-audit-" + Guid.NewGuid().ToString("N"));
    private readonly DatabaseService _db;
    private readonly PreferencesService _prefs;
    private readonly LibraryService _library;

    public AuditFixTests()
    {
        Directory.CreateDirectory(_root);
        _db = new DatabaseService();
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        _prefs = new PreferencesService(Path.Combine(_root, "prefs.json"));
        _library = new LibraryService(_db, null, _prefs, startBackgroundWork: false);
    }

    public void Dispose()
    {
        _library.Dispose();
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        _prefs.Dispose();
        _db.Dispose();
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private string NewFile(string relative)
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, new byte[] { 1, 2, 3 });
        return path;
    }

    private Track Add(string title, string path)
    {
        var track = new Track { Title = title, Artist = "Artist", FilePath = path };
        Assert.True(_library.Add(track));
        return track;
    }

    [Fact]
    public async Task Exporting_to_the_same_folder_three_times_keeps_every_file()
    {
        var tracks = new[] { new Track { Title = "Song", Artist = "Artist", FilePath = NewFile("source.mp3") } };
        var dest = Path.Combine(_root, "usb");

        for (var i = 0; i < 3; i++)
            Assert.Equal(0, (await new ExportService().ExportToFolderAsync(tracks, dest)).Failed);

        Assert.Equal(3, Directory.GetFiles(dest, "*.mp3").Length);
    }

    [Fact]
    public void Repair_paths_keeps_a_path_whose_whole_folder_is_missing()
    {
        var offline = Add("Offline song", NewFile(Path.Combine("drive", "a.mp3")));
        var deleted = Add("Deleted song", NewFile(Path.Combine("kept", "b.mp3")));
        Directory.Delete(Path.Combine(_root, "drive"), recursive: true);
        File.Delete(deleted.FilePath!);

        var result = _library.RepairPaths(removeDeadEntries: true);

        Assert.Equal((2, 2, 1), result);
        Assert.NotNull(offline.FilePath);
        Assert.Null(deleted.FilePath);
    }

    [Fact]
    public async Task Playlist_import_does_not_download_a_track_the_library_refuses()
    {
        Assert.True(_library.Add(new Track { Title = "Listed Song", Artist = "Artist", Url = "https://www.youtube.com/watch?v=abcdefghijk" }));
        Assert.Equal((0, 0, 1), await ImportListAsync("playlist", "https://www.youtube.com/playlist?list=PLtest"));
        Assert.Empty(Directory.GetFiles(Path.Combine(_root, "downloads")));
    }

    [Fact]
    public async Task A_song_that_a_SoundCloud_set_lists_as_a_number_gets_its_name()
    {
        Assert.Equal((1, 0, 0), await ImportListAsync("soundcloud_set", "https://soundcloud.com/someone/sets/a-set"));
        var song = Assert.Single(_library.GetAll());
        Assert.Equal(("Real Artist", "Real Name"), (song.Artist, song.Title));

        // Again, with a yt-dlp that would hang when asked about the name: a song the library has needs no question.
        Assert.Equal((0, 0, 1), await ImportListAsync("soundcloud_set_hangs", "https://soundcloud.com/someone/sets/a-set").WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task A_SoundCloud_set_can_be_stopped_while_a_name_is_looked_up()
    {
        var stopped = false;
        await ImportListAsync("soundcloud_set_hangs", "https://soundcloud.com/someone/sets/other-set", async service => stopped = await service.StopAllAsync(TimeSpan.FromSeconds(5)));
        Assert.True(stopped);
        Assert.Empty(_library.GetAll());
    }

    private async Task<(int Completed, int Failed, int Skipped)> ImportListAsync(string mode, string url, Func<DownloadService, Task>? whenListed = null)
    {
        var exe = OperatingSystem.IsWindows() ? "FakeYtDlp.exe" : "FakeYtDlp";
        var fake = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "FakeYtDlp", "bin", "Debug", "net10.0", exe);
        var downloads = Path.Combine(_root, "downloads");
        Directory.CreateDirectory(downloads);
        Environment.SetEnvironmentVariable("NULLWAVE_TOOL_YT_DLP", Path.GetFullPath(fake));
        Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", mode);
        Environment.SetEnvironmentVariable("FAKE_YTDLP_OUTDIR", downloads);
        try
        {
            _prefs.Update(p =>
            {
                p.PreventDuplicateDownloads = false;
                p.DownloadDirectory = downloads;
                p.DownloaderConsent = new DownloaderConsent { AcceptedVersion = DownloaderConsent.CurrentVersion, AcceptedAtUtc = DateTime.UtcNow };
            });
            var service = new DownloadService(_library, _prefs, null!);
            (int Completed, int Failed, int Skipped) result = default;
            service.PlaylistBatchCompleted += (_, c, f, s) => result = (c, f, s);

            var listed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            service.PlaylistBatchStarted += (_, _) => listed.TrySetResult();

            var import = service.DownloadPlaylistAsync(url);
            if (whenListed != null)
            {
                await listed.Task.WaitAsync(TimeSpan.FromSeconds(10));
                await whenListed(service);
            }
            await import;
            return result;
        }
        finally
        {
            Environment.SetEnvironmentVariable("NULLWAVE_TOOL_YT_DLP", null);
            Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", null);
            Environment.SetEnvironmentVariable("FAKE_YTDLP_OUTDIR", null);
        }
    }

    [Theory]
    [InlineData("Book.m4b", true)]
    [InlineData("Book.M4B", true)]
    [InlineData("song.opus", true)]
    [InlineData("notes.txt", false)]
    public void The_add_box_accepts_every_audio_type(string file, bool accepted)
        => Assert.Equal(accepted, new UrlParserService().IsSupportedAudioFile(file));

    [Fact]
    public void Reimport_links_a_file_by_the_words_of_the_title()
    {
        var track = Add("Midnight River Drive", NewFile("old.mp3"));
        File.Delete(track.FilePath!);
        var found = NewFile(Path.Combine("downloads", "Artist - Midnight River Drive (official).mp3"));

        Assert.Equal(1, _library.ReimportAssets(Path.Combine(_root, "downloads")));
        Assert.Equal(found, track.FilePath);
    }

    [Fact]
    public void Unreadable_preferences_are_not_overwritten_with_defaults()
    {
        var path = Path.Combine(_root, "locked-prefs.json");
        const string original = "{\"LastPage\":\"Playlists\",\"Version\":2}";
        File.WriteAllText(path, original);

        PreferencesService prefs;
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            prefs = new PreferencesService(path);
        using (prefs)
        {
            prefs.Update(p => p.LastPage = "Library");
            Assert.False(prefs.Save());
        }

        Assert.Equal(original, File.ReadAllText(path));
    }

    [Fact]
    public void Backing_up_over_an_old_backup_replaces_it_and_leaves_no_temp_files()
    {
        Add("Backed up", NewFile("song.mp3"));
        var target = Path.Combine(_root, "backup.db");

        _library.BackupDatabase(target);
        _library.BackupDatabase(target);

        Assert.True(DatabaseService.IsValidDatabase(target));
        Assert.Empty(Directory.GetFiles(_root, "backup.db.tmp*"));
    }

    [Fact]
    public void A_failed_backup_keeps_the_previous_one()
    {
        var target = Path.Combine(_root, "backup.db");
        File.WriteAllText(target, "previous backup");
        Directory.CreateDirectory(target + ".tmp"); // the new copy cannot be written

        Assert.ThrowsAny<Exception>(() => _library.BackupDatabase(target));

        Assert.Equal("previous backup", File.ReadAllText(target));
    }
}
