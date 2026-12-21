using System;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using NullWave.Helpers;
using Serilog;
using Velopack;
using Velopack.Sources;

namespace NullWave.Services;

public class UpdateCheckResult
{
    public bool IsUpdateAvailable { get; init; }
    public bool Failed { get; init; }
    public bool NotInstalled { get; init; }
    public InstallSource Source { get; init; } = InstallSourceInfo.Current;
    public string CurrentVersion  { get; init; } = string.Empty;
    public string LatestVersion   { get; init; } = string.Empty;
    public string ReleaseUrl      { get; init; } = string.Empty;
    public string ReleaseNotes    { get; init; } = string.Empty;
}

public enum StageOutcome { Staged, NoUpdate, NotInstalled, Failed }
public sealed record StageResult(StageOutcome Outcome, string? Error = null);

public interface IUpdateService
{
    bool IsInstalled { get; }
    bool HasStagedUpdate { get; }
    string? StagedVersion { get; }
    string CurrentVersion { get; }
    Task<UpdateCheckResult> CheckForUpdateAsync();
    Task<StageResult> StageUpdateAsync(Action<int>? progress = null);
    void ApplyUpdatesAndRestart();
}

public class UpdateService : IUpdateService
{
    internal const string RepoUrl = "https://github.com/ZenQuantDev/NullWave";
    
    private readonly UpdateManager _updateManager;
    private UpdateInfo? _pendingUpdate;
    private readonly string _displayVersion;
    private readonly bool _isPreRelease;
    public bool HasStagedUpdate => IsInstalled && _updateManager.UpdatePendingRestart != null;
    public string? StagedVersion => _updateManager.UpdatePendingRestart?.Version?.ToString();

    public UpdateService()
    {
        var infoVer = typeof(UpdateService).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
            
        _displayVersion = UpdateVersioning.Display(infoVer);
        var isPreRelease = _isPreRelease = UpdateVersioning.IsPreRelease(infoVer);
        
        var source = new GithubSource(RepoUrl, accessToken: null, prerelease: isPreRelease);
        _updateManager = new UpdateManager(source);

        Log.Information("[UpdateService] Initialized. IsInstalled={IsInstalled}, Source={Source}, Version={Version}, PreRelease={PreRelease}", 
            _updateManager.IsInstalled, InstallSourceInfo.Current, _displayVersion, isPreRelease);
    }

    // Self-update only for Velopack builds (installer, AppImage, portable zip); a Flatpak or distro package must not replace its own files.
    public bool IsInstalled => _updateManager.IsInstalled && InstallSourceInfo.CanSelfUpdate(InstallSourceInfo.Current);
    public string CurrentVersion => _updateManager.CurrentVersion?.ToString() ?? _displayVersion;

    public async Task<UpdateCheckResult> CheckForUpdateAsync()
    {
        if (!IsInstalled) return await CheckWithoutUpdaterAsync();

        try
        {
            Log.Information("[UpdateService] Checking for updates (Current: v{Version})...", CurrentVersion);
            _pendingUpdate = await _updateManager.CheckForUpdatesAsync();

            if (_pendingUpdate == null)
            {
                Log.Information("[UpdateService] No update found. v{Version} is up to date.", CurrentVersion);
                return new UpdateCheckResult
                {
                    IsUpdateAvailable = false,
                    CurrentVersion = CurrentVersion,
                    LatestVersion = CurrentVersion,
                    ReleaseUrl = $"{RepoUrl}/releases"
                };
            }

            var versionString = _pendingUpdate.TargetFullRelease.Version.ToString();
            Log.Information("[UpdateService] Update available: v{Version}", versionString);

            return new UpdateCheckResult
            {
                IsUpdateAvailable = true,
                CurrentVersion = CurrentVersion,
                LatestVersion = versionString,
                ReleaseUrl = $"{RepoUrl}/releases/tag/v{versionString}",
                ReleaseNotes = _pendingUpdate.TargetFullRelease.NotesMarkdown ?? "See GitHub for release notes."
            };
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[UpdateService] Update check failed");
            return new UpdateCheckResult
            {
                Failed = true,
                IsUpdateAvailable = false,
                CurrentVersion = CurrentVersion,
                LatestVersion = "unknown"
            };
        }
    }

    // Dev builds and the Linux tar.gz have no Velopack updater: still tell the user a newer release
    // exists and link it, instead of never checking. Public API, no token: nothing secret is sent.
    private async Task<UpdateCheckResult> CheckWithoutUpdaterAsync()
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("NullWave-UpdateCheck");
            var json = await http.GetStringAsync("https://api.github.com/repos/ZenQuantDev/NullWave/releases?per_page=30");
            using var doc = JsonDocument.Parse(json);
            var latest = UpdateVersioning.PickLatestRelease(doc.RootElement, _isPreRelease);
            var newer = latest is { } l && UpdateVersioning.IsNewer(l.Version, _displayVersion);
            Log.Information("[UpdateService] No updater in this build; GitHub latest is v{Latest} (current v{Current}).",
                latest?.Version ?? "none", _displayVersion);
            return new UpdateCheckResult
            {
                NotInstalled = true,
                IsUpdateAvailable = newer,
                CurrentVersion = _displayVersion,
                LatestVersion = newer ? latest!.Value.Version : _displayVersion,
                ReleaseUrl = newer && latest!.Value.Url.Length > 0 ? latest.Value.Url : $"{RepoUrl}/releases"
            };
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            Log.Warning("[UpdateService] Release check without updater failed: {Message}", ex.Message);
            return new UpdateCheckResult { NotInstalled = true, Failed = true, CurrentVersion = _displayVersion, LatestVersion = "unknown" };
        }
    }

    public async Task<StageResult> StageUpdateAsync(Action<int>? progress = null)
    {
        if (!IsInstalled) return new(StageOutcome.NotInstalled);
        try
        {
            _pendingUpdate ??= await _updateManager.CheckForUpdatesAsync();
            if (_pendingUpdate == null) return new(StageOutcome.NoUpdate);

            Log.Information("[UpdateService] Downloading update v{Version}...", _pendingUpdate.TargetFullRelease.Version);
            await _updateManager.DownloadUpdatesAsync(_pendingUpdate, progress);
            Log.Information("[UpdateService] Update staged successfully.");
            return new(StageOutcome.Staged);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[UpdateService] Failed to download/stage update");
            return new(StageOutcome.Failed, ex.Message);
        }
    }

    public void ApplyUpdatesAndRestart()
    {
        if (!IsInstalled)
        {
            Log.Warning("[UpdateService] Cannot apply updates: app is not installed via Velopack.");
            return;
        }

        var asset = _pendingUpdate?.TargetFullRelease ?? _updateManager.UpdatePendingRestart;
        if (asset == null)
        {
            Log.Warning("[UpdateService] ApplyUpdatesAndRestart called but no update is staged.");
            return;
        }
        
        try
        {
            Log.Information("[UpdateService] Applying update v{Version} and restarting...", asset.Version);
            _updateManager.ApplyUpdatesAndRestart(asset);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[UpdateService] Failed to apply update and restart");
        }
    }
}