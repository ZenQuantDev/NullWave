using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullWave.Helpers;
using NullWave.Helpers.Logging;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.Plugins;
using NullWave.Services.Security;
using NullWave.Services.SmartSorting;
using NullWave.ViewModels.Settings;
using Serilog;
using Serilog.Events;

namespace NullWave.ViewModels;

public partial class SettingsViewModel
{
    #region API Keys Properties
    private string _youtubeApiKey = string.Empty;
    public string YouTubeApiKey
    {
        get => _youtubeApiKey;
        set { if (SetProperty(ref _youtubeApiKey, value)) { OnPropertyChanged(nameof(IsYouTubeKeyValid)); } }
    }

    /// <summary>The user's own AcoustID key, for "Identify by sound". Shown once NullWave has its application key.</summary>
    [ObservableProperty] private string _acoustIdKey = string.Empty;
    public bool HasAcoustId => SongIdentifier.AppKey.Length > 0;

    private string _spotifyClientId = string.Empty;
    public string SpotifyClientId { get => _spotifyClientId; set => SetProperty(ref _spotifyClientId, value); }

    private string _spotifyClientSecret = string.Empty;
    public string SpotifyClientSecret { get => _spotifyClientSecret; set => SetProperty(ref _spotifyClientSecret, value); }

    private string _soundCloudClientId = string.Empty;
    public string SoundCloudClientId { get => _soundCloudClientId; set => SetProperty(ref _soundCloudClientId, value); }

    private string _lastFmApiKey = string.Empty;
    public string LastFmApiKey
    {
        get => _lastFmApiKey;
        set { if (SetProperty(ref _lastFmApiKey, value)) { OnPropertyChanged(nameof(IsLastFmKeyValid)); } }
    }

    private string _lastFmApiSecret = string.Empty;
    public string LastFmApiSecret { get => _lastFmApiSecret; set => SetProperty(ref _lastFmApiSecret, value); }

    private string _openWeatherApiKey = string.Empty;
    public string OpenWeatherApiKey
    {
        get => _openWeatherApiKey;
        set { if (SetProperty(ref _openWeatherApiKey, value)) { OnPropertyChanged(nameof(IsOpenWeatherKeyValid)); } }
    }

    public bool IsYouTubeKeyValid => !string.IsNullOrWhiteSpace(YouTubeApiKey) && YouTubeApiKey.StartsWith("AIza", System.StringComparison.OrdinalIgnoreCase) && YouTubeApiKey.Length >= 30;
    public bool IsLastFmKeyValid => !string.IsNullOrWhiteSpace(LastFmApiKey) && LastFmApiKey.Length == 32;
    public bool IsOpenWeatherKeyValid => !string.IsNullOrWhiteSpace(OpenWeatherApiKey) && OpenWeatherApiKey.Length == 32;
    public bool IsWeakerKeyStorageActive => _keyStore.UsesWeakerFallback || _keyStore.IsProtectorMissing;
    public string KeyStorageFallbackNotice => _keyStore.IsProtectorMissing
        ? L("Toast_KeyStoreUnreadable")
        : OperatingSystem.IsLinux()
        ? L("Settings_ApiKeys_WeakerStorageLinux")
        : OperatingSystem.IsWindows()
            ? L("Settings_ApiKeys_WeakerStorageWindows")
            : L("Settings_ApiKeys_WeakerStorageOther");
    #endregion

    #region LastFm State
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LastFmStateLabel))]
    [NotifyPropertyChangedFor(nameof(IsLastFmConnected))]
    [NotifyPropertyChangedFor(nameof(IsLastFmAwaitingAuth))]
    private LastFmConnectionState _lastFmState = LastFmConnectionState.Disconnected;

    [ObservableProperty] private string _lastFmUsername = string.Empty;
    [ObservableProperty] private string _lastFmStatusMessage = string.Empty;

    public bool IsLastFmConnected => LastFmState == LastFmConnectionState.Connected;
    public bool IsLastFmAwaitingAuth => LastFmState == LastFmConnectionState.AwaitingAuth;
    
    public string LastFmStateLabel => LastFmState switch
    {
        LastFmConnectionState.Connected => string.Format(L("Settings_Dynamic_LastFm_Connected"), LastFmUsername),
        LastFmConnectionState.AwaitingAuth => L("Settings_Dynamic_LastFm_Awaiting"),
        LastFmConnectionState.Error => L("Settings_Dynamic_LastFm_Error"),
        _ => L("Settings_Dynamic_LastFm_Disconnected")
    };
    #endregion

    #region Commands
    private readonly HashSet<string> _shownKeys = new(); // the keys whose boxes held a value

    private string ShowKey(string name)
    {
        var value = _keyStore.GetKey(name) ?? string.Empty;
        if (value.Length > 0) _shownKeys.Add(name);
        return value;
    }

    [RelayCommand] private void SaveKeys()
    {
        var saved = new List<string>();
        void Save(string name, string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                // Emptied by the person. A box that was empty from the start says nothing: the keyring may have been locked.
                if (value.Length > 0 || !_shownKeys.Contains(name)) return;
                _keyStore.DeleteKey(name);
                _shownKeys.Remove(name); // only now: a locked keyring throws, and the next try must still delete it
            }
            else { _keyStore.SaveKey(name, value); _shownKeys.Add(name); }
            saved.Add(name);
        }

        try
        {
            Save("YouTube", YouTubeApiKey);
            Save(SongIdentifier.KeyName, AcoustIdKey);
            Save("Spotify:ClientId", SpotifyClientId);
            Save("Spotify:ClientSecret", SpotifyClientSecret);
            Save("SoundCloud", SoundCloudClientId);
            Save("LastFm", LastFmApiKey);
            Save("LastFm:Secret", LastFmApiSecret);
            Save("OpenWeather", OpenWeatherApiKey);
        }
        catch (IOException ex)
        {
            Log.Warning(ex, "[Settings] The API keys could not be saved");
            ToastService.Instance.Show(L("Settings_Keys_SaveFailed"), ToastType.Error, 10000);
            return;
        }
        if (_keyStore.IsSessionOnly) ToastService.Instance.Show(KeyStorageFallbackNotice, ToastType.Warning);
        RefreshKeyStorageNotice();
        ReinitializeKeyedPlugins(saved);
    }

    [RelayCommand] private void DeleteApiKeys()
    {
        _secureDelete.DeleteApiKeys();
        YouTubeApiKey = AcoustIdKey = SpotifyClientId = SpotifyClientSecret = SoundCloudClientId = LastFmApiKey = LastFmApiSecret = OpenWeatherApiKey = string.Empty;
        RefreshKeyStorageNotice();
        ReinitializeKeyedPlugins();
        ToastService.Instance.Show(L("Settings_ApiKeys_Deleted"), ToastType.Success);
    }

    [RelayCommand] private void DeleteLogs()
    {
        _secureDelete.DeleteLogs();
        ToastService.Instance.Show(L("Settings_Logs_Deleted"), ToastType.Success);
    }
    
    // The two choices live in the confirmation window itself, so each wipe starts from these defaults.

    [RelayCommand] private async Task DeleteEverything()
    {
        var musicDir = NullWavePaths.ResolveDownloadsDir(_prefsService.Current.DownloadDirectory);
        // Say what will happen before asking: songs go to the Recycle Bin, the rest is deleted for good.
        var (count, bytes) = await Task.Run(() => _secureDelete.CountMusic([musicDir]));
        var message = L("Settings_Advanced_Wipe_Desc")
            + (count > 0 ? "\n\n" + string.Format(L("Settings_Advanced_Wipe_Songs"), count, Helpers.Converters.FileSizeConverter.Format(bytes)) : "");
        var dialog = new Views.ConfirmDialog(L("Settings_Advanced_Wipe_Title"), message, holdToConfirm: true)
            .AddOption(L("Settings_Advanced_Wipe_OptCopy"), true)
            .AddOption(L("Settings_Advanced_Wipe_OptMusic"), false);
        if (!await DialogService.Instance.ShowDialogAsync<bool>(dialog)) return;
        var saveCopy = dialog.IsOptionChecked(0);
        var options = new WipeOptions(KeepMusic: dialog.IsOptionChecked(1));
        string? backup = null;
        try { if (saveCopy) backup = await Task.Run(_secureDelete.BackupBeforeWipe); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error(ex, "[Settings] No copy could be saved, so nothing was wiped");
            ToastService.Instance.Show(L("Settings_Advanced_Wipe_CopyFailed"), ToastType.Error, 10000);
            return;
        }
        var (moved, failed) = await Task.Run(() => _secureDelete.DeleteEverything(options, [musicDir]));
        _secureDelete.ScheduleLeftoverWipe(failed > 0 ? options with { KeepMusic = true } : options);   // what the running app still holds open goes at the next start
        YouTubeApiKey = AcoustIdKey = SpotifyClientId = SpotifyClientSecret = SoundCloudClientId = LastFmApiKey = LastFmApiSecret = OpenWeatherApiKey = string.Empty;
        RefreshKeyStorageNotice();
        ReinitializeKeyedPlugins();
        var text = backup == null ? L("Settings_Advanced_Wipe_Done") : string.Format(L("Settings_Advanced_Wipe_BackedUp"), backup);
        if (failed > 0) text += " " + string.Format(L("Settings_Advanced_Wipe_SongsLeft"), failed);
        ToastService.Instance.Show(text, failed > 0 ? ToastType.Warning : ToastType.Info);
    }

    // Plugins read their keys when they initialize, so a key change takes effect by initializing them again.
    // Only plugins whose keys changed (all keyed plugins when null), so others do not toast "unavailable".
    private void ReinitializeKeyedPlugins(IReadOnlyCollection<string>? changedKeys = null)
    {
        foreach (var row in PluginRows.Where(r => r.IsEnabled && r.Manifest.Permissions.ApiKeys
                     .Any(k => changedKeys == null || changedKeys.Contains(k, StringComparer.OrdinalIgnoreCase))))
            row.Reinitialize();
    }

    private void RefreshKeyStorageNotice()
    {
        OnPropertyChanged(nameof(IsWeakerKeyStorageActive));
        OnPropertyChanged(nameof(KeyStorageFallbackNotice));
        if (_keyStore.SecretServiceClearFailed)
            ToastService.Instance.Show(L("Settings_ApiKeys_SecretServiceClearFailed"), ToastType.Warning);
    }

    [RelayCommand] private async Task ResetPreferences()
    {
        if (!await DialogService.Instance.ShowDialogAsync<bool>(new Views.ConfirmDialog(L("Settings_Advanced_Reset_Title"), L("Settings_Advanced_Reset_Desc"), holdToConfirm: true))) return;
        _prefsService.ResetToDefaults();
        ToastService.Instance.Show(L("Settings_Maintenance_Status_PreferencesReset"), ToastType.Success);
    }

    [RelayCommand] private void LastFmConnect()
    {
        LastFmState = LastFmConnectionState.AwaitingAuth;
        LastFmStatusMessage = L("Settings_Dynamic_LastFm_AuthMsg");
        LastFmConnectRequested?.Invoke();
    }
    
    [RelayCommand] private void LastFmConfirmAuth() => LastFmConfirmAuthRequested?.Invoke();
    [RelayCommand] private void LastFmDisconnect() => LastFmDisconnectRequested?.Invoke();
    #endregion

    #region Reporters
    /// <summary>Last.fm waits until the user allows NullWave in the browser.</summary>
    public void ReportLastFmAwaitingAuth() { LastFmState = LastFmConnectionState.AwaitingAuth; LastFmStatusMessage = L("Settings_Dynamic_LastFm_AuthMsg"); }
    /// <summary>Last.fm is connected; shows the user name.</summary>
    public void ReportLastFmConnected(string username)
    {
        LastFmUsername = username;
        LastFmState = LastFmConnectionState.Connected;
        LastFmStatusMessage = string.Empty;
        ToastService.Instance.Show(string.Format(LocalizationService.Instance["Toast_LastFm_Connected"], username), ToastType.Success);
    }
    /// <summary>Last.fm was disconnected; clears the user name.</summary>
    public void ReportLastFmDisconnected()
    {
        LastFmUsername = string.Empty;
        LastFmState = LastFmConnectionState.Disconnected;
        LastFmStatusMessage = string.Empty;
        ToastService.Instance.Show(LocalizationService.Instance["Toast_LastFm_Disconnected"], ToastType.Info);
    }
    /// <summary>Connecting to Last.fm failed; shows why.</summary>
    public void ReportLastFmAuthFailed(string reason)
    {
        LastFmState = LastFmConnectionState.Error;
        LastFmStatusMessage = reason;
        ToastService.Instance.Show($"Last.fm: {reason}", ToastType.Error);
    }
    #endregion
}