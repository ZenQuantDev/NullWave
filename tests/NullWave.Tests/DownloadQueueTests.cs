using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")] // shares the fake yt-dlp settings with DownloadServiceTests
public sealed class DownloadQueueTests : IDisposable
{
    private const string Link = "https://youtube.com/watch?v=abcdefghijk";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "nw-queue-" + Guid.NewGuid().ToString("N"));
    private readonly string _downloads;
    private readonly DatabaseService _db;
    private readonly PreferencesService _prefs;
    private readonly LibraryService _library;
    private readonly DownloadQueueStore _queue;
    private readonly DownloadService _service;

    public DownloadQueueTests()
    {
        _downloads = Path.Combine(_root, "downloads");
        Directory.CreateDirectory(_downloads);
        var exe = OperatingSystem.IsWindows() ? "FakeYtDlp.exe" : "FakeYtDlp";
        Environment.SetEnvironmentVariable("NULLWAVE_TOOL_YT_DLP",
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "FakeYtDlp", "bin", "Debug", "net10.0", exe)));
        Environment.SetEnvironmentVariable("FAKE_YTDLP_OUTDIR", _downloads);
        _db = new DatabaseService();
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        _prefs = new PreferencesService(Path.Combine(_root, "prefs.json"));
        _prefs.Update(p =>
        {
            p.DownloadDirectory = _downloads;
            p.DownloaderConsent = new DownloaderConsent { AcceptedVersion = DownloaderConsent.CurrentVersion, AcceptedAtUtc = DateTime.UtcNow };
        });
        _library = new LibraryService(_db, null, _prefs, startBackgroundWork: false);
        _queue = new DownloadQueueStore(QueueFile);
        _service = new DownloadService(_library, _prefs, null!, _queue);
    }

    private string QueueFile => Path.Combine(_root, "queue.json");

    public void Dispose()
    {
        foreach (var name in new[] { "NULLWAVE_TOOL_YT_DLP", "FAKE_YTDLP_MODE", "FAKE_YTDLP_OUTDIR" }) Environment.SetEnvironmentVariable(name, null);
        _library.Dispose();
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        _prefs.Dispose();
        _db.Dispose();
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private static void Mode(string mode) => Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", mode);

    private async Task<(string Id, Task Run)> StartHalfDownloadAsync()
    {
        Mode("partial");
        var id = Guid.NewGuid().ToString();
        var run = _service.DownloadAsync(id, Link, isInteractive: false, title: "Song", artist: "Artist");
        for (var i = 0; i < 200 && Directory.GetFiles(_downloads).Length == 0; i++) await Task.Delay(50);
        Assert.Single(Directory.GetFiles(_downloads)); // the half file is there
        return (id, run);
    }

    [Fact]
    public async Task Stopping_ends_yt_dlp_removes_half_files_and_keeps_the_queue()
    {
        var (id, run) = await StartHalfDownloadAsync();
        var idle = false;
        _service.BecameIdle += () => idle = true;
        Assert.True(_service.IsBusy);

        Assert.True(await _service.StopAllAsync(TimeSpan.FromSeconds(10)));
        await run;

        Assert.True(idle);
        Assert.Empty(Directory.GetFiles(_downloads));
        Assert.Equal(id, Assert.Single(new DownloadQueueStore(QueueFile).Tracks).TrackId); // read again from disk
        Assert.Empty(_queue.Failures);
    }

    [Fact]
    public async Task Removing_a_track_ends_its_download_and_forgets_it()
    {
        var (id, run) = await StartHalfDownloadAsync();

        _service.CancelTrack(id);
        await run.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Empty(Directory.GetFiles(_downloads));
        Assert.Empty(_queue.Tracks);
        Assert.Empty(_queue.Failures);
    }

    [Fact]
    public async Task A_failed_download_is_listed_once_until_it_works()
    {
        Mode("error");
        var id = Guid.NewGuid();
        await _service.DownloadAsync(id.ToString(), Link, isInteractive: false, title: "Song", artist: "Artist");
        await _service.DownloadAsync(id.ToString(), Link, isInteractive: false, title: "Song", artist: "Artist");
        var failed = Assert.Single(new DownloadQueueStore(QueueFile).Failures);
        Assert.Empty(_queue.Tracks);

        // Still broken: the track is not left behind in the library without a file.
        await _service.RetryAsync(failed);
        Assert.Empty(_library.GetAll());
        Assert.Single(_queue.Failures);

        Mode("success");
        await _service.RetryAsync(failed);
        Assert.Equal(id, Assert.Single(_library.GetAll()).Id);
        Assert.Empty(_queue.Failures);
    }

    [Fact]
    public async Task An_interrupted_playlist_stays_in_the_queue()
    {
        _queue.AddPlaylist(new QueuedPlaylist("https://youtube.com/playlist?list=PL1", 0));
        Mode("hang");
        var run = _service.DownloadPlaylistAsync("https://youtube.com/playlist?list=PL1", 25);
        await Task.Delay(300);
        await _service.StopAllAsync(TimeSpan.FromSeconds(10));
        await run;
        Assert.Equal(25, Assert.Single(new DownloadQueueStore(QueueFile).Playlists).MixLimit);
    }

    [Fact]
    public async Task Stopping_a_playlist_keeps_finished_songs_and_forgets_the_rest()
    {
        Mode("playlist_second_hangs");
        (int Done, int Failed, int Skipped)? result = null;
        _service.PlaylistBatchCompleted += (_, done, failed, skipped) => result = (done, failed, skipped);
        var run = _service.DownloadPlaylistAsync("https://youtube.com/playlist?list=PL2");
        for (var i = 0; i < 400 && Directory.GetFiles(_downloads, "*.part").Length == 0; i++) await Task.Delay(50);
        Assert.Single(Directory.GetFiles(_downloads, "*.part")); // the second song is running

        var import = Assert.Single(_service.ActivePlaylists);
        import.Stop();
        await run.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.True(import.IsStopped);
        Assert.Equal((1, 0, 0), result);
        Assert.Equal("First", Assert.Single(_library.GetAll()).Title);
        Assert.Empty(Directory.GetFiles(_downloads, "*.part"));
        Assert.False(_service.IsBusy);
        var saved = new DownloadQueueStore(QueueFile); // read again from disk: nothing continues at the next start
        Assert.Empty(saved.Playlists);
        Assert.Empty(saved.Tracks);
        Assert.Empty(saved.Failures);
    }

    [Fact]
    public async Task A_playlist_that_breaks_between_two_songs_still_reports_its_end()
    {
        Mode("playlist_second_hangs"); // two songs; it breaks before the second starts
        var ends = new System.Collections.Generic.List<(int Done, int Failed, int Skipped)>();
        _service.PlaylistBatchCompleted += (_, done, failed, skipped) => ends.Add((done, failed, skipped));

        await _service.DownloadPlaylistAsync("https://youtube.com/playlist?list=PL3",
            onTrackStarted: (_, number, _) => { if (number == 2) throw new IOException("The disk is full"); });

        Assert.Equal((1, 0, 0), Assert.Single(ends)); // else the progress message stays on screen for good
        Assert.Equal("The disk is full", Assert.Single(_queue.Failures).Error);
    }

    [Fact]
    public void A_damaged_queue_file_starts_empty()
    {
        File.WriteAllText(QueueFile, "{ not json");
        var queue = new DownloadQueueStore(QueueFile);
        Assert.Empty(queue.Tracks);
        queue.AddTrack(new QueuedTrack("1", Link, "Song", "Artist"));
        Assert.Single(new DownloadQueueStore(QueueFile).Tracks);
    }

    [Fact]
    public async Task A_second_launch_reaches_the_first_one()
    {
        using var stop = new CancellationTokenSource();
        var got = new System.Collections.Concurrent.ConcurrentQueue<string>();
        var listening = SingleInstancePipe.ListenAsync(_root, got.Enqueue, stop.Token);

        Assert.True(await Task.Run(() => SingleInstancePipe.Send(_root, SingleInstancePipe.Show)));
        for (var i = 0; i < 100 && got.IsEmpty; i++) await Task.Delay(20);
        Assert.True(await Task.Run(() => SingleInstancePipe.Send(_root + "/", "nullwave://p/x"))); // same folder, written differently
        for (var i = 0; i < 100 && got.Count < 2; i++) await Task.Delay(20);

        Assert.Equal(["show", "nullwave://p/x"], got.ToArray());
        await stop.CancelAsync();
        await listening;
    }
}
