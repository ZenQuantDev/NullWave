using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")] 
public class DownloadServiceTests : IDisposable
{
    private readonly string _downloadDir;
    private readonly DownloadService _service;
    private readonly PreferencesService _prefs = null!;

    public DownloadServiceTests()
    {
        var baseDir = new DirectoryInfo(AppContext.BaseDirectory);
        var testsDir = baseDir.Parent?.Parent?.Parent?.Parent;
        
        if (testsDir == null)
            throw new DirectoryNotFoundException("Could not locate the 'tests' directory from AppContext.BaseDirectory.");

        var fakeExe = Path.Combine(testsDir.FullName, "FakeYtDlp", "bin", "Debug", "net10.0", 
            OperatingSystem.IsWindows() ? "FakeYtDlp.exe" : "FakeYtDlp");
            
        if (!File.Exists(fakeExe))
            throw new FileNotFoundException($"FakeYtDlp not found at {fakeExe}. Ensure the ProjectReference is correct and the solution is built.");

        Environment.SetEnvironmentVariable("NULLWAVE_TOOL_YT_DLP", fakeExe);
        
        _downloadDir = NullWavePaths.DownloadsDir;
        Directory.CreateDirectory(_downloadDir);
        Environment.SetEnvironmentVariable("FAKE_YTDLP_OUTDIR", _downloadDir);

        _prefs = new PreferencesService();
        var consent = new DownloaderConsent
        {
            AcceptedVersion = DownloaderConsent.CurrentVersion,
            AcceptedAtUtc = DateTime.UtcNow
        };
        _prefs.Update(p => p.DownloaderConsent = consent);

        _service = new DownloadService(null!, _prefs, null!);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("NULLWAVE_TOOL_YT_DLP", null);
        Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", null);
        Environment.SetEnvironmentVariable("FAKE_YTDLP_OUTDIR", null);
    }

    [Fact]
    public async Task Successful_download_fires_Completed_event()
    {
        Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", "success");
        
        string? completedPath = null;
        _service.DownloadCompleted += (id, path, isInteractive) => completedPath = path;

        await _service.DownloadAsync("track-1", "https://youtube.com/watch?v=abc", isInteractive: false);

        Assert.NotNull(completedPath);
        Assert.True(File.Exists(completedPath));
    }

    private NullWave.Services.Plugins.YtDlpDownloadProvider AvailableProvider() =>
        new(_service, _prefs, () => Task.FromResult<string?>("fake")) { State = NullWave.Plugins.Contracts.PluginState.Available };

    [Fact]
    public async Task Provider_reports_a_failed_download_as_failure()
    {
        Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", "error");

        var result = await AvailableProvider().DownloadAsync("https://youtube.com/watch?v=FAILS",
            new NullWave.Plugins.Contracts.DownloadOptions());

        Assert.False(result.Success);
        Assert.False(string.IsNullOrEmpty(result.ErrorMessage));
    }

    [Fact]
    public async Task Provider_reports_a_finished_download_with_its_file()
    {
        Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", "success");

        var result = await AvailableProvider().DownloadAsync("https://youtube.com/watch?v=WORKS",
            new NullWave.Plugins.Contracts.DownloadOptions());

        Assert.True(result.Success);
        Assert.True(File.Exists(result.FilePath));
    }

    [Fact]
    public async Task Download_is_refused_when_the_active_provider_is_switched_off()
    {
        Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", "success");
        string? failure = null, completed = null;
        _service.DownloadFailed += (_, reason, _) => failure = reason;
        _service.DownloadCompleted += (_, path, _) => completed = path;
        _service.DownloadsAllowed = () => false;

        await _service.DownloadAsync("off-1", "https://youtube.com/watch?v=OFF", isInteractive: false);

        Assert.Contains("turned off", failure);
        Assert.Null(completed);
    }

    [Fact]
    public async Task Duplicate_URL_returns_silently_and_does_not_hang()
    {
        Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", "hang"); 
        
        var cts1 = new CancellationTokenSource();
        var task1 = _service.DownloadAsync("track-1", "https://youtube.com/watch?v=DUPLICATE", isInteractive: false, ct: cts1.Token);

        await Task.Delay(500); 

        string? failedReason = null;
        _service.DownloadFailed += (id, reason, isInteractive) => failedReason = reason;

        var task2 = _service.DownloadAsync("track-2", "https://youtube.com/watch?v=DUPLICATE", isInteractive: false);
        
        await Task.WhenAny(task2, Task.Delay(2000));

        Assert.True(task2.IsCompleted, "Duplicate request should return immediately, not hang.");
        Assert.Null(failedReason);
        
        cts1.Cancel();
        await Task.WhenAny(task1, Task.Delay(1000));
    }

    [Fact]
    public async Task Cancelled_while_queued_removes_URL_from_active_downloads()
    {
        Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", "hang");
        
        _service.UpdateConcurrencyLimit(1);

        var cts1 = new CancellationTokenSource();
        var task1 = _service.DownloadAsync("track-1", "https://youtube.com/watch?v=FIRST", isInteractive: false, ct: cts1.Token);
        await Task.Delay(500); 

        var cts2 = new CancellationTokenSource();
        var task2 = _service.DownloadAsync("track-2", "https://youtube.com/watch?v=QUEUED", isInteractive: false, ct: cts2.Token);
        await Task.Delay(200); 

        cts2.Cancel();
        await Task.WhenAny(task2, Task.Delay(1000));

        Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", "success");
        
        bool completed = false;
        _service.DownloadCompleted += (id, path, isInteractive) => { if (id == "track-3") completed = true; };
        
        _service.UpdateConcurrencyLimit(2); 
        
        await _service.DownloadAsync("track-3", "https://youtube.com/watch?v=QUEUED", isInteractive: false);

        Assert.True(completed, "The URL was permanently stuck in _activeDownloads after being cancelled while queued.");

        cts1.Cancel();
    }

    [Fact]
    public async Task Job_receives_title_artist_and_trackId_when_provided()
    {
        Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", "success");

        await _service.DownloadAsync("track-title-1", "https://youtube.com/watch?v=TITLEJOB",
            isInteractive: false, title: "My Song", artist: "My Artist");

        var job = _service.ActiveJobs.FirstOrDefault(j => j.Url == "https://youtube.com/watch?v=TITLEJOB");
        Assert.NotNull(job);
        Assert.Equal("My Song", job!.Title);
        Assert.Equal("My Artist", job.Artist);
        Assert.Equal("track-title-1", job.TrackId);
    }

    [Fact]
    public void UpdateJobMetadata_updates_the_matching_active_job()
    {
        Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", "hang");
        var cts = new CancellationTokenSource();

        _ = _service.DownloadAsync("track-meta-1", "https://youtube.com/watch?v=METAJOB",
            isInteractive: false, ct: cts.Token);
        Thread.Sleep(300); 

        _service.UpdateJobMetadata("track-meta-1", "Real Title", "Real Artist");

        var job = _service.ActiveJobs.FirstOrDefault(j => j.TrackId == "track-meta-1");
        Assert.NotNull(job);
        Assert.Equal("Real Title", job!.Title);
        Assert.Equal("Real Artist", job.Artist);

        cts.Cancel();
    }
    
    [Theory]
    [InlineData(false, "mp3",  true,  "bestaudio[ext=m4a]/bestaudio/best")]
    [InlineData(true,  "best", true,  "bestaudio[ext=m4a]/bestaudio/best")]
    [InlineData(true,  "mp3",  true,  "bestaudio/best")]
    [InlineData(false, "mp3",  false, "bestaudio/best")]
    public void Format_selector_forces_m4a_only_on_windows_native_containers(
        bool useFfmpeg, string format, bool isWindows, string expected)
        => Assert.Equal(expected, DownloadService.ChooseFormatSelector(useFfmpeg, format, isWindows));

        [Fact]
    public async Task Changing_limit_mid_download_does_not_throw_or_lose_the_track()
    {
        Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", "hang");
        string? failure = null;
        _service.DownloadFailed += (_, reason, _) => failure = reason;
        
        var cts = new CancellationTokenSource();
        var t1 = _service.DownloadAsync("a", "https://youtube.com/watch?v=LIM1", isInteractive: false, ct: cts.Token);
        var t2 = _service.DownloadAsync("b", "https://youtube.com/watch?v=LIM2", isInteractive: false, ct: cts.Token);
        await Task.Delay(500);

        _service.UpdateConcurrencyLimit(3);
        _service.UpdateConcurrencyLimit(1);
        cts.Cancel();
        await Task.WhenAll(t1, t2);

        Assert.DoesNotContain("disposed", failure ?? "", StringComparison.OrdinalIgnoreCase);

        Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", "success");
        bool done = false;
        _service.DownloadCompleted += (_, _, _) => done = true;
        await _service.DownloadAsync("c", "https://youtube.com/watch?v=LIM3", isInteractive: false);
        Assert.True(done);
    }

    [Theory]
    [InlineData("https://www.youtube.com/watch?list=PLx&v=abc", "https://www.youtube.com/watch?v=abc")]
    [InlineData("https://www.youtube.com/watch?v=abc&list=RDabc&index=3&start_radio=1", "https://www.youtube.com/watch?v=abc")]
    [InlineData("https://www.youtube.com/watch?v=abc&t=30s&list=PLx", "https://www.youtube.com/watch?v=abc&t=30s")]
    [InlineData("https://youtu.be/abc?list=PLx", "https://youtu.be/abc")]
    [InlineData("https://www.youtube.com/watch?v=abc", "https://www.youtube.com/watch?v=abc")]
    public void StripListParam_keeps_the_video_and_drops_the_list(string input, string expected)
        => Assert.Equal(expected, DownloadService.StripListParam(input));

    [Fact]
    public async Task Limit_changes_settle_to_the_requested_number_of_permits()
    {
        foreach (var step in new[] { 5, 1, 5, 3, 1, 3 })
        {
            _service.UpdateConcurrencyLimit(step);
            // Shrinking absorbs permits on thread-pool tasks; a busy CI runner can take longer than a fixed delay.
            for (var waited = 0; _service.AvailablePermits != step && waited < 5000; waited += 25) await Task.Delay(25);
            Assert.Equal(step, _service.AvailablePermits);
        }
    }

    [Fact]
    public async Task Rapid_limit_flips_do_not_leave_the_gate_stuck()
    {
        _service.UpdateConcurrencyLimit(5); _service.UpdateConcurrencyLimit(1); _service.UpdateConcurrencyLimit(5);
        for (var waited = 0; _service.AvailablePermits != 5 && waited < 5000; waited += 25) await Task.Delay(25);
        Assert.Equal(5, _service.AvailablePermits);
    }

    [Fact]
    public async Task A_second_interactive_download_does_not_cancel_the_first()
    {
        Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", "hang");
        string? failed = null;
        _service.DownloadFailed += (id, reason, _) => { if (id == "first") failed = reason; };
        var cts = new CancellationTokenSource();
        var t1 = _service.DownloadAsync("first",  "https://youtube.com/watch?v=INT1", ct: cts.Token);   // interactive by default
        await Task.Delay(500);
        var t2 = _service.DownloadAsync("second", "https://youtube.com/watch?v=INT2", ct: cts.Token);
        await Task.Delay(500);
        Assert.Null(failed);
        cts.Cancel();
        await Task.WhenAll(t1, t2);
    }

    [Fact]
    public void The_download_list_survives_many_downloads_at_once()
    {
        Parallel.For(0, 2000, i =>
        {
            _service.GetOrCreateJob($"many-{i}", $"https://youtube.com/watch?v=MANY{i}", "Track", "");
            _service.UpdateJobMetadata($"many-{i}", "Title", "Artist");
            _service.PruneCompletedJobs();
        });

        Assert.Equal(25, _service.ActiveJobs.Count);
        Assert.DoesNotContain(null, _service.ActiveJobs);
    }

    [Fact]
    public async Task Skipping_cancels_the_play_download_but_not_one_added_by_hand()
    {
        Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", "hang");
        var failed = new System.Collections.Concurrent.ConcurrentBag<string>();
        _service.DownloadFailed += (id, _, _) => failed.Add(id);
        var cts = new CancellationTokenSource();
        var play = _service.DownloadAsync("play", "https://youtube.com/watch?v=SKIP1", ct: cts.Token, cancelOnSkip: true);
        var added = _service.DownloadAsync("added", "https://youtube.com/watch?v=SKIP2", ct: cts.Token);
        // A download is cancellable once its job exists; the first run probes the tools, which can take a while.
        for (var waited = 0; _service.ActiveJobs.ToArray().Length < 2 && waited < 10000; waited += 50) await Task.Delay(50);

        _service.CancelCurrentDownload();
        await Task.WhenAny(play, Task.Delay(5000));

        Assert.True(play.IsCompleted);
        Assert.False(added.IsCompleted);
        Assert.Equal(["play"], failed.ToArray());
        cts.Cancel();
        await added;
    }

    [Theory]
    [InlineData("""{"id":"123","url":"https://artist.bandcamp.com/track/x"}""", TrackSource.Bandcamp, "https://artist.bandcamp.com/track/x", TrackSource.Bandcamp)]
    [InlineData("""{"id":"9","url":"https://api.example.com/9","webpage_url":"https://soundcloud.com/a/b"}""", TrackSource.SoundCloud, "https://soundcloud.com/a/b", TrackSource.SoundCloud)]
    [InlineData("""{"id":"abcdefghijk","url":"https://www.youtube.com/watch?v=abcdefghijk&pp=x"}""", TrackSource.YouTube, "https://www.youtube.com/watch?v=abcdefghijk", TrackSource.YouTube)]
    [InlineData("""{"id":"abcdefghijk"}""", TrackSource.YouTube, "https://www.youtube.com/watch?v=abcdefghijk", TrackSource.YouTube)]
    [InlineData("""{"id":"123"}""", TrackSource.Bandcamp, null, TrackSource.Unknown)]
    [InlineData("""{"id":"123","url":"http://192.168.1.1/a"}""", TrackSource.Bandcamp, null, TrackSource.Unknown)]
    public void Playlist_entries_keep_their_own_site(string json, TrackSource list, string? url, TrackSource source)
    {
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var link = DownloadService.PlaylistEntryLink(doc.RootElement, list);
        Assert.Equal(url, link?.Url);
        if (link is not { } found) return;
        Assert.Equal(source, found.Source);
        Assert.Equal(source == TrackSource.YouTube, found.Thumbnail != null);
    }

    private async Task<PlaylistReading> ReadListed(string text)
    {
        Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", "playlist_file");
        File.WriteAllText(Path.Combine(_downloadDir, "list.txt"), text);
        using var db = new DatabaseService();
        using var library = new LibraryService(db, null, _prefs, startBackgroundWork: false);
        return await new DownloadService(library, _prefs, null!).ReadPlaylistAsync("https://www.youtube.com/playlist?list=PLx", 0, default);
    }

    [Fact]
    public async Task A_list_is_read_with_its_gone_videos()
    {
        var read = await ReadListed("""
            {"id":"aaaaaaaaaaa","title":"Listed Song","channel":"Artist","playlist_title":"A list"}
            {"id":"bbbbbbbbbbb","title":"[Deleted video]","channel":null}
            {"id":"ccccccccccc","title":"[Private video]"}
            {"id":"ddddddddddd","title":"[Deleted video]","channel":"A band that calls a song so"}
            """);
        Assert.Null(read.Error);
        Assert.Equal("A list", read.Title);
        Assert.Equal([false, true, true, false], read.Entries.Select(e => e.Gone));
        Assert.EndsWith("aaaaaaaaaaa", read.Entries[0].Url);
    }

    [Fact]
    public async Task A_missing_list_is_an_error_and_not_an_empty_list()
    {
        var read = await ReadListed("ERROR: [youtube:tab] PLx: YouTube said: The playlist does not exist.");
        Assert.Contains("does not exist", read.Error);
        Assert.Empty(read.Entries);
    }

    [Fact]
    public async Task Playlist_listing_uses_the_browser_cookies()
    {
        var argsFile = Path.Combine(Path.GetTempPath(), $"fy-{Guid.NewGuid():N}.txt");
        var previous = _prefs.Current.YtDlpBrowserCookies;
        Environment.SetEnvironmentVariable("FAKE_YTDLP_ARGSFILE", argsFile);
        Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", "no_output");
        try
        {
            _prefs.Update(p => p.YtDlpBrowserCookies = "firefox");
            await _service.DownloadPlaylistAsync("https://www.youtube.com/playlist?list=PLcookietest");
            var args = File.ReadAllLines(argsFile);
            Assert.Contains("--flat-playlist", args);
            Assert.Equal("firefox", args[Array.IndexOf(args, "--cookies-from-browser") + 1]);
        }
        finally
        {
            _prefs.Update(p => p.YtDlpBrowserCookies = previous);
            Environment.SetEnvironmentVariable("FAKE_YTDLP_ARGSFILE", null);
            try { File.Delete(argsFile); } catch { }
        }
    }

    [FfmpegFact]
    public async Task A_mix_split_does_not_cut_with_SponsorBlock()
    {
        var argsFile = Path.Combine(Path.GetTempPath(), $"fy-{Guid.NewGuid():N}.txt");
        var album = Path.Combine(Path.GetTempPath(), $"nw-album-{Guid.NewGuid():N}");
        var previous = _prefs.Current.SkipNonMusicParts;
        Environment.SetEnvironmentVariable("FAKE_YTDLP_ARGSFILE", argsFile);
        Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", "no_output");
        try
        {
            _prefs.Update(p => p.SkipNonMusicParts = true);
            await _service.DownloadChaptersAsync("https://www.youtube.com/watch?v=dQw4w9WgXcQ", album, "best", "best");
            var args = File.ReadAllLines(argsFile);
            Assert.Contains("--split-chapters", args);
            Assert.DoesNotContain("--sponsorblock-remove", args);
        }
        finally
        {
            _prefs.Update(p => p.SkipNonMusicParts = previous);
            Environment.SetEnvironmentVariable("FAKE_YTDLP_ARGSFILE", null);
            try { File.Delete(argsFile); } catch { }
            try { Directory.Delete(album, true); } catch { }
        }
    }

    [Fact]
    public async Task A_missing_file_is_never_guessed_from_the_newest_one()
    {
        var other = Path.Combine(_downloadDir, $"unrelated-{Guid.NewGuid():N}.mp3");
        File.WriteAllText(other, "audio");
        try
        {
            var (completed, failed) = await GuessInFolderAsync(_downloadDir, "33333333-cccc");
            Assert.Null(completed);
            Assert.NotNull(failed);
        }
        finally { File.Delete(other); }
    }

    [Fact]
    public async Task Downloads_go_to_the_folder_chosen_in_settings()
    {
        var chosen = Path.Combine(Path.GetTempPath(), $"nw-chosen-{Guid.NewGuid():N}");
        var argsFile = Path.Combine(Path.GetTempPath(), $"fy-{Guid.NewGuid():N}.txt");
        var previous = _prefs.Current.DownloadDirectory;
        Environment.SetEnvironmentVariable("FAKE_YTDLP_ARGSFILE", argsFile);
        Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", "success");
        try
        {
            _prefs.Update(p => p.DownloadDirectory = chosen);
            Assert.Equal(chosen, _service.DownloadDirectory);

            await _service.DownloadAsync("t", "https://www.youtube.com/watch?v=FOLDER1", isInteractive: false);

            var args = File.ReadAllLines(argsFile);
            var output = args[Array.IndexOf(args, "--output") + 1];
            Assert.StartsWith(Path.GetFullPath(chosen), output, StringComparison.OrdinalIgnoreCase);
            Assert.True(Directory.Exists(chosen));
        }
        finally
        {
            _prefs.Update(p => p.DownloadDirectory = previous);
            Environment.SetEnvironmentVariable("FAKE_YTDLP_ARGSFILE", null);
            try { File.Delete(argsFile); } catch { }
            try { Directory.Delete(chosen, recursive: true); } catch { }
        }
    }

    // yt-dlp exits 0 without printing a path, so the service has to look for the file.
    private async Task<(string? Completed, string? Failed)> GuessInFolderAsync(string folder, string trackId)
    {
        var previous = _prefs.Current.DownloadDirectory;
        using var db = new DatabaseService();
        using var library = new LibraryService(db, null, null, startBackgroundWork: false);
        var service = new DownloadService(library, _prefs, null!);
        string? completed = null, failed = null;
        service.DownloadCompleted += (_, path, _) => completed = path;
        service.DownloadFailed += (_, reason, _) => failed = reason;
        Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", "no_output");
        try
        {
            _prefs.Update(p => p.DownloadDirectory = folder);
            await service.DownloadAsync(trackId, "https://www.youtube.com/watch?v=GUESS1", isInteractive: false);
        }
        finally { _prefs.Update(p => p.DownloadDirectory = previous); }
        return (completed, failed);
    }

    [Fact]
    public async Task A_download_that_leaves_no_file_is_tried_once_more()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"nw-retry-{Guid.NewGuid():N}");
        var previous = _prefs.Current.DownloadDirectory;
        var previousOut = Environment.GetEnvironmentVariable("FAKE_YTDLP_OUTDIR");
        Directory.CreateDirectory(folder);
        using var db = new DatabaseService();
        using var library = new LibraryService(db, null, null, startBackgroundWork: false);
        var service = new DownloadService(library, _prefs, null!);
        string? completed = null;
        service.DownloadCompleted += (_, path, _) => completed = path;
        Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", "no_output_once");
        Environment.SetEnvironmentVariable("FAKE_YTDLP_OUTDIR", folder);
        try
        {
            _prefs.Update(p => p.DownloadDirectory = folder);
            await service.DownloadAsync("22222222-bbbb", "https://www.youtube.com/watch?v=GUESS2", isInteractive: false);
            Assert.Equal(Path.Combine(folder, "late_track.mp3"), completed);
        }
        finally
        {
            _prefs.Update(p => p.DownloadDirectory = previous);
            Environment.SetEnvironmentVariable("FAKE_YTDLP_OUTDIR", previousOut);
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public async Task Guess_in_a_user_folder_never_picks_the_users_own_song()
    {
        var chosen = Path.Combine(Path.GetTempPath(), $"nw-guess-{Guid.NewGuid():N}");
        Directory.CreateDirectory(chosen);
        try
        {
            File.WriteAllText(Path.Combine(chosen, "My CD rip.mp3"), "audio"); // newest file, not ours

            var (completed, failed) = await GuessInFolderAsync(chosen, "11111111-aaaa");

            Assert.Null(completed);
            Assert.NotNull(failed);
        }
        finally { try { Directory.Delete(chosen, recursive: true); } catch { } }
    }

    [Fact]
    public async Task Guess_in_a_user_folder_still_finds_NullWaves_own_file()
    {
        var chosen = Path.Combine(Path.GetTempPath(), $"nw-guess-{Guid.NewGuid():N}");
        Directory.CreateDirectory(chosen);
        try
        {
            var ours = Path.Combine(chosen, "Song [nw-22222222-GUESS1].mp3");
            File.WriteAllText(ours, "audio");
            File.WriteAllText(Path.Combine(chosen, "My CD rip.mp3"), "audio");

            var (completed, _) = await GuessInFolderAsync(chosen, "22222222-bbbb");

            Assert.Equal(ours, completed, ignoreCase: true);
        }
        finally { try { Directory.Delete(chosen, recursive: true); } catch { } }
    }

    [Fact]
    public void Empty_download_setting_means_the_default_folder()
    {
        Assert.Equal(NullWavePaths.DownloadsDir, NullWavePaths.ResolveDownloadsDir(null));
        Assert.Equal(NullWavePaths.DownloadsDir, NullWavePaths.ResolveDownloadsDir("  "));
        Assert.Equal(@"D:\Music", NullWavePaths.ResolveDownloadsDir(@"D:\Music"));
    }

    [Theory]
    [InlineData(100, "100")]
    [InlineData(0, null)] // All: no cap
    public async Task Mix_import_takes_the_picked_number_of_tracks(int limit, string? expectedEnd)
    {
        var argsFile = Path.Combine(Path.GetTempPath(), $"fy-{Guid.NewGuid():N}.txt");
        Environment.SetEnvironmentVariable("FAKE_YTDLP_ARGSFILE", argsFile);
        Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", "no_output");
        try
        {
            await _service.DownloadPlaylistAsync("https://www.youtube.com/watch?v=dQw4w9WgXcQ&list=RDdQw4w9WgXcQ", mixLimit: limit);
            var args = File.ReadAllLines(argsFile);
            var i = Array.IndexOf(args, "--playlist-end");
            Assert.Equal(expectedEnd, i < 0 ? null : args[i + 1]);
        }
        finally
        {
            Environment.SetEnvironmentVariable("FAKE_YTDLP_ARGSFILE", null);
            try { File.Delete(argsFile); } catch { }
        }
    }

    [Fact]
    public async Task Playlist_enumeration_uses_the_proxy()
    {
        var argsFile = Path.Combine(Path.GetTempPath(), $"fy-{Guid.NewGuid():N}.txt");
        var (previousMode, previousUrl) = (_prefs.Current.ProxyMode, _prefs.Current.ProxyUrl);
        Environment.SetEnvironmentVariable("FAKE_YTDLP_ARGSFILE", argsFile);
        Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", "no_output");
        try
        {
            _prefs.Update(p => { p.ProxyMode = "Custom"; p.ProxyUrl = "http://127.0.0.1:9"; });
            await _service.DownloadPlaylistAsync("https://www.youtube.com/playlist?list=PLproxytest");
            var args = File.ReadAllLines(argsFile);
            Assert.Contains("--flat-playlist", args);
            Assert.Equal("http://127.0.0.1:9", args[Array.IndexOf(args, "--proxy") + 1]);
        }
        finally
        {
            _prefs.Update(p => { p.ProxyMode = previousMode; p.ProxyUrl = previousUrl; });
            Environment.SetEnvironmentVariable("FAKE_YTDLP_ARGSFILE", null);
            try { File.Delete(argsFile); } catch { }
        }
    }

    [Theory]
    [InlineData("https://artist.bandcamp.com/track/x", true, false)]
    [InlineData("https://www.youtube.com/watch?v=ARGS1", false, true)]
    public async Task Arguments_depend_on_the_source(string url, bool playlistItems, bool parseMetadata)
    {
        var argsFile = Path.Combine(Path.GetTempPath(), $"fy-{Guid.NewGuid():N}.txt");
        Environment.SetEnvironmentVariable("FAKE_YTDLP_ARGSFILE", argsFile);
        Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", "success");
        try
        {
            await _service.DownloadAsync("t", url, isInteractive: false);
            var args = File.ReadAllLines(argsFile);
            Assert.Equal(playlistItems, args.Contains("--playlist-items"));
            Assert.Equal(parseMetadata, args.Contains("--parse-metadata"));
            Assert.Contains("--encoding", args);
        }
        finally
        {
            Environment.SetEnvironmentVariable("FAKE_YTDLP_ARGSFILE", null);
            try { File.Delete(argsFile); } catch { }
        }
    }
}