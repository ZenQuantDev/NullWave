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
    bool ApplyUpdatesAfterExit();
}

public class UpdateService : IUpdateService
{
    internal const string RepoUrl = "https://github.com/ZenQuantDev/NullWave";
    
    private readonly Func<bool?> _includePreReleases;
    private UpdateManager? _manager;
    private bool _managerPreReleases;
    private UpdateInfo? _pendingUpdate;
    private readonly string _displayVersion;

    private bool IncludePreReleases => UpdateVersioning.IncludePreReleases(_includePreReleases(), _displayVersion);

    // Which releases count is fixed when Velopack's manager is made, so a changed setting needs a new one.
    private UpdateManager Manager
    {
        get
        {
            var pre = IncludePreReleases;
            if (_manager != null && _managerPreReleases == pre) return _manager;
            _pendingUpdate = null; // found under the other choice
            _managerPreReleases = pre;
            return _manager = new UpdateManager(new GithubSource(RepoUrl, accessToken: null, prerelease: pre));
        }
    }
    public bool HasStagedUpdate => IsInstalled && Manager.UpdatePendingRestart != null;
    public string? StagedVersion => Manager.UpdatePendingRestart?.Version?.ToString();

    /// <param name="includePreReleases">The user's choice; null follows the installed build. Asked on every check.</param>
    public UpdateService(Func<bool?> includePreReleases)
    {
        _includePreReleases = includePreReleases;
        var infoVer = typeof(UpdateService).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
            
        _displayVersion = UpdateVersioning.Display(infoVer);

        Log.Information("[UpdateService] Initialized. IsInstalled={IsInstalled}, Source={Source}, Version={Version}, PreRelease={PreRelease}", 
            Manager.IsInstalled, InstallSourceInfo.Current, _displayVersion, IncludePreReleases);
    }

    // Self-update only for Velopack builds (installer, AppImage, portable zip); a Flatpak or distro package must not replace its own files.
    public bool IsInstalled => Manager.IsInstalled && InstallSourceInfo.CanSelfUpdate(InstallSourceInfo.Current);
    public string CurrentVersion => Manager.CurrentVersion?.ToString() ?? _displayVersion;

    /// <summary>Asks GitHub for a newer version. A copy that was not installed only gets told about it.</summary>
    public async Task<UpdateCheckResult> CheckForUpdateAsync()
    {
        if (!IsInstalled) return await CheckWithoutUpdaterAsync();

        try
        {
            Log.Information("[UpdateService] Checking for updates (Current: v{Version})...", CurrentVersion);
            _pendingUpdate = await Manager.CheckForUpdatesAsync();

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
            http.DefaultRequestHeaders.UserAgent.ParseAdd(AppVersionInfo.UserAgent);
            var json = await http.GetStringAsync("https://api.github.com/repos/ZenQuantDev/NullWave/releases?per_page=30");
            using var doc = JsonDocument.Parse(json);
            var latest = UpdateVersioning.PickLatestRelease(doc.RootElement, IncludePreReleases);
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

    /// <summary>Downloads the update. It is installed later by <see cref="ApplyUpdatesAfterExit"/>.</summary>
    public async Task<StageResult> StageUpdateAsync(Action<int>? progress = null)
    {
        if (!IsInstalled) return new(StageOutcome.NotInstalled);
        try
        {
            _pendingUpdate ??= await Manager.CheckForUpdatesAsync();
            if (_pendingUpdate == null) return new(StageOutcome.NoUpdate);

            Log.Information("[UpdateService] Downloading update v{Version}...", _pendingUpdate.TargetFullRelease.Version);
            await Manager.DownloadUpdatesAsync(_pendingUpdate, progress);
            Log.Information("[UpdateService] Update staged successfully.");
            return new(StageOutcome.Staged);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[UpdateService] Failed to download/stage update");
            return new(StageOutcome.Failed, ex.Message);
        }
    }

    /// <summary>Starts the updater, which waits up to a minute for NullWave to close, then installs the downloaded update and
    /// starts NullWave again. Close the app right after this. False when there is nothing to install.</summary>
    public bool ApplyUpdatesAfterExit()
    {
        if (!IsInstalled)
        {
            Log.Warning("[UpdateService] Cannot apply updates: app is not installed via Velopack.");
            return false;
        }

        var asset = _pendingUpdate?.TargetFullRelease ?? Manager.UpdatePendingRestart;
        if (asset == null)
        {
            Log.Warning("[UpdateService] No update is staged.");
            return false;
        }
        
        try
        {
            Log.Information("[UpdateService] Applying update v{Version} and restarting...", asset.Version);
            Manager.WaitExitThenApplyUpdates(asset, silent: false, restart: true);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[UpdateService] Failed to apply update and restart");
            return false;
        }
    }
}