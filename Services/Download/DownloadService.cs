using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Concurrent;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using NullWave.Helpers;
using NullWave.Helpers.Logging;
using NullWave.Services;
using NullWave.Services.Integration;
using NullWave.Services.Plugins;
using NullWave.Services.SmartSorting;
using NullWave.ViewModels.Base;
using NullWave.Models;
using Serilog;

namespace NullWave.Services;

public class DownloadService
{
    private readonly LibraryService _libraryService;
    private readonly PreferencesService _prefsService;
    private readonly AlbumArtService _albumArtService;

    public ObservableCollection<DownloadJob> ActiveJobs { get; } = new();

    // Several downloads start, end and report at the same time from different threads.
    private readonly object _jobsLock = new();

    /// <summary>The row for this link in the download list: the one already running, or a new one.</summary>
    internal DownloadJob GetOrCreateJob(string trackId, string url, string title, string artist)
    {
        lock (_jobsLock)
        {
            var existing = ActiveJobs.FirstOrDefault(j => j.Url == url && !j.IsCompleted && !j.IsFailed);
            if (existing != null)
            {
                if (existing.Title == "Track" && title != "Track")
                {
                    existing.Title = title;
                    existing.Artist = artist;
                }
                return existing;
            }

            var job = new DownloadJob { TrackId = trackId, Url = url, Title = title, Artist = artist };
            ActiveJobs.Insert(0, job);
            return job;
        }
    }

    /// <summary>Updates the title and artist shown for a running download once they are known. Safe to call from any thread.</summary>
    public void UpdateJobMetadata(string trackId, string? title, string? artist)
    {
        DownloadJob? job;
        lock (_jobsLock) job = ActiveJobs.FirstOrDefault(j => j.TrackId == trackId);
        if (job == null) return;
        if (!string.IsNullOrWhiteSpace(title)) job.Title = title;
        if (!string.IsNullOrWhiteSpace(artist)) job.Artist = artist;
    }

    /// <summary>Keeps the download list at 25 rows; finished and failed rows go first.</summary>
    internal void PruneCompletedJobs()
    {
        lock (_jobsLock)
            while (ActiveJobs.Count > 25)
                ActiveJobs.Remove(ActiveJobs.LastOrDefault(j => j.IsCompleted || j.IsFailed) ?? ActiveJobs[^1]);
    }

    /// <summary>Set by the shell: false when the download provider chosen in Settings → Integrations is
    /// switched off, so every download path (add, play, playlist, plugin) obeys one switch.</summary>
    public Func<bool>? DownloadsAllowed { get; set; }

    public event Action<string, float>? ProgressChanged;
    public event Action<string, string, bool>? DownloadCompleted;
    public event Action<string, string, bool>? DownloadFailed;
    public event Action<PlaylistImport, int>? PlaylistBatchStarted;
    public event Action<PlaylistImport, int, int, int>? PlaylistBatchProgress;
    public event Action<PlaylistImport, int, int, int>? PlaylistBatchCompleted;
    public event Action<PlaylistImport, string, int, int>? PlaylistTrackStarted;

    private static readonly Regex ProgressRegex = new(
        @"\[download\]\s+([\d.]+)%", RegexOptions.Compiled);

    private static readonly Regex SiParamRegex1 = new(@"&si=[^&]*", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex SiParamRegex2 = new(@"\?si=[^&]*&", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex SiParamRegex3 = new(@"\?si=[^&]*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    
    private static readonly string[] AudioExts = { ".mp3", ".m4a", ".ogg", ".opus", ".wav", ".flac" };

    private readonly HashSet<string> _activeDownloads = new();
    /// <summary>The playlists being imported now. Changes only under its own lock, from any thread.</summary>
    public ObservableCollection<PlaylistImport> ActivePlaylists { get; } = new();
    private static readonly Regex ListIdRegex = new(@"[?&]list=([^&]+)", RegexOptions.Compiled);
    private int _activeDownloadCount; 
    public int ActiveDownloads => Volatile.Read(ref _activeDownloadCount);
    private CancellationTokenSource? _currentDownloadCts;
    
    // Never replace or dispose the semaphore
    private readonly SemaphoreSlim _gate = new(2, 5);
    private int _currentLimit = 2;
    private readonly SiteLimiter _sites = new();
    private int _shrinkDebt;
    private readonly object _limitLock = new();
    
    private static bool? _aria2cAvailable;
    private static readonly object _aria2cLock = new();
    private static bool? _ffmpegAvailable;
    private static readonly object _ffmpegLock = new();

    private volatile int _backoffMultiplier = 1;
    private volatile bool _rateLimitTriggered = false;
    private static string? _cachedJsRuntime;
    private static bool _jsRuntimeProbed;

    // Cookie fallback state
    private volatile bool _cookiesDisabledForSession;
    private int _cookieWarned;
    private readonly ConcurrentDictionary<string, DownloadFailureKind> _failureKinds = new();

    private bool CookiesActive =>
        !_cookiesDisabledForSession && !string.IsNullOrWhiteSpace(_prefsService.Current.YtDlpBrowserCookies);

    private void DisableCookiesForSession(string reason)
    {
        _cookiesDisabledForSession = true;
        if (Interlocked.Exchange(ref _cookieWarned, 1) != 0) return;
        
        Log.Warning("[DownloadService] Browser cookies unusable ({Reason}); continuing without them this session", reason);
        ToastService.Instance.Show(
            LocalizationService.Instance["Toast_Download_Cookies"],
            ToastType.Warning, scope: "download-cookies");
    }

    /// <summary>Turns a "video in a playlist" link into the plain video link (drops list, index and start_radio) so one song is fetched, not the whole mix.</summary>
    internal static string StripListParam(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u)) return url;
        var q = System.Web.HttpUtility.ParseQueryString(u.Query);
        if (q["list"] == null) return url;
        q.Remove("list"); q.Remove("index"); q.Remove("start_radio");
        return new UriBuilder(u) { Query = q.ToString() }.Uri.AbsoluteUri;
    }

    private TaskCompletionSource? _paused;   // set while the queue is paused

    /// <summary>Downloads that have not started wait while paused; ones already running finish.</summary>
    public bool QueuePaused => Volatile.Read(ref _paused) != null;
    /// <summary>Holds back waiting downloads; the ones already running finish.</summary>
    public void PauseQueue() => Interlocked.CompareExchange(ref _paused, new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously), null);
    /// <summary>Lets the waiting downloads start again.</summary>
    public void ResumeQueue() => Interlocked.Exchange(ref _paused, null)?.TrySetResult();

    /// <summary>Waits until the queue is not paused and a download slot is free.</summary>
    internal async Task WaitForSlotAsync(CancellationToken ct)
    {
        while (Volatile.Read(ref _paused) is { } paused) await paused.Task.WaitAsync(ct);
        await _gate.WaitAsync(ct);
    }

    /// <summary>Most downloads at once from a single site (1-5); 5 adds nothing to the total cap.</summary>
    public void UpdatePerSiteLimit(int limit) => _sites.Limit = limit;

    /// <summary>Changes how many downloads may run at once (kept between 1 and 5); running ones are not interrupted.</summary>
    public void UpdateConcurrencyLimit(int newLimit)
    {
        newLimit = Math.Clamp(newLimit, 1, 5);
        int release = 0, absorb = 0;
        lock (_limitLock)
        {
            var delta = newLimit - _currentLimit; 
            _currentLimit = newLimit;
            if (delta > 0) 
            { 
                var repay = Math.Min(delta, _shrinkDebt); 
                _shrinkDebt -= repay; 
                release = delta - repay; 
            }
            else 
            { 
                _shrinkDebt += -delta; 
                absorb = -delta; 
            }
        }
        
        if (release > 0) _gate.Release(release);
        
        for (var i = 0; i < absorb; i++)
        {
            _ = Task.Run(async () => 
            { 
                await _gate.WaitAsync(); 
                lock (_limitLock) 
                { 
                    if (_shrinkDebt > 0) 
                    { 
                        _shrinkDebt--; 
                        return; 
                    } 
                } 
                _gate.Release(); 
            });
        }

        Log.Information("[DownloadService] Concurrency limit updated to {Limit}", newLimit);
    }

    /// <param name="queue">Where unfinished and failed downloads are kept; without it nothing is remembered.</param>
    public DownloadService(LibraryService libraryService, PreferencesService prefsService, AlbumArtService albumArtService, DownloadQueueStore? queue = null)
    {
        _queue = queue;
        _libraryService = libraryService;
        _prefsService = prefsService;
        _albumArtService = albumArtService;
    }

    private readonly DownloadQueueStore? _queue;
    private readonly CancellationTokenSource _stop = new();   // cancelled once, when the app closes
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _running = new();   // by track id
    private bool Stopping => _stop.IsCancellationRequested;

    /// <summary>The last running or waiting download has ended. May be raised from any thread.</summary>
    public event Action? BecameIdle;

    /// <summary>True while a download, a playlist import or a mix split is running or waiting for its turn.</summary>
    public bool IsBusy
    {
        get
        {
            lock (ActivePlaylists) if (ActivePlaylists.Count > 0) return true;
            lock (_activeDownloads) return _activeDownloads.Count > 0 || ActiveDownloads > 0;
        }
    }

    private void RaiseIfIdle() { if (!IsBusy) BecameIdle?.Invoke(); }

    /// <summary>Ends the download of one track, running or waiting. Its partial files are removed.</summary>
    public void CancelTrack(string trackId)
    {
        if (!_running.TryGetValue(trackId, out var cts)) return;
        try { cts.Cancel(); }
        catch (ObjectDisposedException) { /* it ended at the same moment */ }
    }

    /// <summary>Ends every download for good (the app is closing) and waits until yt-dlp is gone and its partial files are
    /// removed. What was not finished stays in the saved queue. Returns false when something was still running after <paramref name="limit"/>.</summary>
    public async Task<bool> StopAllAsync(TimeSpan limit)
    {
        await _stop.CancelAsync();
        var until = Environment.TickCount64 + (long)limit.TotalMilliseconds;
        while (IsBusy && Environment.TickCount64 < until) await Task.Delay(50);
        return !IsBusy;
    }

    /// <summary>The app is closing and cannot wait: ends yt-dlp at once. The saved queue continues at the next start, and yt-dlp
    /// goes on from its own partial file.</summary>
    public void StopNow() => _stop.Cancel();

    /// <summary>Tries a failed track again. A playlist import takes failed tracks out of the library, so the track is put back
    /// first, and taken out again when it still cannot be downloaded.</summary>
    public async Task RetryAsync(FailedDownload failed)
    {
        if (failed.IsPlaylist || !Guid.TryParse(failed.TrackId, out var id)) return;
        var track = _libraryService.GetAll().FirstOrDefault(t => t.Id == id);
        var putBack = track == null;
        if (track == null)
        {
            track = new Track { Id = id, Title = failed.Title, Artist = failed.Artist, Url = failed.Url, Source = SourceDetector.Detect(failed.Url), DateAdded = DateTime.UtcNow };
            if (_libraryService.IsDuplicate(track) || !_libraryService.Add(track)) { _queue?.RemoveFailure(failed.Url); return; } // the song has arrived some other way
        }

        await DownloadAsync(failed.TrackId, failed.Url, _prefsService.Current.AudioFormat, _prefsService.Current.AudioQuality,
            isInteractive: false, title: failed.Title, artist: failed.Artist);
        if (putBack && !Stopping && _queue?.Failures.Any(f => f.TrackId == failed.TrackId) == true) _libraryService.Remove(id);
    }

    /// <summary>Removes what an unfinished download left behind. After a failure a finished audio file is kept: "Repair" can still link it.</summary>
    private async Task DeleteLeftoversAsync(string trackHash, bool keepAudio)
    {
        try
        {
            var dir = new DirectoryInfo(DownloadDirectory);
            if (!dir.Exists || trackHash.Length < 8) return;
            var linked = _libraryService?.LinkedFiles();
            var marker = TagWritePolicy.RecoveryMarker + trackHash + "-";
            foreach (var file in dir.GetFiles().Where(f => f.Name.Contains(marker, StringComparison.OrdinalIgnoreCase)))
            {
                if (linked?.Contains(file.FullName) == true || (keepAudio && AudioExts.Contains(file.Extension.ToLowerInvariant()))) continue;
                for (var attempt = 0; ; attempt++)
                {
                    try { file.Delete(); break; }
                    catch (IOException) when (attempt < 5) { await Task.Delay(200); } // Windows frees the file a moment after yt-dlp is gone
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Debug(ex, "[DownloadService] Could not remove the leftovers of {Hash}", trackHash);
        }
    }

    /// <summary>Cancels the download that is running now. Does nothing if there is none.</summary>
    public void CancelCurrentDownload()
    {
        var cts = _currentDownloadCts;
        if (cts == null || cts.IsCancellationRequested) return;

        try { cts.Cancel(); }
        catch (ObjectDisposedException) { return; } // it ended at the same moment
        Log.Debug("[DownloadService] Current download cancelled by caller");
    }

    /// <summary>True while a download of this exact link is in progress.</summary>
    public bool IsDownloading(string url) 
    { 
        lock (_activeDownloads) return _activeDownloads.Contains(url); 
    }

    private static async Task<bool> IsAria2cAvailableAsync()
    {
        if (_aria2cAvailable == true) return true;
        
        var exists = await ProcessRunner.CheckExistsAsync("aria2c", new[] { "--version" }, 2000);
        if (exists)
        {
            lock (_aria2cLock) { _aria2cAvailable = true; }
            Log.Information("[DownloadService] aria2c detected - enabling multi-connection downloads");
            return true;
        }

        Log.Information("[DownloadService] aria2c not found on PATH - using yt-dlp's native downloader");
        return false;
    }

    internal static async Task<bool> IsFfmpegAvailableAsync()
    {
        if (_ffmpegAvailable == true) return true;
        
        var exists = await ProcessRunner.CheckExistsAsync("ffmpeg", new[] { "-version" }, 2000);
        if (exists)
        {
            lock (_ffmpegLock) { _ffmpegAvailable = true; }
            Log.Information("[DownloadService] ffmpeg detected - enabling metadata and thumbnail embedding");
            return true;
        }

        Log.Information("[DownloadService] ffmpeg not found on PATH - downloading native audio streams without embedding metadata/thumbnails");
        return false;
    }

    private static string? ResolveOnPath(string name)
    {
        var exe = OperatingSystem.IsWindows() ? name + ".exe" : name;
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try { var p = Path.Combine(dir.Trim(), exe); if (File.Exists(p)) return p; } catch { }
        }
        return null;
    }

    /// <summary>"major.minor.patch" from "v22.1.0" or "deno 2.3.1 (...)"; null if unreadable.</summary>
    internal static Version? ParseVersion(string? text)
    {
        var m = System.Text.RegularExpressions.Regex.Match(text ?? "", @"(\d+)\.(\d+)\.(\d+)");
        return m.Success ? new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value)) : null;
    }

    private static bool _jsRuntimeFound;
    private static long _negativeProbeTicks;

    private static async Task<bool> RuntimeOkAsync(string name, Version min)
    {
        var path = ResolveOnPath(name);
        if (path == null) return false;
        var r = await ProcessRunner.RunAsync(path, new[] { "--version" }, TimeSpan.FromSeconds(3), resolveViaPath: false);
        return r.ExitCode == 0 && ParseVersion(r.StandardOutput) is { } v && v >= min;
    }

    private static async Task<string?> GetJsRuntimeArgAsync()
    {
        // FIX: Only return early if we found a runtime, OR if the 2-minute negative cache hasn't expired
        if (_jsRuntimeProbed && (_jsRuntimeFound || Environment.TickCount64 - _negativeProbeTicks <= 120_000)) 
            return _cachedJsRuntime;
            
        await ProbeJsAsync();
        return _cachedJsRuntime;
    }

    private static async Task<bool> ProbeJsAsync()
    {
        if (_jsRuntimeProbed) 
        {
            if (!_jsRuntimeFound && Environment.TickCount64 - _negativeProbeTicks > 120_000) 
                _jsRuntimeProbed = false;
            else 
                return _jsRuntimeFound;
        }
        
        if (await RuntimeOkAsync("deno", new Version(2, 3, 0))) 
        { _cachedJsRuntime = null; _jsRuntimeFound = true; _jsRuntimeProbed = true; }
        else if (await RuntimeOkAsync("node", new Version(22, 0, 0))) 
        { _cachedJsRuntime = "node"; _jsRuntimeFound = true; _jsRuntimeProbed = true; }
        else 
        { 
            _jsRuntimeFound = false; _jsRuntimeProbed = true; 
            _negativeProbeTicks = Environment.TickCount64;
        }
        return _jsRuntimeFound;
    }

    private static bool HasAnyJsRuntime() => _jsRuntimeFound;

    /// <summary>SponsorBlock cuts exist for YouTube only and are applied by FFmpeg, so both must hold.</summary>
    internal static string[] SponsorBlockArgs(bool enabled, TrackSource src, bool ffmpeg) =>
        enabled && ffmpeg && src == TrackSource.YouTube ? ["--sponsorblock-remove", "music_offtopic"] : [];

    private async Task<Dictionary<string, string>?> AppendSpeedAndAuthArgsAsync(List<string> args, bool useAria2c)
    {
        var proxyEnv = YtDlpArgs.AppendNetworkArgs(args, _prefsService.Current);
        var jsRuntime = await GetJsRuntimeArgAsync();
        if (jsRuntime is { } runtime)
        {
            args.Add("--js-runtimes");
            args.Add(runtime);
        }
        if (useAria2c)
        {
            args.Add("--downloader");
            args.Add("aria2c");
            args.Add("--downloader-args");
            args.Add("aria2c:-x 16 -k 1M -s 16");
        }

        // FIXED: Use CookiesActive instead of raw preference check
        if (CookiesActive)
        {
            args.Add("--cookies-from-browser");
            args.Add(_prefsService.Current.YtDlpBrowserCookies);
        }
        return proxyEnv;
    }

    private int GetThrottleDelayMs()
    {
        // FIXED: Use CookiesActive instead of raw preference check
        return !CookiesActive
            ? Random.Shared.Next(3000, 8000)
            : Random.Shared.Next(600, 1800);
    }

    /// <summary>True if the person accepted the current downloader notice.</summary>
    public bool HasConsent() => _prefsService.Current.DownloaderConsent is { IsCurrent: true };

    private readonly object _consentGate = new();
    private Task<bool>? _consentTask;

    /// <summary>
    /// Single-flight consent prompt. If multiple downloads start simultaneously, 
    /// only one dialog is shown.
    /// </summary>
    public Task<bool> EnsureConsentAsync()
    {
        if (HasConsent()) return Task.FromResult(true);
        lock (_consentGate) return _consentTask ??= PromptConsentAsync();
    }

    private async Task<bool> PromptConsentAsync()
    {
        await Task.Yield();
        try
        {
            bool accepted = false;

            await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(async () =>
            {
                var window = new Views.Dialogs.DownloaderConsentView();
                var vm = new ViewModels.Dialogs.DownloaderConsentViewModel(
                    _prefsService,
                    onAccepted: () => window.Close(true),
                    onDeclined: () => window.Close(false)
                );
                window.DataContext = vm;

                // Over the window in use (the online search dialog is modal), else it would open behind it.
                var owner = Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop
                    ? desktop.Windows.FirstOrDefault(w => w.IsActive) ?? desktop.MainWindow
                    : null;

                if (owner != null)
                {
                    accepted = await window.ShowDialog<bool>(owner);
                }
            });

            if (accepted)
            {
                Log.Information("[DownloadService] User accepted downloader consent");
                return true;
            }

            Log.Information("[DownloadService] User declined downloader consent");
            ToastService.Instance.Show(LocalizationService.Instance["Toast_Downloads_Disabled"], ToastType.Info, scope: "download");
            return false;
        }
        finally
        {
            lock (_consentGate) _consentTask = null;
        }
    }

    /// <summary>
    /// Central gate for all download entry points. Prompts if interactive, logs and refuses if background.
    /// </summary>
    private async Task<bool> GateConsentAsync(bool interactive)
    {
        if (HasConsent()) return true;
        
        if (interactive) return await EnsureConsentAsync();
        
        Log.Warning("[DownloadService] Download blocked: consent not given or outdated");
        ToastService.Instance.Show(
            LocalizationService.Instance["Toast_Download_Terms"],
            ToastType.Warning,
            scope: "download");
        return false;
    }
    
    /// <summary>What went wrong and what to do about it; null for an unknown cause.</summary>
    private static string? FailureText(DownloadFailureKind kind) => kind switch
    {
        DownloadFailureKind.CookiesUnusable => LocalizationService.Instance["Download_Fail_Cookies"],
        DownloadFailureKind.BotCheck => LocalizationService.Instance["Download_Fail_BotCheck"],
        DownloadFailureKind.RateLimited => LocalizationService.Instance["Download_Fail_RateLimited"],
        DownloadFailureKind.JsRuntimeMissing => LocalizationService.Instance["Download_Fail_JsRuntime"],
        DownloadFailureKind.Unavailable => LocalizationService.Instance["Download_Fail_Unavailable"],
        _ => null
    };

    /// <summary>Downloads one track with yt-dlp. It stops early (reporting a failure) when downloads are off or the terms are not accepted, and reports progress and the result through events.</summary>
    public async Task DownloadAsync(
        string trackId,
        string url,
        string audioFormat = "best",
        string audioQuality = "best",
        bool allowPlaylist = false,
        bool isInteractive = true,
        string? title = null,
        string? artist = null,
        CancellationToken ct = default,
        bool cancelOnSkip = false) // only the download started by pressing play is dropped when the user skips on
    {
        if (DownloadsAllowed?.Invoke() == false)
        {
            Log.Information("[DownloadService] Download skipped: the active download provider is turned off.");
            DownloadFailed?.Invoke(trackId, "Downloads are turned off in Settings → Integrations", isInteractive);
            return;
        }

        if (!await GateConsentAsync(isInteractive))
        {
            DownloadFailed?.Invoke(trackId, "Download terms not accepted", isInteractive);
            return;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uriResult) || 
            (uriResult.Scheme != Uri.UriSchemeHttp && uriResult.Scheme != Uri.UriSchemeHttps))
        {
            Log.Warning("[DownloadService] Blocked invalid or non-HTTP URL: {Url}", url);
            DownloadFailed?.Invoke(trackId, "Invalid URL format", isInteractive);
            return;
        }

        if (url.Contains("youtu.be") || url.Contains("youtube.com"))
        {
            url = SiParamRegex1.Replace(url, "");
            url = SiParamRegex2.Replace(url, "?");
            url = SiParamRegex3.Replace(url, "");
        }

        if (!allowPlaylist && url.Contains("playlist?", StringComparison.OrdinalIgnoreCase))
        {
            Log.Warning("[DownloadService] Blocked playlist URL in single-track pipeline: {Url}", url);
            DownloadFailed?.Invoke(trackId, "Playlist URLs are not supported in single-track mode", isInteractive);
            return;
        }

        if (!allowPlaylist && url.Contains("list=", StringComparison.OrdinalIgnoreCase))
        {
            url = StripListParam(url);
            Log.Information("[DownloadService] Stripped list= parameter from URL: {Url}", url);
        }

        string safeDownloadDir;
        try
        {
            safeDownloadDir = Path.GetFullPath(DownloadDirectory);
            Directory.CreateDirectory(safeDownloadDir);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[DownloadService] Download folder unavailable: {Dir}", DownloadDirectory);
            DownloadFailed?.Invoke(trackId, $"Download folder unavailable: {DownloadDirectory}", isInteractive);
            return;
        }
        var trackHash = trackId.Length >= 8 ? trackId[..8] : trackId;
        // FIX: Inject a unique NullWave hash so we can ALWAYS find the file, even on Bandcamp/SoundCloud
        // B counts bytes, as Linux does (255 for a name): 180 Japanese letters are 540.
        // Format: {title} [nw-{id8}-{videoId}].{ext} (some sites have ids as long as a title); the [nw-{id8} part allows TryRelink to find files even if renamed
        var outputTemplate = Path.Combine(safeDownloadDir, $"%(title).180B [nw-{trackHash}-%(id).30B].%(ext)s");
        
        var qualityValue = audioQuality switch
        {
            "best" => "0", "320"  => "0", "192"  => "2", "128"  => "4", "96"   => "6", _ => "0"
        };

        var useFfmpeg = await IsFfmpegAvailableAsync();
        var formatSelector = ChooseFormatSelector(useFfmpeg, audioFormat, OperatingSystem.IsWindows());

        var args = new List<string>
        {
            "-f", formatSelector, "--output", outputTemplate, "--print", "after_move:filepath", "--progress", "--newline", // --print alone is quiet: no percentages for the bar
            "--ignore-errors"
        };

        var src = SourceDetector.Detect(url);

        if (src is TrackSource.YouTube or TrackSource.SoundCloud)
        {
            args.Add("--parse-metadata"); args.Add("uploader:%(artist)s");
            args.Add("--parse-metadata"); args.Add("channel:%(artist)s");
        }
        if (useFfmpeg)
        {
            args.Add("--embed-metadata");
            
            if (!string.Equals(audioFormat, "best", StringComparison.OrdinalIgnoreCase))
            {
                if (!string.Equals(audioFormat, "wav", StringComparison.OrdinalIgnoreCase)) args.Add("--embed-thumbnail"); // yt-dlp fails on WAV, which holds no cover
                args.Add("--extract-audio");
                // FIX: yt-dlp doesn't accept "ogg", it expects "vorbis" or "opus"
                var ytDlpFormat = audioFormat.Equals("ogg", StringComparison.OrdinalIgnoreCase) ? "vorbis" : audioFormat;
                args.Add("--audio-format");
                args.Add(ytDlpFormat);
                args.Add("--audio-quality");
                args.Add(qualityValue);
            }
        }
        else
        {
            Log.Warning("[DownloadService] ffmpeg missing: skipping metadata/thumbnail embedding and audio transcoding.");
        }

        args.AddRange(SponsorBlockArgs(_prefsService.Current.SkipNonMusicParts, src, useFfmpeg));

        var useAria2c = _prefsService.Current.UseAria2c && await IsAria2cAvailableAsync();
        var proxyEnv = await AppendSpeedAndAuthArgsAsync(args, useAria2c);

        if (!allowPlaylist) args.Add("--no-playlist");
        else args.Add("--yes-playlist");

        if (!allowPlaylist && src != TrackSource.YouTube)
        {
            args.Add("--playlist-items");
            args.Add("1");
        }

        // SECURITY: Defense in depth against URLs starting with '-'
        args.Add("--");
        args.Add(url);

        lock (_activeDownloads)
        {
            if (_activeDownloads.Contains(url))
            {
                Log.Debug("[DownloadService] Skipping duplicate download for {Url}", url);
                return;
            }
            _activeDownloads.Add(url);
        }

        DownloadJob? job = null;
        var cts = CancellationTokenSource.CreateLinkedTokenSource(ct, _stop.Token);
        if (cancelOnSkip) _currentDownloadCts = cts;

        _running[trackId] = cts;
        _queue?.AddTrack(new QueuedTrack(trackId, url, title ?? "Track", artist ?? "Unknown"));
        void Failed(string error) => _queue?.AddFailure(new FailedDownload(trackId, url, job?.Title ?? title ?? "Track", job?.Artist ?? artist ?? "Unknown", error, DateTime.UtcNow));

        ct = cts.Token; // the 20-minute limit starts once the download gets a slot, so a pause cannot use it up

        var activeDownloadCounted = false;
        string? siteKey = null;

        try
        {
            job = GetOrCreateJob(trackId, url, title ?? "Track", artist ?? "Unknown");
            job.Status = "Queued..."; // FIX: Show queued status while waiting for semaphore
            job.IsIndeterminate = true;
            // Wait for an open slot in the concurrency gate
            siteKey = await _sites.EnterAsync(url, ct);   // the site first: a download held back by its site must not sit on a total slot
            if (QueuePaused) job.Status = "Paused";
            await WaitForSlotAsync(ct);
            cts.CancelAfter(TimeSpan.FromMinutes(20));
            var started = Environment.TickCount64;
            Interlocked.Increment(ref _activeDownloadCount);
            activeDownloadCounted = true;
            job.Status = "Downloading..."; // Now it's actually downloading
            job.IsIndeterminate = false;
            Log.Debug("Starting download: {Url} (format={Format}, quality={Quality})", url, audioFormat, audioQuality);
            string? outputFilePath = null;
            var recentStdErr = new List<string>();

            // FIXED: Wrap the run in a lambda so we can retry without cookies
            var run = () => ProcessRunner.RunWithStreamingAsync(
                "yt-dlp", args,
                onStdOutLine: line =>
                {
                    if (string.IsNullOrWhiteSpace(line)) return;
                    var match = ProgressRegex.Match(line);
                    if (match.Success &&
                        float.TryParse(match.Groups[1].Value,
                            System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture,
                            out var pct))
                    {
                        ProgressChanged?.Invoke(trackId, pct / 100f);
                        job.Progress = pct;
                        return;
                    }
                    // 1. Raw path output
                    if (line.StartsWith("/") || line.StartsWith("~") || Regex.IsMatch(line, @"^[A-Za-z]:[\\/]"))
                    {
                        outputFilePath = line.Trim().Trim('"');
                        return;
                    }

                    // 2. Catch "Destination: " or "[Merger] Merging formats into "
                    var destMatch = Regex.Match(line, @"(?:Destination:\s*|Merging formats into\s*""|Moving to\s*"")([A-Za-z]:\\[^\r\n""]+|/[^\r\n""]+)");
                    if (destMatch.Success)
                    {
                        outputFilePath = destMatch.Groups[1].Value.Trim().Trim('"');
                        return;
                    }
                    Log.Debug("yt-dlp: {Line}", line);
                },
                onStdErrLine: line =>
                {
                    if (!string.IsNullOrEmpty(line))
                    {
                        Log.Debug("yt-dlp stderr: {Line}", line);
                        if (recentStdErr.Count >= 20) recentStdErr.RemoveAt(0);
                        recentStdErr.Add(line);

                        if (line.Contains("HTTP Error 429") || 
                            line.Contains("Too Many Requests", StringComparison.OrdinalIgnoreCase))
                        {
                            lock (_aria2cLock) { _rateLimitTriggered = true; }
                        }
                    }
                },
                timeout: TimeSpan.FromMinutes(20),
                ct: ct,
                resolveViaPath: true,
                environment: proxyEnv);

            var result = await run();

            // FIXED: Cookie retry logic
            if (result.ExitCode != 0 && !result.Canceled && !result.TimedOut
                && args.Contains("--cookies-from-browser")
                && DownloadFailureClassifier.Classify(string.Join("\n", recentStdErr), HasAnyJsRuntime())
                    == DownloadFailureKind.CookiesUnusable)
            {
                DisableCookiesForSession(recentStdErr.LastOrDefault() ?? "");
                var i = args.IndexOf("--cookies-from-browser");
                args.RemoveRange(i, 2);
                recentStdErr.Clear();
                outputFilePath = null;
                result = await run();
            }

            // Seen once: exit 0, a path printed, no file; the same video worked on the next try.
            if (result.ExitCode == 0 && !result.Canceled && !result.TimedOut && !File.Exists(outputFilePath)
                && FindUnlinkedDownload(trackHash) == null)
            {
                Log.Warning("[DownloadService] No file after yt-dlp succeeded, trying once more. Printed: {Path}. stderr: {Err}",
                    outputFilePath, string.Join(" | ", recentStdErr));
                outputFilePath = null;
                result = await run();
            }

            if (result.Canceled || result.TimedOut)
            {
                Log.Warning("Download cancelled or timed out: {TrackId}", trackId);
                await DeleteLeftoversAsync(trackHash, keepAudio: false);
                // Both 20-minute limits start together, so the token may fire first and read as "cancelled".
                if (result.TimedOut || Environment.TickCount64 - started >= 20 * 60_000 - 1000) Failed("Timed out");
                DownloadFailed?.Invoke(trackId, result.TimedOut ? "Timed out" : "Cancelled", isInteractive);
                job.IsFailed = true;
                job.Status = "Failed";
                job.ErrorMessage = result.TimedOut ? "Timed out" : "Cancelled";
                PruneCompletedJobs();
                return;
            }

            if (result.ExitCode == 0 && outputFilePath != null && File.Exists(outputFilePath))
            {
                Log.Debug("Download complete: {Path}", outputFilePath);
                job.IsCompleted = true;
                job.Status = "Completed";
                job.Progress = 100;
                _queue?.RemoveFailure(url, job.Title, job.Artist);
                DownloadCompleted?.Invoke(trackId, outputFilePath, isInteractive);
                PruneCompletedJobs();
            }
            else if (result.ExitCode == 0)
            {
                if (outputFilePath != null)
                    Log.Warning("[DownloadService] yt-dlp printed a path that doesn't exist: {Path}", outputFilePath);
                    
                var recent = FindUnlinkedDownload(trackHash);
                if (recent != null)
                {
                    Log.Information("[DownloadService] output located via fallback: {Path}", recent);
                    job.IsCompleted = true;
                    job.Status = "Completed";
                    job.Progress = 100;
                    _queue?.RemoveFailure(url, job.Title, job.Artist);
                    DownloadCompleted?.Invoke(trackId, recent, isInteractive);
                    PruneCompletedJobs();
                }
                else
                {
                    Log.Error("[DownloadService] Download exited 0 but no output file found for {TrackId}", trackId);
                    await DeleteLeftoversAsync(trackHash, keepAudio: true);
                    Failed("File not found after download");
                    DownloadFailed?.Invoke(trackId, "File not found after download", isInteractive);
                    job.IsFailed = true;
                    job.Status = "Failed";
                    job.ErrorMessage = "File not found after download";
                    PruneCompletedJobs();
                }
            }
            else
            {
                job.IsFailed = true;
                job.Status = "Failed";
                
                // FIXED: Use classifier for better error messages
                var errText = string.Join("\n", recentStdErr);
                await ProbeJsAsync(); // Ensure we have the latest probe result for the classifier
                var kind = DownloadFailureClassifier.Classify(errText, HasAnyJsRuntime());
                var detail = recentStdErr.LastOrDefault(l => l.Contains("ERROR", StringComparison.OrdinalIgnoreCase))
                             ?? recentStdErr.LastOrDefault() ?? $"exit code {result.ExitCode}";
                
                var friendlyError = FailureText(kind) ?? $"yt-dlp failed: {detail}";
                
                _failureKinds[trackId] = kind;
                job.ErrorMessage = friendlyError;
                await DeleteLeftoversAsync(trackHash, keepAudio: true);
                Failed(friendlyError);
                DownloadFailed?.Invoke(trackId, friendlyError, isInteractive);
                PruneCompletedJobs();
            }
        }
        catch (OperationCanceledException)
        {
            Log.Warning("Download cancelled while queued: {TrackId}", trackId);
            DownloadFailed?.Invoke(trackId, "Cancelled", isInteractive);
            if (job != null) { job.IsFailed = true; job.Status = "Failed"; job.ErrorMessage = "Cancelled"; }
            PruneCompletedJobs();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Download exception for {Url}", url);
            if (job is not { IsCompleted: true }) Failed(ex.Message);
            DownloadFailed?.Invoke(trackId, ex.Message, isInteractive);
            if (job is { IsCompleted: false }) { job.IsFailed = true; job.Status = "Failed"; job.ErrorMessage = ex.Message; }
            PruneCompletedJobs();
        }
        finally
        {
            if (siteKey != null) _sites.Leave(siteKey);
            if (activeDownloadCounted)
            {
                Interlocked.Decrement(ref _activeDownloadCount);
                _gate.Release(); // FIXED: Always release the gate
            }
            _running.TryRemove(new KeyValuePair<string, CancellationTokenSource>(trackId, cts));
            Interlocked.CompareExchange(ref _currentDownloadCts, null, cts);
            cts.Dispose();
            if (!Stopping) _queue?.RemoveTrack(url); // closing: it is continued at the next start
            lock (_activeDownloads)
                _activeDownloads.Remove(url);
            RaiseIfIdle();
        }
    }

    /// <summary>A long video's title, uploader and chapters, read without downloading anything.</summary>
    public sealed record ChapterProbe(string Title, string Uploader, string VideoId, IReadOnlyList<MixChapter> Chapters);

    /// <summary>Asks yt-dlp (60 second limit, nothing downloaded) for the chapters of a video; null on any failure.</summary>
    public async Task<ChapterProbe?> ProbeChaptersAsync(string url, CancellationToken ct = default)
    {
        var args = new List<string> { "--dump-single-json", "--no-download", "--no-playlist", "--ignore-errors" };
        var env = await AppendSpeedAndAuthArgsAsync(args, false);
        args.Add("--");
        args.Add(url);
        var r = await ProcessRunner.RunAsync("yt-dlp", args, TimeSpan.FromSeconds(60), ct, true, env);
        if (r.ExitCode != 0 || r.TimedOut || r.Canceled || string.IsNullOrWhiteSpace(r.StandardOutput)) return null;
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(r.StandardOutput);
            string Str(string name) => doc.RootElement.TryGetProperty(name, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.String ? v.GetString() ?? "" : "";
            return new ChapterProbe(Str("title"), Str("uploader"), Str("id"), MixChapters.Parse(r.StandardOutput));
        }
        catch (System.Text.Json.JsonException) { return null; }
    }

    internal bool DownloadsEnabled => DownloadsAllowed?.Invoke() != false;

    /// <summary>
    /// Downloads one long video and lets yt-dlp cut it at its chapters. Everything goes into a temp folder first and the
    /// chapter files are read back from it, so the number of files does not matter. Returns the chapter files by number
    /// (moved into <paramref name="albumDir"/>), or an empty list on failure. The full mix is not kept.
    /// Same gates as a normal download: the "downloads off" switch, the per-site limit, the queue pause and the total limit.
    /// </summary>
    public async Task<List<(int Number, string Path)>> DownloadChaptersAsync(
        string url, string albumDir, string audioFormat, string audioQuality, Action<float>? progress = null, CancellationToken ct = default)
    {
        if (!DownloadsEnabled) { Log.Information("[DownloadService] Mix split skipped: downloads are turned off."); return []; }
        string? siteKey = null;
        var slot = false;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _stop.Token);
        ct = linked.Token;
        try
        {
            siteKey = await _sites.EnterAsync(url, ct);
            await WaitForSlotAsync(ct);
            slot = true;
            Interlocked.Increment(ref _activeDownloadCount);
            return await DownloadChaptersCoreAsync(url, albumDir, audioFormat, audioQuality, progress, ct);
        }
        catch (OperationCanceledException) { return []; }
        finally
        {
            if (siteKey != null) _sites.Leave(siteKey);
            if (slot) { Interlocked.Decrement(ref _activeDownloadCount); _gate.Release(); }
            RaiseIfIdle();
        }
    }

    private async Task<List<(int Number, string Path)>> DownloadChaptersCoreAsync(
        string url, string albumDir, string audioFormat, string audioQuality, Action<float>? progress, CancellationToken ct)
    {
        var result = new List<(int, string)>();
        if (!await IsFfmpegAvailableAsync()) { Log.Warning("[DownloadService] Splitting a mix needs FFmpeg"); return result; }

        var temp = Path.Combine(Path.GetTempPath(), "nullwave-split-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(temp);
        try
        {
            var q = audioQuality switch { "192" => "2", "128" => "4", "96" => "6", _ => "0" };
            var args = new List<string>
            {
                "-f", ChooseFormatSelector(true, audioFormat, OperatingSystem.IsWindows()),
                "--paths", temp, "--output", "mix.%(ext)s",
                "--output", "chapter:chapters/%(section_number)03d %(section_title).150B.%(ext)s",
                "--split-chapters", "--embed-metadata", "--ignore-errors", "--no-playlist"
            };
            if (!string.Equals(audioFormat, "best", StringComparison.OrdinalIgnoreCase))
                args.AddRange(["--extract-audio", "--audio-format", audioFormat.Equals("ogg", StringComparison.OrdinalIgnoreCase) ? "vorbis" : audioFormat, "--audio-quality", q]);
            // No SponsorBlock here: yt-dlp cuts before it splits and drops chapters that fall inside a cut,
            // so the files get renumbered and no longer match the probed chapter titles.
            var env = await AppendSpeedAndAuthArgsAsync(args, false);
            args.Add("--");
            args.Add(url);

            var run = await ProcessRunner.RunWithStreamingAsync("yt-dlp", args,
                onStdOutLine: line =>
                {
                    var m = ProgressRegex.Match(line);
                    if (m.Success && float.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var pct))
                        progress?.Invoke(pct / 100f);
                },
                onStdErrLine: line => { if (!string.IsNullOrEmpty(line)) Log.Debug("yt-dlp stderr: {Line}", line); },
                timeout: TimeSpan.FromMinutes(60), ct: ct, resolveViaPath: true, environment: env);
            if (run.ExitCode != 0 || run.TimedOut || run.Canceled) return result;

            var chapters = Directory.Exists(Path.Combine(temp, "chapters"))
                ? Directory.GetFiles(Path.Combine(temp, "chapters")).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList() : [];
            Directory.CreateDirectory(albumDir);
            foreach (var file in chapters)
            {
                var number = MixChapters.NumberFromFileName(file);
                var dest = Path.Combine(albumDir, Path.GetFileName(file));
                for (var n = 2; File.Exists(dest); n++)
                    dest = Path.Combine(albumDir, $"{Path.GetFileNameWithoutExtension(file)} ({n}){Path.GetExtension(file)}");
                File.Move(file, dest);
                result.Add((number, dest));
            }
            return result;
        }
        finally { try { Directory.Delete(temp, true); } catch (Exception ex) { Log.Debug(ex, "Could not remove {Dir}", temp); } }
    }

    /// <param name="mixLimit">Tracks to take from a YouTube Mix; 0 takes all of them. Ignored for other lists.</param>
    public async Task DownloadPlaylistAsync(
        string playlistUrl,
        int mixLimit = 50,
        Action<Track>? onTrackReady = null,
        Action<string, int, int>? onTrackStarted = null,
        Action<string, string, string>? onTrackCompleted = null,
        Action<string, string>? onTrackFailed = null,
        CancellationToken ct = default)
    {
        // Extract playlist ID for deduplication
        var m = ListIdRegex.Match(playlistUrl);
        var key = m.Success ? m.Groups[1].Value : playlistUrl;
        
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _stop.Token);
        var import = new PlaylistImport(key, linked) { Status = LocalizationService.Instance["Toast_Batch_Reading"] };
        if (!AddActive(import)) return;

        _queue?.AddPlaylist(new QueuedPlaylist(playlistUrl, mixLimit));
        try
        {
            if (!await GateConsentAsync(true)) return; // nothing was tried, so an earlier failure stays in the list
            var problem = await DownloadPlaylistCoreAsync(import, playlistUrl, mixLimit, onTrackReady, onTrackStarted,
                onTrackCompleted, onTrackFailed, linked.Token);
            if (Stopping) return; // stays in the queue
            if (problem == null)
            {
                if (!linked.IsCancellationRequested) _queue?.RemoveFailure(playlistUrl);
            }
            else _queue?.AddFailure(new FailedDownload("", playlistUrl, playlistUrl, "", problem, DateTime.UtcNow, IsPlaylist: true, MixLimit: mixLimit));
        }
        finally
        {
            if (!Stopping) _queue?.RemovePlaylist(playlistUrl);
            lock (ActivePlaylists) ActivePlaylists.Remove(import);
            RaiseIfIdle();
        }
    }

    /// <summary>False, with a message, when this list is being imported already.</summary>
    private bool AddActive(PlaylistImport import)
    {
        lock (ActivePlaylists)
        {
            if (ActivePlaylists.Any(p => p.Key == import.Key))
            {
                Log.Information("[DownloadService] Playlist {Key} is already importing; ignoring", import.Key);
                ToastService.Instance.Show(LocalizationService.Instance["Toast_Download_PlaylistBusy"], ToastType.Info, scope: "download");
                return false;
            }
            ActivePlaylists.Add(import);
            return true;
        }
    }

    /// <summary>The cover picture of a YouTube video, from its watch link.</summary>
    internal static string YouTubeThumbnail(string watchUrl) => $"https://img.youtube.com/vi/{watchUrl[(watchUrl.IndexOf("v=", StringComparison.Ordinal) + 2)..]}/hqdefault.jpg";

    /// <summary>Where one entry of a flat playlist listing lives. The thumbnail is known up front for YouTube only.</summary>
    internal static (string Url, TrackSource Source, string? Thumbnail)? PlaylistEntryLink(System.Text.Json.JsonElement entry, TrackSource listSource)
    {
        string? Str(string name) => entry.TryGetProperty(name, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.String ? v.GetString() : null;

        // The listing comes from the site, so a link into the local network is not followed.
        var link = new[] { Str("webpage_url"), Str("url") }.FirstOrDefault(UrlGuard.IsPublicHttp);
        var source = link == null ? listSource : SourceDetector.Detect(link);
        if (source == TrackSource.Unknown) source = listSource;

        if (source == TrackSource.YouTube)
        {
            var id = Str("id");
            if (string.IsNullOrEmpty(id) && link != null && Regex.Match(link, @"(?:[?&]v=|youtu\.be/|/shorts/)([^&?/]+)") is { Success: true } m)
                id = m.Groups[1].Value;
            return string.IsNullOrEmpty(id) ? null
                : ($"https://www.youtube.com/watch?v={id}", source, $"https://img.youtube.com/vi/{id}/hqdefault.jpg");
        }

        return link == null ? null : (link, source, null);
    }

    /// <returns>Null when the list was worked through (single tracks may have failed), else why it stopped.</returns>
    private async Task<string?> DownloadPlaylistCoreAsync(
        PlaylistImport import,
        string playlistUrl,
        int mixLimit,
        Action<Track>? onTrackReady = null,
        Action<string, int, int>? onTrackStarted = null,
        Action<string, string, string>? onTrackCompleted = null,
        Action<string, string>? onTrackFailed = null,
        CancellationToken ct = default)
    {
        // YouTube Mixes (RD...) are auto-generated radios: take the number of tracks the user picked (0 = all).
        var isMix = YouTubeListLink.IsMix(playlistUrl);

        if (isMix)
        {
            Log.Information("[DownloadService] YouTube Mix, importing {Count} tracks (0 = all)", mixLimit);
            ToastService.Instance.Show(
                mixLimit > 0
                    ? string.Format(LocalizationService.Instance["Toast_Mix_Importing"], mixLimit)
                    : LocalizationService.Instance["Toast_Mix_ImportingAll"],
                ToastType.Info,
                durationMs: 4000,
                scope: "download");
        }

        Log.Information("Starting playlist download: {Url}", playlistUrl);
        try
        {
            var read = await ReadPlaylistAsync(playlistUrl, mixLimit, ct);
            if (read.Canceled) return null;
            if (read.Error != null)
            {
                PostToUiThread(() => ToastService.Instance.Show(LocalizationService.Instance["Toast_Download_PlaylistFailed"], ToastType.Warning, scope: "download", important: true));
                return read.Error;
            }
            return await DownloadEntriesAsync(import, read.Entries, onTrackReady, onTrackStarted, onTrackCompleted, onTrackFailed, ct);
        }
        catch (OperationCanceledException)
        {
            Log.Warning("Playlist download cancelled");
            return null;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Playlist download failed");
            return ex.Message;
        }
    }

    /// <summary>A SoundCloud person's pages (albums, sets, likes) also list whole sets. Each is read in turn and its
    /// songs stand in its place; a set that cannot be read is left out.</summary>
    internal static async Task<string> ExpandSetsAsync(string listing, Func<string, Task<string?>> readSet)
    {
        var lines = new List<string>();
        foreach (var line in listing.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (SetLink(line) is not { } set) lines.Add(line);
            else if (await readSet(set) is { } songs) lines.Add(songs);
        }
        return string.Join('\n', lines);
    }

    private static string? SetLink(string line)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(line);
            return PlaylistEntryLink(doc.RootElement, TrackSource.SoundCloud) is { Source: TrackSource.SoundCloud } entry
                && new Uri(entry.Url).AbsolutePath.Contains("/sets/", StringComparison.OrdinalIgnoreCase) ? entry.Url : null;
        }
        catch (System.Text.Json.JsonException) { return null; }
    }

    private static string? ListTitleOf(string listing)
    {
        foreach (var line in listing.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(line);
                if (doc.RootElement.TryGetProperty("playlist_title", out var title) && title.ValueKind == System.Text.Json.JsonValueKind.String) return title.GetString();
            }
            catch (System.Text.Json.JsonException) { } // the loop that reads the songs reports it
        }
        return null;
    }

    /// <summary>What a playlist lists now, songs the library has included. Downloads nothing.</summary>
    internal async Task<PlaylistReading> ReadPlaylistAsync(string playlistUrl, int mixLimit, CancellationToken ct)
    {
        try
        {
            var metaArgs = new List<string> { "--flat-playlist", "--dump-json", "--ignore-errors", "--no-download" };
            if (mixLimit > 0 && YouTubeListLink.IsMix(playlistUrl))
            {
                metaArgs.AddRange(new[] { "--playlist-end", mixLimit.ToString(System.Globalization.CultureInfo.InvariantCulture) });
            }
            var proxyEnv = await AppendSpeedAndAuthArgsAsync(metaArgs, false);
            metaArgs.Add("--"); // the URL is never read as an option
            metaArgs.Add(playlistUrl);

            var list = () => ProcessRunner.RunAsync(
                "yt-dlp",
                metaArgs,
                timeout: TimeSpan.FromMinutes(5),
                ct: ct,
                resolveViaPath: true,
                environment: proxyEnv);
            var metadataResult = await list();

            // Same fallback as a single download: browser cookies that cannot be read must not block a public list.
            if (metadataResult.ExitCode != 0 && !metadataResult.Canceled && !metadataResult.TimedOut
                && metaArgs.IndexOf("--cookies-from-browser") is var cookieAt && cookieAt >= 0
                && DownloadFailureClassifier.Classify(metadataResult.StandardError, HasAnyJsRuntime()) == DownloadFailureKind.CookiesUnusable)
            {
                DisableCookiesForSession(metadataResult.StandardError);
                metaArgs.RemoveRange(cookieAt, 2);
                metadataResult = await list();
            }

            if (metadataResult.Canceled) return new([], Canceled: true);
            if (metadataResult.ExitCode != 0 || metadataResult.TimedOut)
            {
                Log.Error("Failed to fetch playlist metadata: {Error}", metadataResult.StandardError);
                return new([], metadataResult.TimedOut ? "Timed out"
                    : metadataResult.StandardError.Split('\n').LastOrDefault(l => l.Contains("ERROR", StringComparison.OrdinalIgnoreCase))?.Trim() ?? "The playlist could not be read");
            }

            var metadataOutput = metadataResult.StandardOutput;
            var tracks = new List<PlaylistEntry>();
            string? listTitle = ListTitleOf(metadataOutput); // of the page asked for, not of a set inside it
            var listSource = SourceDetector.Detect(playlistUrl);
            if (listSource == TrackSource.SoundCloud && !playlistUrl.Contains("/sets/", StringComparison.OrdinalIgnoreCase))
                metadataOutput = await ExpandSetsAsync(metadataOutput, async set =>
                {
                    ct.ThrowIfCancellationRequested();
                    metaArgs[^1] = set;
                    var inside = await list();
                    if (inside.ExitCode == 0 && !inside.TimedOut) return inside.StandardOutput;
                    Log.Warning("A set of the page could not be read: {Error}", inside.StandardError);
                    return null;
                });
            string[] lines = metadataOutput.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);

            var libraryArtists = TrackNormalizer.ArtistKeys(_libraryService.GetAll().Select(t => t.Artist));
            foreach (var line in lines)
            {
                try
                {
                    using var doc = System.Text.Json.JsonDocument.Parse(line);
                    var root = doc.RootElement;

                    var rawTitle = root.TryGetProperty("title", out var titleProp) ? titleProp.GetString() : null;

                    if (PlaylistEntryLink(root, listSource) is not { } entry)
                    {
                        Log.Warning("[DownloadService] Skipping playlist track without a link: {Title}", rawTitle);
                        continue;
                    }

                    var (trackUrl, trackSource, thumbnail) = entry;
                    // From yt-dlp's code, not seen in a real list (26-Dec-2026: about 2,800 entries of public lists had none). A song may be called so, but then it has a channel.
                    var gone = rawTitle is "[Deleted video]" or "[Private video]"
                        && !(root.TryGetProperty("channel", out var goneChannel) && !string.IsNullOrWhiteSpace(goneChannel.GetString()));

                    // Some sites list only links. A shared "Unknown Track" would make every entry a duplicate of the first.
                    var named = !string.IsNullOrWhiteSpace(rawTitle);
                    if (string.IsNullOrWhiteSpace(rawTitle))
                        rawTitle = Uri.UnescapeDataString(trackUrl.TrimEnd('/').Split('/')[^1]).Replace('-', ' ');

                    string artist = "Unknown Artist";
                    if (root.TryGetProperty("artist", out var artistProp) && !string.IsNullOrWhiteSpace(artistProp.GetString()))
                        artist = artistProp.GetString()!.Trim();
                    else if (root.TryGetProperty("creator", out var creatorProp) && !string.IsNullOrWhiteSpace(creatorProp.GetString()))
                        artist = creatorProp.GetString()!.Trim();
                    else if (root.TryGetProperty("uploader", out var uploaderProp) && !string.IsNullOrWhiteSpace(uploaderProp.GetString()))
                        artist = uploaderProp.GetString()!.Trim();
                    else if (root.TryGetProperty("channel", out var channelProp) && !string.IsNullOrWhiteSpace(channelProp.GetString()))
                        artist = channelProp.GetString()!.Trim();

                    if (_prefsService.Current.AutoCleanMetadata)
                        artist = TrackNormalizer.StripTopicSuffix(artist);

                    if (string.IsNullOrWhiteSpace(artist) || artist.Equals("Unknown Artist", StringComparison.OrdinalIgnoreCase) || artist.Equals("Various Artists", StringComparison.OrdinalIgnoreCase))
                    {
                        if (root.TryGetProperty("channel", out var fallbackChannelProp) && !string.IsNullOrWhiteSpace(fallbackChannelProp.GetString()))
                        {
                            var channelName = fallbackChannelProp.GetString()!.Trim();
                            if (!channelName.Equals("Various Artists", StringComparison.OrdinalIgnoreCase) && !TrackNormalizer.HasTopicSuffix(channelName))
                                artist = channelName;
                        }
                    }

                    string cleanTitle = rawTitle;
                    if (string.IsNullOrWhiteSpace(artist) || artist.Equals("Unknown Artist", StringComparison.OrdinalIgnoreCase))
                    {
                        if (TrackNormalizer.TrySplit(rawTitle) != null)
                            (artist, cleanTitle) = TrackNormalizer.ResolveArtistTitle(rawTitle, null, libraryArtists);
                    }

                    tracks.Add(new(cleanTitle, artist, trackUrl, trackSource, thumbnail, named, gone));
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "Failed to parse playlist entry JSON");
                }
            }

            return new(tracks, Title: listTitle);
        }
        catch (OperationCanceledException) { return new([], Canceled: true); }
        catch (Exception ex)
        {
            Log.Error(ex, "Reading the playlist failed");
            return new([], ex.Message);
        }
    }

    /// <summary>The song an entry becomes, with the same cleaning as an import.</summary>
    private Track TrackOf(PlaylistEntry entry, IReadOnlySet<string> libraryArtists)
    {
        var track = new Track { Title = entry.Title, Artist = entry.Artist, Url = entry.Url, Source = entry.Source, AlbumArtPath = entry.Thumbnail, DateAdded = DateTime.UtcNow };
        if (_prefsService.Current.AutoCleanMetadata)
            (track.Artist, track.Title) = TrackNormalizer.ResolveArtistTitle(track.Title, track.Artist, libraryArtists);
        return track;
    }

    /// <summary>The library's song for each entry, by link or by artist and title; null where it has none.</summary>
    internal List<Track?> FindInLibrary(IEnumerable<PlaylistEntry> entries)
    {
        var artists = TrackNormalizer.ArtistKeys(_libraryService.GetAll().Select(t => t.Artist)); // once: it goes through the whole library
        return entries.Select(e => _libraryService.FindExisting(TrackOf(e, artists))).ToList();
    }

    /// <summary>Downloads these entries of a list and nothing else of it. The list is not remembered for the next start. Needs consent.</summary>
    /// <returns>True when it was stopped before the end.</returns>
    internal async Task<bool> DownloadListedAsync(string key, IReadOnlyList<PlaylistEntry> entries, CancellationToken ct, Action<Track>? onTrackReady = null, Action<string, int, int>? onTrackStarted = null)
    {
        if (!HasConsent()) return true;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _stop.Token);
        var import = new PlaylistImport(key, linked);
        if (!AddActive(import)) return true;
        try
        {
            await DownloadEntriesAsync(import, entries, onTrackReady, onTrackStarted, null, null, linked.Token);
            return linked.IsCancellationRequested;
        }
        finally
        {
            lock (ActivePlaylists) ActivePlaylists.Remove(import);
            RaiseIfIdle();
        }
    }

    /// <summary>Is this video still on YouTube? Null when that could not be found out.</summary>
    internal async Task<bool?> IsVideoAvailableAsync(string url, CancellationToken ct)
    {
        var args = new List<string> { "--no-download", "--no-playlist", "--print", "id" };
        var env = await AppendSpeedAndAuthArgsAsync(args, false);
        args.Add("--");
        args.Add(url);
        var run = await ProcessRunner.RunAsync("yt-dlp", args, TimeSpan.FromSeconds(60), ct, true, env);
        return run.TimedOut || run.Canceled ? null : StillOnline(run.ExitCode, run.StandardError);
    }

    internal static bool? StillOnline(int exitCode, string error)
    {
        // "is not available" and "in your country": blocked here, but not gone. A video that does not exist "is unavailable".
        if (exitCode == 0 || error.Contains("This video is not available", StringComparison.OrdinalIgnoreCase) || error.Contains("country", StringComparison.OrdinalIgnoreCase)) return true;
        return DownloadFailureClassifier.Classify(error, hasJsRuntime: true) == DownloadFailureKind.Unavailable ? false : null;
    }

    /// <summary>Downloads the entries one after the other; songs the library has are skipped.</summary>
    /// <returns>Null when the list was worked through (single tracks may have failed), else why it stopped.</returns>
    private async Task<string?> DownloadEntriesAsync(
        PlaylistImport import,
        IReadOnlyList<PlaylistEntry> tracks,
        Action<Track>? onTrackReady,
        Action<string, int, int>? onTrackStarted,
        Action<string, string, string>? onTrackCompleted,
        Action<string, string>? onTrackFailed,
        CancellationToken ct)
    {
        var started = false;
        int completedCount = 0, failedCount = 0, skippedCount = 0;
        try
        {
            var libraryArtists = TrackNormalizer.ArtistKeys(_libraryService.GetAll().Select(t => t.Artist));
            Log.Information("Playlist has {Count} tracks", tracks.Count);
            started = true;
            PlaylistBatchStarted?.Invoke(import, tracks.Count);

            int envStreak = 0;
            string? problem = null;

            for (int i = 0; i < tracks.Count; i++)
            {
                if (ct.IsCancellationRequested) break;

                var (title, artist, cleanUrl, trackSource, thumbnail, named, _) = tracks[i];
                // A set lists only links, some of them just a number. A song the library has is skipped below, so it is not asked about.
                if (!named && trackSource == TrackSource.SoundCloud && !_libraryService.IsDuplicate(new Track { Url = cleanUrl }))
                {
                    var song = await new Metadata.YtDlpMetadataFetcher("SoundCloud", _prefsService).FetchAsync(cleanUrl, ct);
                    if (ct.IsCancellationRequested) break;
                    if (song.Title.Length > 0) (title, artist, thumbnail) = (song.Title, song.Artist.Length > 0 ? song.Artist : artist, song.ThumbnailPath);
                }
                onTrackStarted?.Invoke(title, i + 1, tracks.Count);
                PlaylistTrackStarted?.Invoke(import, title, i + 1, tracks.Count);
                import.Status = string.Format(LocalizationService.Instance["Toast_Batch_Track"], i + 1, tracks.Count, title);

                var trackId = Guid.NewGuid();
                string? finalFilePath = null;

                // Cleaned before the duplicate check
                var newTrack = TrackOf(tracks[i] with { Title = title, Artist = artist, Thumbnail = thumbnail }, libraryArtists);
                newTrack.Id = trackId;

                if (_prefsService.Current.PreventDuplicateDownloads && _libraryService.IsDuplicate(newTrack))
                {
                    Log.Debug("[DownloadService] Skipped duplicate: {Artist} - {Title}", newTrack.Artist, newTrack.Title);
                    skippedCount++;
                    PlaylistBatchProgress?.Invoke(import, completedCount, tracks.Count, skippedCount);
                    continue;
                }

                // The library refuses a track it already has: downloading it anyway would leave a file no track points to.
                if (!_libraryService.Add(newTrack))
                {
                    skippedCount++;
                    PlaylistBatchProgress?.Invoke(import, completedCount, tracks.Count, skippedCount);
                    continue;
                }
                var tcs = new TaskCompletionSource<bool>();

                System.Action<string, string, bool> OnCompleted = (id, filePath, isInteractive) =>
                {
                    if (id == trackId.ToString())
                    {
                        finalFilePath = filePath;
                        onTrackCompleted?.Invoke(title ?? "Unknown", artist ?? "Unknown", filePath);
                        tcs.TrySetResult(true);
                    }
                };

                System.Action<string, string, bool> OnFailed = (id, error, isInteractive) =>
                {
                    if (id == trackId.ToString())
                    {
                        onTrackFailed?.Invoke(title ?? "Unknown", error);
                        tcs.TrySetResult(false);
                    }
                };

                try
                {
                    DownloadCompleted += OnCompleted;
                    DownloadFailed    += OnFailed;

                    await DownloadAsync(trackId.ToString(), cleanUrl, _prefsService.Current.AudioFormat, _prefsService.Current.AudioQuality, 
                                        allowPlaylist: false, isInteractive: false, 
                                        title: title, artist: artist, ct: ct);

                    tcs.TrySetResult(false);

                    var success = await tcs.Task;

                    lock (_aria2cLock)
                    {
                        if (_rateLimitTriggered)
                        {
                            _backoffMultiplier = Math.Min(_backoffMultiplier * 2, 8);
                            _rateLimitTriggered = false;
                            Log.Warning("[DownloadService] Rate limit detected. Increasing backoff multiplier to {Mult}x.", _backoffMultiplier);
                        }
                        else if (_backoffMultiplier > 1)
                        {
                            _backoffMultiplier = Math.Max(1, _backoffMultiplier / 2);
                        }
                    }

                    if (!success)
                    {
                        _failureKinds.TryRemove(trackId.ToString(), out var kind);
                        if (ct.IsCancellationRequested) // stopped, not failed
                        {
                            _libraryService.Remove(trackId);
                            break;
                        }
                        var environmental = kind is DownloadFailureKind.BotCheck 
                            or DownloadFailureKind.RateLimited
                            or DownloadFailureKind.JsRuntimeMissing 
                            or DownloadFailureKind.CookiesUnusable;
                        
                        if (!environmental)
                        {
                            _libraryService.Remove(trackId);
                        }
                        
                        failedCount++;
                        envStreak = environmental ? envStreak + 1 : 0;
                        
                        if (envStreak >= 3)
                        {
                            Log.Warning("[DownloadService] Stopping playlist after {N} consecutive {Kind} failures", envStreak, kind);
                            ToastService.Instance.Show(
                                string.Format(LocalizationService.Instance["Toast_Batch_Paused"], FailureText(kind)),
                                ToastType.Warning, scope: "download");
                            problem = FailureText(kind);
                            break;
                        }
                    }
                    else if (!string.IsNullOrEmpty(finalFilePath))
                    {
                        envStreak = 0;
                        completedCount++;
                        var dbTrack = _libraryService.GetAll().FirstOrDefault(t => t.Id == trackId);
                        if (dbTrack != null)
                        {
                            dbTrack.FilePath = finalFilePath;

                            if (_prefsService.Current.AutoCleanMetadata && !string.IsNullOrEmpty(dbTrack.Artist))
                            {
                                var cleanArtist = TrackNormalizer.StripTopicSuffix(dbTrack.Artist);

                                if (string.IsNullOrWhiteSpace(cleanArtist) || cleanArtist.Equals("Unknown Artist", StringComparison.OrdinalIgnoreCase) || cleanArtist.Equals("Unknown", StringComparison.OrdinalIgnoreCase))
                                {
                                    var parsed = NullWave.Helpers.TrackNormalizer.TrySplit(dbTrack.Title);
                                    if (parsed != null)
                                    {
                                        cleanArtist    = parsed.Value.Artist;
                                        dbTrack.Title  = parsed.Value.Title;
                                    }
                                }

                                if (!string.IsNullOrWhiteSpace(cleanArtist))
                                    dbTrack.Artist = cleanArtist;
                            }

                            if (!string.IsNullOrEmpty(dbTrack.Title))
                            {
                                var parsed = NullWave.Helpers.TrackNormalizer.TrySplit(dbTrack.Title);
                                if (parsed != null && NullWave.Helpers.TrackNormalizer.IsPlaceholderArtist(dbTrack.Artist))
                                {
                                    dbTrack.Artist = parsed.Value.Artist;
                                    dbTrack.Title  = parsed.Value.Title;
                                }
                            }

                            if (await _albumArtService.GetArtPathAsync(dbTrack) is { Length: > 0 } art) dbTrack.AlbumArtPath = art; // "" must not wipe a saved cover
                            
                            if (!string.IsNullOrEmpty(dbTrack.AlbumArtPath) && File.Exists(dbTrack.AlbumArtPath))
                                ThumbnailCropper.TrimLetterboxInPlace(dbTrack.AlbumArtPath);
                            
                            _libraryService.Update(dbTrack);
                            await _libraryService.ApplyEmbeddedCoverSettingAsync(dbTrack);

                            Log.Debug("[DownloadService] Track ready: '{Title}' by '{Artist}' → {Path}", dbTrack.Title, dbTrack.Artist, finalFilePath);
                            onTrackReady?.Invoke(dbTrack);
                        }
                    }

                    PlaylistBatchProgress?.Invoke(import, completedCount, tracks.Count, skippedCount);

                    if (i < tracks.Count - 1)
                    {
                        var baseDelay = GetThrottleDelayMs();
                        int backoffMultiplier;
                        lock (_aria2cLock) backoffMultiplier = _backoffMultiplier;
                        var delayMs = baseDelay * backoffMultiplier;
                        Log.Debug("Throttling download to avoid rate limits... sleeping for {Delay}ms (Multiplier: {Mult}x)", delayMs, backoffMultiplier);
                        await Task.Delay(delayMs, ct);
                    }
                }
                catch (OperationCanceledException)
                {
                    Log.Warning("Playlist download cancelled by user.");
                    break;
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "[DownloadService] Playlist track failed: {Url}", cleanUrl);
                    // A song that has arrived stays, even when its cover or tags could not be finished.
                    if (finalFilePath == null)
                    {
                        _libraryService.Remove(trackId);
                        failedCount++;
                    }
                    PlaylistBatchProgress?.Invoke(import, completedCount, tracks.Count, skippedCount);
                }
                finally
                {
                    DownloadCompleted -= OnCompleted;
                    DownloadFailed    -= OnFailed;
                }
            }

            Log.Information(ct.IsCancellationRequested ? "Playlist download stopped" : "Playlist download complete");
            return problem;
        }
        catch (OperationCanceledException)
        {
            Log.Warning("Playlist download cancelled");
            return null;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Playlist download failed");
            return ex.Message;
        }
        finally
        {
            // Also after an error: the progress message and the tray count wait for this.
            if (started) PlaylistBatchCompleted?.Invoke(import, completedCount, failedCount, skippedCount);
        }
    }

    // Only the file carrying this track's "[nw-id8" marker is taken: a guess by title or age can link someone else's song.
    private string? FindUnlinkedDownload(string trackHash)
    {
        var dir = new DirectoryInfo(DownloadDirectory);
        if (!dir.Exists || string.IsNullOrEmpty(trackHash)) return null;

        var linkedPaths = _libraryService.LinkedFiles();

        var tag = TagWritePolicy.RecoveryMarker + trackHash;
        var found = dir.GetFiles()
            .Where(f => AudioExts.Contains(f.Extension.ToLowerInvariant())
                        && f.Name.Contains(tag, StringComparison.OrdinalIgnoreCase)
                        && !linkedPaths.Contains(f.FullName))
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .FirstOrDefault();
        if (found != null) Log.Information("[DownloadService] Recovered output by track hash: {Path}", found.FullName);
        return found?.FullName;
    }

    private static void PostToUiThread(Action action)
    {
        try
        {
            if (Avalonia.Threading.Dispatcher.UIThread.CheckAccess())
                action();
            else
                Avalonia.Threading.Dispatcher.UIThread.Post(action);
        }
        catch { }
    }

    /// <summary>The yt-dlp arguments for the format and quality chosen in the settings.</summary>
    internal static List<string> SoundFormatArgs(bool useFfmpeg, string audioFormat, string audioQuality, bool isWindows)
    {
        List<string> args = ["-f", ChooseFormatSelector(useFfmpeg, audioFormat, isWindows)];
        if (useFfmpeg && !audioFormat.Equals("best", StringComparison.OrdinalIgnoreCase))
            args.AddRange(["--extract-audio", "--audio-format", audioFormat.Equals("ogg", StringComparison.OrdinalIgnoreCase) ? "vorbis" : audioFormat,
                "--audio-quality", audioQuality switch { "192" => "2", "128" => "4", "96" => "6", _ => "0" }]);
        return args;
    }

    /// <summary>The yt-dlp format choice: on Windows with the native container it prefers m4a audio, otherwise plain best audio.</summary>
    internal static string ChooseFormatSelector(bool useFfmpeg, string audioFormat, bool isWindows)
    {
        var nativeContainer = !useFfmpeg || string.Equals(audioFormat, "best", StringComparison.OrdinalIgnoreCase);
        return nativeContainer && isWindows ? "bestaudio[ext=m4a]/bestaudio/best" : "bestaudio/best";
    }

    // Read per call so a change in Settings applies to the next download without a restart.
    public string DownloadDirectory => NullWavePaths.ResolveDownloadsDir(_prefsService.Current.DownloadDirectory);
    internal int AvailablePermits => _gate.CurrentCount;
}