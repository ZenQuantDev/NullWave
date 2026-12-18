using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Models;
using NullWave.Helpers;
using Serilog;
using NullWave.Plugins.Contracts;

namespace NullWave.Services.Plugins;

public class YtDlpDownloadProvider : IDownloadProvider
{
    private readonly DownloadService _inner;
    private readonly PreferencesService _prefs;
    private readonly Func<Task<string?>> _versionProbe;

    public string Id => Descriptor.Id;
    public string Name => "yt-dlp Downloader";
    public string Description => "Downloads audio from YouTube, SoundCloud, and other supported sites";
    public PluginState State { get; set; } = PluginState.Unavailable;
    public bool IsEnabled { get; set; } = true;

    public DownloadService Inner => _inner;

    public YtDlpDownloadProvider(DownloadService inner, PreferencesService prefs, Func<Task<string?>>? versionProbe = null)
    {
        _inner = inner;
        _prefs = prefs;
        _versionProbe = versionProbe ?? (() => ToolVersionProbe.GetVersionAsync("yt-dlp"));
        IsEnabled = prefs.Current.EnableYtDlp;
    }

    /// <summary>Starts the provider unless the user turned it off; returns whether it is available.</summary>
    public async Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default)
    {
        if (!IsEnabled)
        {
            State = PluginState.Disabled;
            Log.Information("[{Name}] Disabled by user preference", Name);
            return false;
        }

        ct.ThrowIfCancellationRequested();
        var version = await _versionProbe();

        if (version is null)
        {
            State = PluginState.Unavailable;
            Log.Warning("[{Name}] yt-dlp not found - download features disabled", Name);
            return false;
        }

        State = PluginState.Available;
        Log.Information("[{Name}] yt-dlp {Version} detected - download provider ready", Name, version);
        return true;
    }

    /// <summary>Cancels any running download and marks the provider unavailable.</summary>
    public Task ShutdownAsync(CancellationToken ct = default)
    {
        _inner.CancelCurrentDownload();
        State = PluginState.Unavailable;
        return Task.CompletedTask;
    }

    /// <summary>True when the provider is on and available and the address belongs to a site yt-dlp handles.</summary>
    public bool SupportsUrl(string url)
    {
        if (!IsEnabled || State != PluginState.Available)
            return false;

        return SourceDetector.IsYtDlpSource(SourceDetector.Detect(url));
    }

    /// <summary>Downloads and reports the real outcome: DownloadService raises Completed or Failed for this
    /// track id before its task ends. No event at all means the URL was already being downloaded.</summary>
    public async Task<DownloadResult> DownloadAsync(string url, DownloadOptions options, CancellationToken ct = default)
    {
        if (!IsEnabled || State != PluginState.Available)
            return DownloadResult.Failed("yt-dlp provider not available");

        var trackId = Guid.NewGuid().ToString();
        DownloadResult? result = null;
        void OnCompleted(string id, string path, bool _) { if (id == trackId) result = DownloadResult.Succeeded(path); }
        void OnFailed(string id, string reason, bool _) { if (id == trackId) result = DownloadResult.Failed(reason); }

        _inner.DownloadCompleted += OnCompleted;
        _inner.DownloadFailed += OnFailed;
        try
        {
            await _inner.DownloadAsync(
                trackId: trackId,
                url: url,
                audioFormat: options.Format,
                audioQuality: options.Quality,
                allowPlaylist: false,
                isInteractive: true,
                ct: ct);
        }
        finally
        {
            _inner.DownloadCompleted -= OnCompleted;
            _inner.DownloadFailed -= OnFailed;
        }

        return result ?? DownloadResult.Failed("This URL is already being downloaded");
    }

    public ProviderDescriptor Descriptor { get; } = new(
        Id: "yt-dlp",
        Kind: ProviderKind.Download,
        DisplayName: $"yt-dlp ({string.Join(", ", SupportedSites.All.Where(s => s.IsYtDlpNative).Select(s => s.DisplayName))})"
    );
}