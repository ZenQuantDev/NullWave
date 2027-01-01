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
using Avalonia.Threading;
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

public sealed record TagWriteModeOption(TagWriteMode Value, string DisplayName);
public sealed record ProxyModeOption(ProxyMode Value, string DisplayName);

public partial class SettingsViewModel
{
    // General & Downloads
    public string InboxFolder { get => _prefsService.Current.InboxFolder; set { _prefsService.Update(p => p.InboxFolder = value); OnPropertyChanged(); } }
    public string DownloadDirectory { get => _prefsService.Current.DownloadDirectory; set { _prefsService.Update(p => p.DownloadDirectory = value); OnPropertyChanged(); } }
    public bool AutoFetchMetadata
    {
        get => _prefsService.Current.AutoFetchMetadata;
        set
        {
            bool wasOn = _prefsService.Current.AutoFetchMetadata;
            _prefsService.Update(p => p.AutoFetchMetadata = value);
            OnPropertyChanged();
            if (value && !wasOn) AutoFetchMetadataEnabled?.Invoke();
        }
    }
    public bool AutoPlayNext { get => _prefsService.Current.AutoPlayNext; set { _prefsService.Update(p => p.AutoPlayNext = value); OnPropertyChanged(); } }
    public bool KeepAwakeWhilePlaying { get => _prefsService.Current.KeepAwakeWhilePlaying; set { _prefsService.Update(p => p.KeepAwakeWhilePlaying = value); OnPropertyChanged(); } }
    public bool DownloadOnAdd { get => _prefsService.Current.DownloadOnAdd; set { _prefsService.Update(p => p.DownloadOnAdd = value); OnPropertyChanged(); } }
    public bool ScrobbleToLastFm { get => _prefsService.Current.ScrobbleToLastFm; set { _prefsService.Update(p => p.ScrobbleToLastFm = value); OnPropertyChanged(); } }
    public bool AutoCleanMetadata { get => _prefsService.Current.AutoCleanMetadata; set { _prefsService.Update(p => p.AutoCleanMetadata = value); OnPropertyChanged(); } }
    public bool PreventDuplicateDownloads { get => _prefsService.Current.PreventDuplicateDownloads; set { _prefsService.Update(p => p.PreventDuplicateDownloads = value); OnPropertyChanged(); } }
    private bool? _aria2cFound;
    private bool _checkingAria2c;
    // shortcut: checked once per session; restart after installing aria2c.
    public string Aria2cStatus
    {
        get
        {
            if (!_checkingAria2c) { _checkingAria2c = true; _ = CheckAria2cAsync(); }
            return _aria2cFound switch
            {
                null => "",
                true => LocalizationService.Instance["Settings_Aria2_Found"],
                false => string.Format(LocalizationService.Instance["Settings_Aria2_Missing"], Views.Windows.OnboardingWindow.Aria2Command),
            };
        }
    }

    private async Task CheckAria2cAsync()
    {
        _aria2cFound = await ProcessRunner.CheckExistsAsync("aria2c", new[] { "--version" }, 2000);
        OnPropertyChanged(nameof(Aria2cStatus));
        OnPropertyChanged(nameof(IsAriaReady));
        OnPropertyChanged(nameof(ShowAriaMissing));
    }

    private static readonly string[] ThumbFormats = ["original", "jpeg", "webp"];
    private static readonly int[] ThumbSizes = [0, 640, 1280];
    /// <summary>Index into original / JPEG / WebP; applies to covers saved from now on.</summary>
    public int ThumbnailFormatIndex { get => Math.Max(0, Array.IndexOf(ThumbFormats, _prefsService.Current.ThumbnailFormat)); set { if (value < 0) return; _prefsService.Update(p => p.ThumbnailFormat = ThumbFormats[value]); OnPropertyChanged(); } }
    /// <summary>Index into original size / 640 px / 1280 px.</summary>
    public int ThumbnailSizeIndex { get => Math.Max(0, Array.IndexOf(ThumbSizes, _prefsService.Current.ThumbnailMaxSide)); set { if (value < 0) return; _prefsService.Update(p => p.ThumbnailMaxSide = ThumbSizes[value]); OnPropertyChanged(); } }

    public bool OfferMixSplit { get => _prefsService.Current.OfferMixSplit; set { _prefsService.Update(p => p.OfferMixSplit = value); OnPropertyChanged(); } }
    public bool PreferFileLyrics { get => _prefsService.Current.PreferFileLyrics; set { _prefsService.Update(p => p.PreferFileLyrics = value); OnPropertyChanged(); } }
    public bool SaveLyricsFiles { get => _prefsService.Current.SaveLyricsFiles; set { _prefsService.Update(p => p.SaveLyricsFiles = value); OnPropertyChanged(); } }
    public bool SkipNonMusicParts { get => _prefsService.Current.SkipNonMusicParts; set { _prefsService.Update(p => p.SkipNonMusicParts = value); OnPropertyChanged(); } }
    public bool SortDownloadsByArtist { get => _prefsService.Current.SortDownloadsByArtist; set { _prefsService.Update(p => p.SortDownloadsByArtist = value); OnPropertyChanged(); } }
    public bool UseAria2c { get => _prefsService.Current.UseAria2c; set { _prefsService.Update(p => p.UseAria2c = value); OnPropertyChanged(); } }
    public string YtDlpBrowserCookies { get => _prefsService.Current.YtDlpBrowserCookies; set { _prefsService.Update(p => p.YtDlpBrowserCookies = value); OnPropertyChanged(); } }
    // Unified proxy (D7): one setting for app HTTP and yt-dlp. The password is in the keystore, never in the URL box.
    public IReadOnlyList<ProxyModeOption> ProxyModeOptions => new[]
    {
        new ProxyModeOption(Services.ProxyMode.Off, L("Settings_Proxy_Mode_Off")),
        new ProxyModeOption(Services.ProxyMode.System, L("Settings_Proxy_Mode_System")),
        new ProxyModeOption(Services.ProxyMode.Custom, L("Settings_Proxy_Mode_Custom")),
    };
    public ProxyMode ProxyMode
    {
        get => AppProxy.ModeOf(_prefsService.Current);
        set
        {
            _prefsService.Update(p => p.ProxyMode = value.ToString());
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsCustomProxy));
            ProxyTestResult = string.Empty;
            Log.Information("[Settings] Proxy mode changed to {Mode}", value);
        }
    }
    public bool IsCustomProxy => ProxyMode == Services.ProxyMode.Custom;
    public string ProxyUrl
    {
        get => ProxyCredentials.Split(_prefsService.Current.ProxyUrl).Url;
        set
        {
            var error = AppProxy.Validate(value);
            ProxyUrlError = error == null ? string.Empty : string.Format(L("Settings_Proxy_Invalid"), error);
            if (error != null) return; // keep the saved URL; the box keeps the text so it can be fixed
            var (bare, password) = ProxyCredentials.Split((value ?? string.Empty).Trim());
            if (!string.IsNullOrEmpty(password) && password != ProxyCredentials.Mask) ProxyPassword = Uri.UnescapeDataString(password);
            // A legacy password still in prefs (no OS store) stays unless a new one was typed.
            var url = ProxyCredentials.Join(bare, ProxyCredentials.Split(_prefsService.Current.ProxyUrl).Password);
            _prefsService.Update(p => p.ProxyUrl = url);
            OnPropertyChanged();
            ProxyTestResult = string.Empty;
        }
    }
    public string ProxyPassword
    {
        get => !string.IsNullOrEmpty(_keyStore.GetKey(ProxyCredentials.KeyName(AppProxy.PasswordPref)))
               || ProxyCredentials.HasPassword(_prefsService.Current.ProxyUrl) ? ProxyCredentials.Mask : string.Empty;
        set
        {
            if (value == ProxyCredentials.Mask) return;
            try
            {
                if (string.IsNullOrEmpty(value)) _keyStore.DeleteKey(ProxyCredentials.KeyName(AppProxy.PasswordPref));
                else _keyStore.SaveKey(ProxyCredentials.KeyName(AppProxy.PasswordPref), value);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[Settings] Could not update the proxy password");
                ToastService.Instance.Show(L(string.IsNullOrEmpty(value) ? "Settings_Keys_RemoveFailed" : "Settings_Keys_SaveFailed"), ToastType.Error, 10000);
            }
            OnPropertyChanged();
            ProxyTestResult = string.Empty;
        }
    }
    public string ProxyBypass { get => _prefsService.Current.ProxyBypass; set { _prefsService.Update(p => p.ProxyBypass = value?.Trim() ?? string.Empty); OnPropertyChanged(); } }
    [ObservableProperty] private string _proxyUrlError = string.Empty;
    [ObservableProperty] private string _proxyTestResult = string.Empty;
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(TestProxyCommand))] private bool _isTestingProxy;

    [RelayCommand(CanExecute = nameof(CanTestProxy))]
    private async Task TestProxy()
    {
        IsTestingProxy = true;
        ProxyTestResult = L("Settings_Proxy_Testing");
        try
        {
            var r = await AppProxy.TestAsync(_prefsService.Current);
            ProxyTestResult = r.Ok
                ? string.Format(L("Settings_Proxy_TestOk"), r.Milliseconds, r.Source)
                : string.Format(L("Settings_Proxy_TestFailed"), r.Source, r.Error);
            Log.Information("[Settings] Proxy test via {Source}: {Result} in {Ms} ms {Error}", r.Source, r.Ok ? "OK" : "failed", r.Milliseconds, r.Error ?? string.Empty);
        }
        finally
        {
            IsTestingProxy = false;
        }
    }
    private bool CanTestProxy() => !IsTestingProxy;

    public string YtDlpGeoProxy
    {
        get => ProxyCredentials.Display(_keyStore, nameof(Preferences.YtDlpGeoProxy), _prefsService.Current.YtDlpGeoProxy);
        set { var url = ProxyCredentials.Store(_keyStore, nameof(Preferences.YtDlpGeoProxy), value, _prefsService.Current.YtDlpGeoProxy); _prefsService.Update(p => p.YtDlpGeoProxy = url); OnPropertyChanged(); }
    }
    
    public int MaxConcurrentDownloads
    {
        get => _prefsService.Current.MaxConcurrentDownloads;
        set { _prefsService.Update(p => p.MaxConcurrentDownloads = value); OnPropertyChanged(); MaxConcurrentDownloadsChanged?.Invoke(value); }
    }

    public int MaxDownloadsPerSite
    {
        get => _prefsService.Current.MaxDownloadsPerSite;
        set { _prefsService.Update(p => p.MaxDownloadsPerSite = value); OnPropertyChanged(); MaxDownloadsPerSiteChanged?.Invoke(value); }
    }
    
    public int SkipPenaltyWindowSeconds { get => _prefsService.Current.SkipPenaltyWindowSeconds; set { _prefsService.Update(p => p.SkipPenaltyWindowSeconds = value); OnPropertyChanged(); } }
    public int SkipPenaltyCap { get => _prefsService.Current.SkipPenaltyCap; set { _prefsService.Update(p => p.SkipPenaltyCap = value); OnPropertyChanged(); } }
    public bool EnableAutoBackups { get => _prefsService.Current.EnableAutoBackups; set { _prefsService.Update(p => p.EnableAutoBackups = value); OnPropertyChanged(); } }
    public int BackupRetentionCount { get => _prefsService.Current.BackupRetentionCount; set { _prefsService.Update(p => p.BackupRetentionCount = value); OnPropertyChanged(); } }
    public bool AutoResumeAudiobooks { get => _prefsService.Current.AutoResumeAudiobooks; set { _prefsService.Update(p => p.AutoResumeAudiobooks = value); OnPropertyChanged(); } }
    public float AudiobookPlaybackRate { get => _prefsService.Current.AudiobookPlaybackRate; set { _prefsService.Update(p => p.AudiobookPlaybackRate = value); OnPropertyChanged(); } }

    // Audio
    public string AudioQuality { get => _prefsService.Current.AudioQuality; set { _prefsService.Update(p => p.AudioQuality = value); OnPropertyChanged(); } }
    public string AudioFormat { get => _prefsService.Current.AudioFormat; set { _prefsService.Update(p => p.AudioFormat = value); OnPropertyChanged(); } }
    public IReadOnlyList<SettingOption> EmbeddedCoverOptions =>
    [
        new("0", L("Settings_Downloads_Cover_Original")), new("1200", "1200 px"), new("600", "600 px"), new("300", "300 px"),
        new("-1", L("Settings_Downloads_Cover_None")),
    ];

    public SettingOption? SelectedEmbeddedCover
    {
        get => EmbeddedCoverOptions.FirstOrDefault(o => o.Key == _prefsService.Current.EmbeddedCoverSize.ToString());
        set
        {
            if (value is null || !int.TryParse(value.Key, out var size)) return;
            _prefsService.Update(p => p.EmbeddedCoverSize = size);
            OnPropertyChanged();
        }
    }

    public bool FadeOnPauseEnabled { get => _prefsService.Current.FadeOnPauseEnabled; set { _prefsService.Update(p => p.FadeOnPauseEnabled = value); OnPropertyChanged(); } }
    
    public int FadeOnPauseDurationMs
    {
        get => _prefsService.Current.FadeOnPauseDurationMs;
        set { _prefsService.Update(p => p.FadeOnPauseDurationMs = value); OnPropertyChanged(); OnPropertyChanged(nameof(FadeDurationDisplay)); }
    }
    
    public bool CrossfadeEnabled { get => _prefsService.Current.CrossfadeEnabled; set { _prefsService.Update(p => p.CrossfadeEnabled = value); OnPropertyChanged(); } }
    
    public bool GaplessEnabled { get => _prefsService.Current.GaplessEnabled; set { _prefsService.Update(p => p.GaplessEnabled = value); OnPropertyChanged(); } }

    public int CrossfadeDurationSeconds
    {
        get => _prefsService.Current.CrossfadeDurationSeconds;
        set { _prefsService.Update(p => p.CrossfadeDurationSeconds = value); OnPropertyChanged(); OnPropertyChanged(nameof(CrossfadeDurationDisplay)); }
    }
    
    public float ScrobbleThreshold
    {
        get => _prefsService.Current.ScrobbleThreshold;
        set { _prefsService.Update(p => p.ScrobbleThreshold = value); OnPropertyChanged(); OnPropertyChanged(nameof(ScrobbleThresholdDisplay)); }
    }

    // Appearance & Layout
    // NOTE: accent lists are bound in XAML via {x:Static services:ThemeService.BaseAccents},
    // so no ViewModel proxy properties are needed here.
    public string ThemeMode
    {
        get => _prefsService.Current.ThemeMode;
        set { _prefsService.Update(p => p.ThemeMode = value); OnPropertyChanged(); OnPropertyChanged(nameof(ActivePresetId)); OnPropertyChanged(nameof(ShowWallpaperTrueBlackWarning)); ThemeService.Instance.ApplyThemeMode(value); }
    }

    public bool AutoEffectsTier
    {
        get => _prefsService.Current.AutoEffectsTier;
        set
        {
            _prefsService.Update(p => p.AutoEffectsTier = value);
            OnPropertyChanged();

            EffectsTierPreferencesChanged?.Invoke();
        }
    }

    public string EffectsTier
    {
        get => _prefsService.Current.EffectsTier;
        set
        {
            _prefsService.Update(p => p.EffectsTier = value);
            OnPropertyChanged();

            EffectsTierPreferencesChanged?.Invoke();
        }
    }

    public EffectsTier CurrentEffectsTier => EffectsTierResolver.Shared.Current;

    public string EffectsTierLabel
    {
        get
        {
            var tier = LocalizationService.Instance[$"Settings_Appearance_EffectsTier_{CurrentEffectsTier}"];
            var gpu = HardwareDetector.CachedOrNull()?.GpuName;
            var label = gpu is null or "Unknown" ? tier : $"{tier} ({gpu})";
            return EffectsTierResolver.Shared.IsOnBattery
                ? $"{label} · {LocalizationService.Instance["Settings_Appearance_EffectsTier_OnBattery"]}"
                : label;
        }
    }

    /// <summary>"Auto", "Standard" or "Minimal": what the user chose, not what auto resolved to.</summary>
    public bool ShowSidebarFilters { get => _prefsService.Current.ShowSidebarFilters; set { _prefsService.Update(p => p.ShowSidebarFilters = value); OnPropertyChanged(); } }
    public bool ShowSidebarSources { get => _prefsService.Current.ShowSidebarSources; set { _prefsService.Update(p => p.ShowSidebarSources = value); OnPropertyChanged(); } }

    private static readonly System.Collections.Generic.Dictionary<string, string> SectionLabelKeys = new()
    {
        [SidebarSections.Filters] = "Sidebar_Section_Filters", [SidebarSections.Sources] = "Sidebar_Section_Sources",
        [SidebarSections.Folders] = "Sidebar_Section_Folders", [SidebarSections.Unpinned] = "Sidebar_Section_Playlists",
    };

    private bool SectionShown(string id) => id switch
    {
        SidebarSections.Filters => _prefsService.Current.ShowSidebarFilters,
        SidebarSections.Sources => _prefsService.Current.ShowSidebarSources,
        SidebarSections.Folders => _prefsService.Current.ShowSidebarFolders,
        _ => _prefsService.Current.ShowSidebarUnpinned,
    };

    private void SetSectionShown(string id, bool shown) => _prefsService.Update(p =>
    {
        switch (id)
        {
            case SidebarSections.Filters: p.ShowSidebarFilters = shown; break;
            case SidebarSections.Sources: p.ShowSidebarSources = shown; break;
            case SidebarSections.Folders: p.ShowSidebarFolders = shown; break;
            default: p.ShowSidebarUnpinned = shown; break;
        }
    });

    /// <summary>The sidebar sections in their saved order, for the Appearance page (rebuilt on a move, reset or language change).</summary>
    public System.Collections.Generic.IReadOnlyList<SidebarSectionRow> SidebarSectionRows
    {
        get
        {
            var order = SidebarSections.Normalize(_prefsService.Current.SidebarSectionOrder);
            return order.Select((id, i) => new SidebarSectionRow(id, LocalizationService.Instance[SectionLabelKeys[id]],
                SectionShown(id), i > 0, i < order.Count - 1, SetSectionShown)).ToList();
        }
    }

    [RelayCommand] private void MoveSidebarSectionUp(string? id) => MoveSidebarSection(id, -1);
    [RelayCommand] private void MoveSidebarSectionDown(string? id) => MoveSidebarSection(id, 1);

    private void MoveSidebarSection(string? id, int delta)
    {
        if (id == null) return;
        _prefsService.Update(p => p.SidebarSectionOrder = SidebarSections.Move(p.SidebarSectionOrder, id, delta));
        OnPropertyChanged(nameof(SidebarSectionRows));
    }

    /// <summary>Back to today's layout: default order, nothing folded or hidden. Pins and playlists are not touched.</summary>
    [RelayCommand]
    private void ResetSidebar()
    {
        _prefsService.Update(p =>
        {
            p.SidebarSectionOrder = new();
            p.SidebarItemOrder = new();
            p.NavOrder = new();
            p.SidebarCollapsedSections = new();
            p.ShowSidebarFilters = p.ShowSidebarSources = p.ShowSidebarFolders = p.ShowSidebarUnpinned = true;
        });
        OnPropertyChanged(nameof(SidebarSectionRows));
        OnPropertyChanged(nameof(ShowSidebarFilters));
        OnPropertyChanged(nameof(ShowSidebarSources));
        ToastService.Instance.Show(LocalizationService.Instance["Toast_SidebarReset"], ToastType.Success);
    }

    public string MotionMode => _prefsService.Current.MotionMode;

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void SetMotionMode(string mode)
    {
        _prefsService.Update(p => p.MotionMode = mode);
        MotionScale.Apply(MotionScale.FromMode(mode));
        OnPropertyChanged(nameof(MotionMode));
    }

    public string EffectsMode => AutoEffectsTier ? "Auto" : EffectsTier;

    [RelayCommand]
    private void SetEffectsMode(string mode)
    {
        _prefsService.Update(p =>
        {
            p.AutoEffectsTier = mode == "Auto";
            if (mode != "Auto") p.EffectsTier = mode;
        });

        OnPropertyChanged(nameof(AutoEffectsTier));
        OnPropertyChanged(nameof(EffectsTier));
        OnPropertyChanged(nameof(EffectsMode));
        EffectsTierPreferencesChanged?.Invoke(); // re-applies the battery override and notifies the resolver
    }

    private void OnEffectsTierResolverPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(EffectsTierResolver.Current))
            return;

        void Notify()
        {
            OnPropertyChanged(nameof(CurrentEffectsTier));
            OnPropertyChanged(nameof(EffectsTierLabel));
            
        }

        if (Dispatcher.UIThread.CheckAccess())
            Notify();
        else
            Dispatcher.UIThread.Post(Notify);
    }

    public string ActivePresetId
    {
        get
        {
            var preferences = _prefsService.Current;
            foreach (var preset in ThemeService.AppearancePresets)
            {
                if (preferences.ThemeMode == preset.ThemeMode &&
                    preferences.AccentColor == preset.AccentColor &&
                    preferences.TrackRowStyle == preset.TrackRowStyle &&
                    preferences.FontScale == preset.FontScale)
                    return preset.Id;
            }
            return string.Empty;
        }
    }

    [RelayCommand]
    private void ApplyAppearancePreset(string presetId)
    {
        var preset = ThemeService.AppearancePresets.FirstOrDefault(item => item.Id == presetId);
        if (preset == null) return;

        var action = WallpaperGuard.PresetWallpaperAction(
            _prefsService.Current.WallpaperStyle, preset.SceneId, WallpaperService.Instance.MinimalTier);

        _prefsService.Update(p =>
        {
            p.ThemeMode = preset.ThemeMode;
            p.AccentColor = preset.AccentColor;
            p.TrackRowStyle = preset.TrackRowStyle;
            p.FontScale = preset.FontScale;
            if (action == PresetWallpaperAction.ApplyScene)
            {
                p.WallpaperStyle = "Scene";
                p.WallpaperSceneId = preset.SceneId!;
                if (preset.WallpaperOpacity.HasValue) p.WallpaperOpacity = preset.WallpaperOpacity.Value;
            }
            else if (action == PresetWallpaperAction.TurnOff)
            {
                p.WallpaperStyle = "None";
            }
        });
        OnPropertyChanged(nameof(ThemeMode));
        OnPropertyChanged(nameof(AccentColor));
        OnPropertyChanged(nameof(TrackRowStyle));
        OnPropertyChanged(nameof(FontScale));
        OnPropertyChanged(nameof(ActivePresetId));
        if (action != PresetWallpaperAction.Keep)
        {
            OnPropertyChanged(nameof(WallpaperStyle));
            OnPropertyChanged(nameof(WallpaperSceneId));
            OnPropertyChanged(nameof(WallpaperSelectionKey));
            OnPropertyChanged(nameof(WallpaperOpacity));
            OnPropertyChanged(nameof(WallpaperStatusLabel));
        }
        OnPropertyChanged(nameof(ShowWallpaperTrueBlackWarning));
        ThemeService.Instance.ApplyAll(_prefsService.Current);
        WallpaperService.Instance.ApplyFrom(_prefsService.Current);


        if (action == PresetWallpaperAction.Skip)
            ToastService.Instance.Show(L("Settings_Appearance_Preset_WallpaperSkipped"), ToastType.Info);
    }

    [RelayCommand]
    private void ResetAppearance()
    {
        var defaults = new Preferences();
        _prefsService.Update(p =>
        {
            p.ThemeMode = defaults.ThemeMode;
            p.AccentColor = defaults.AccentColor;
            p.LogoLook = defaults.LogoLook;
            p.TrackRowStyle = defaults.TrackRowStyle;
            p.FontScale = defaults.FontScale;
            p.CompactMode = defaults.CompactMode;
            p.SidebarWidth = defaults.SidebarWidth;
            p.ProfileFrameStyle = defaults.ProfileFrameStyle;
            p.WallpaperStyle = defaults.WallpaperStyle;
            p.WallpaperPath = defaults.WallpaperPath;
            p.WallpaperOpacity = defaults.WallpaperOpacity;
            p.WallpaperBlur = defaults.WallpaperBlur;
            p.WallpaperFit = defaults.WallpaperFit;
            p.WallpaperFocalX = defaults.WallpaperFocalX;
            p.WallpaperFocalY = defaults.WallpaperFocalY;
            p.WallpaperSceneId = defaults.WallpaperSceneId;
            p.WallpaperBuiltInId = string.Empty;
            p.WallpaperSlideshowFolder = defaults.WallpaperSlideshowFolder;
            p.WallpaperRotation = defaults.WallpaperRotation;
            p.WallpaperPlaylistArt = defaults.WallpaperPlaylistArt;
            p.SceneMotion = defaults.SceneMotion;
            p.SceneReactive = defaults.SceneReactive;
            p.AccentFollowsMusic = defaults.AccentFollowsMusic; // or the playing cover keeps tinting the reset accent
            p.AutoSceneWeather = defaults.AutoSceneWeather;
        });

        OnPropertyChanged((string?)null); // all of them
        ThemeService.Instance.ApplyAll(_prefsService.Current);
        WallpaperService.Instance.ApplyFrom(_prefsService.Current);
    }

    public string LogoLook
    {
        get => _prefsService.Current.LogoLook;
        set
        {
            _prefsService.Update(p => p.LogoLook = value);
            OnPropertyChanged();
            ThemeService.Instance.SetLogoLook(value);
        }
    }

    public string AccentColor
    {
        get => _prefsService.Current.AccentColor;
        set 
        { 
            _prefsService.Update(p => p.AccentColor = value); 
            OnPropertyChanged(); 
            OnPropertyChanged(nameof(ActivePresetId));
            ThemeService.Instance.ApplyAccent(value); 
 
        }
    }
    public string TrackRowStyle
    {
        get => _prefsService.Current.TrackRowStyle;
        set { _prefsService.Update(p => p.TrackRowStyle = value); OnPropertyChanged(); OnPropertyChanged(nameof(ActivePresetId)); ThemeService.Instance.ApplyDensity(_prefsService.Current); }
    }
    public string FontScale
    {
        get => _prefsService.Current.FontScale;
        set { _prefsService.Update(p => p.FontScale = value); OnPropertyChanged(); OnPropertyChanged(nameof(ActivePresetId)); ThemeService.Instance.ApplyFontScale(value); }
    }
    public bool CompactMode
    {
        get => _prefsService.Current.CompactMode;
        set { _prefsService.Update(p => p.CompactMode = value); OnPropertyChanged(); ThemeService.Instance.ApplyDensity(_prefsService.Current); }
    }
    public string SidebarWidth
    {
        get => _prefsService.Current.SidebarWidth;
        set { _prefsService.Update(p => p.SidebarWidth = value); OnPropertyChanged(); ThemeService.Instance.ApplySidebarWidth(value); }
    }
    public string ProfileFrameStyle
    {
        get => _prefsService.Current.ProfileFrameStyle;
        set { _prefsService.Update(p => p.ProfileFrameStyle = value); OnPropertyChanged(); ThemeService.Instance.ApplyProfileFrame(value); }
    }

    // AI & Smart Features
    public string SelectedModel { get => _prefsService.Current.SelectedAIModel; set { _prefsService.Update(p => p.SelectedAIModel = value); OnPropertyChanged(); OnModelChoiceChanged(); } }
    public bool UseLocalAI { get => _prefsService.Current.UseLocalAI; set { _prefsService.Update(p => p.UseLocalAI = value); OnPropertyChanged(); } }
    public double Latitude { get => _prefsService.Current.Latitude; set { _prefsService.Update(p => p.Latitude = value); OnPropertyChanged(); } }
    public double Longitude { get => _prefsService.Current.Longitude; set { _prefsService.Update(p => p.Longitude = value); OnPropertyChanged(); } }
    public bool AutoGenerateMoodPlaylist { get => _prefsService.Current.AutoGenerateMoodPlaylist; set { _prefsService.Update(p => p.AutoGenerateMoodPlaylist = value); OnPropertyChanged(); } }
    public string ExportFormat { get => _prefsService.Current.ExternalAIExportFormat; set { _prefsService.Update(p => p.ExternalAIExportFormat = value); OnPropertyChanged(); } }
    
    public string BatteryModel
    {
        get => _prefsService.Current.BatteryModel;
        set { if (value == null) return; _prefsService.Update(p => p.BatteryModel = value); OnPropertyChanged(); OnModelChoiceChanged(); } // null: the dropdown's list was replaced
    }
    public bool AutoPowerModelSwitch
    {
        get => _prefsService.Current.AutoPowerModelSwitch;
        set { _prefsService.Update(p => p.AutoPowerModelSwitch = value); OnPropertyChanged(); OnModelChoiceChanged(); }
    }
    private void OnModelChoiceChanged()
    {
        ModelChoiceChanged?.Invoke();
        RaiseModels();
    }
    
    public bool AIFeaturesEnabled
    {
        get => _prefsService.Current.AIFeaturesEnabled;
        set
        {
            _prefsService.Update(p => p.AIFeaturesEnabled = value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(AIFeaturesControlsEnabled));
            OnPropertyChanged(nameof(CanUseLocalAi));

            AIFeaturesEnabledChanged?.Invoke(value);
            RaiseModels();
            UpdateSetupList();
        }
    }

    // Queue
    public int QueueAutoFillSize
    {
        get => _prefsService.Current.QueueAutoFillSize;
        set { _prefsService.Update(p => p.QueueAutoFillSize = value); OnPropertyChanged(); }
    }
    public bool KeepPlayingSimilar
    {
        get => _prefsService.Current.KeepPlayingSimilar;
        set { _prefsService.Update(p => p.KeepPlayingSimilar = value); OnPropertyChanged(); }
    }

    public bool QueueManualInsertAtBlockEnd
    {
        get => _prefsService.Current.QueueManualInsertAtBlockEnd;
        set { _prefsService.Update(p => p.QueueManualInsertAtBlockEnd = value); OnPropertyChanged(); }
    }

    // Logging
    public bool VerboseLogging
    {
        get => _prefsService.Current.VerboseLogging;
        set
        {
            _prefsService.Update(p => p.VerboseLogging = value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(LoggingModeLabel));

            Helpers.Logging.NullWaveLogConfig.LevelSwitch.MinimumLevel = value ? LogEventLevel.Debug : LogEventLevel.Information;
            Log.Information("[Settings] Logging mode changed to {Mode}", value ? "Advanced/Verbose" : "Default");
        }
    }

    // Experimental Features
    public bool EnableExperimentalFeatures 
    { 
        get => _prefsService.Current.EnableExperimentalFeatures; 
        set 
        { 
            _prefsService.Update(p => p.EnableExperimentalFeatures = value); 
            OnPropertyChanged(); 
            OnPropertyChanged(nameof(IsExperimentalModeActive)); 
            OnPropertyChanged(nameof(ShowAdvancedFeatures));
        } 
    }

    public bool ForceAllFeatures
    {
        get => _prefsService.Current.ForceAllFeatures;
        set
        {
            _prefsService.Update(p => p.ForceAllFeatures = value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(ShowAdvancedFeatures));
        }
    }

    public bool SeasonalGreetingEnabled { get => _prefsService.Current.SeasonalGreetingEnabled; set { _prefsService.Update(p => p.SeasonalGreetingEnabled = value); OnPropertyChanged(); } }
    public bool ShowInfoToasts { get => _prefsService.Current.ShowInfoToasts; set { _prefsService.Update(p => p.ShowInfoToasts = value); OnPropertyChanged(); } }
    public bool ShowSuccessToasts { get => _prefsService.Current.ShowSuccessToasts; set { _prefsService.Update(p => p.ShowSuccessToasts = value); OnPropertyChanged(); } }
    public bool ShowWarningToasts { get => _prefsService.Current.ShowWarningToasts; set { _prefsService.Update(p => p.ShowWarningToasts = value); OnPropertyChanged(); } }

    public bool SystemNotifications { get => _prefsService.Current.SystemNotifications; set { _prefsService.Update(p => p.SystemNotifications = value); OnPropertyChanged(); } }

    /// <summary>Shows one toast whatever the switches say, so the user sees where they appear.</summary>
    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private async System.Threading.Tasks.Task TestNotification()
    {
        // Time to click another window: the system's message only comes when NullWave is not in front.
        if (ToastService.Instance.NativeEnabled()) await System.Threading.Tasks.Task.Delay(3000);
        ToastService.Instance.Show(L("Settings_Notifications_TestMessage"), ToastType.Info, priority: ToastPriority.High, important: true);
    }

    /// <summary>Off stops measuring listening time and hides the streak. Stored days are kept.</summary>
    public bool ListeningStreakEnabled
    {
        get => _prefsService.Current.ListeningStreakEnabled;
        set
        {
            _prefsService.Update(p => p.ListeningStreakEnabled = value);
            OnPropertyChanged();
        }
    }

    /// <summary>Off stops saving which songs are played. Saved plays stay until they are cleared; play counts go on.</summary>
    public bool SongHistoryEnabled
    {
        get => _prefsService.Current.SongHistoryEnabled;
        set { _prefsService.Update(p => p.SongHistoryEnabled = value); OnPropertyChanged(); }
    }

    /// <summary>Asks the main window's view model, which has the library, to delete the song history and say how it went.</summary>
    public event Action? ClearSongHistoryRequested;

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private async Task ClearSongHistory()
    {
        if (await DialogService.Instance.ShowDialogAsync<bool>(new Views.ConfirmDialog(L("Settings_General_History_Clear"), L("Settings_General_History_ClearConfirm"), holdToConfirm: true)))
            ClearSongHistoryRequested?.Invoke();
    }

    /// <summary>Closing the window hides NullWave in the tray instead of ending it.</summary>
    public bool CloseToTray
    {
        get => _prefsService.Current.CloseToTray;
        set { _prefsService.Update(p => p.CloseToTray = value); OnPropertyChanged(); }
    }

    /// <summary>Whether NullWave may look at the copied text to offer a link or a profile code. Off: the clipboard is never read by itself.</summary>
    public bool OfferCopiedText
    {
        get => _prefsService.Current.OfferCopiedText;
        set { _prefsService.Update(p => p.OfferCopiedText = value); OnPropertyChanged(); }
    }

    public bool StreakReminder
    {
        get => _prefsService.Current.StreakReminder;
        set { _prefsService.Update(p => p.StreakReminder = value); OnPropertyChanged(); }
    }

    /// <summary>Bare letter/digit shortcuts (N, P, M). Off meets WCAG 2.1.4; Ctrl/Alt chords keep working.</summary>
    public bool SingleLetterShortcuts
    {
        get => _prefsService.Current.SingleLetterShortcuts;
        set
        {
            _prefsService.Update(p => p.SingleLetterShortcuts = value);
            OnPropertyChanged();
        }
    }

    /// <summary>Game controller input (SDL). Off by default; SDL is not loaded while off.</summary>
    public bool ControllerEnabled
    {
        get => _prefsService.Current.ControllerEnabled;
        set
        {
            _prefsService.Update(p => p.ControllerEnabled = value);
            GamepadService.Shared.SetEnabled(value);
            OnPropertyChanged();
        }
    }

    public string ControllerStatus => string.Format(L("Settings_General_Controller_Status"),
        GamepadService.Shared.ControllerName ?? L("Settings_General_Controller_None"));

    [RelayCommand]
    private void OpenKeymapFile()
    {
        try
        {
            Keymap.WriteDefaultsIfMissing(NullWavePaths.KeymapPath);
            ShellHelper.OpenDocument(NullWavePaths.KeymapPath);
        }
        catch (Exception ex) { Log.Warning(ex, "[Settings] Could not create or open keymap.json"); }
    }

    /// <summary>Returns true if Experimental Features OR Dev Mode is active.</summary>
    public bool IsExperimentalModeActive => EnableExperimentalFeatures || IsDevMode;
    public bool ShowAdvancedFeatures => ForceAllFeatures || IsExperimentalModeActive;


    // Localized Formatters
    public string LoggingModeLabel => string.Format(L("Settings_Dynamic_Log_CurrentMode"), VerboseLogging ? L("Settings_Dynamic_Log_Verbose") : L("Settings_Dynamic_Log_Default"));
    public string FadeDurationDisplay => string.Format(L("Unit_Milliseconds"), FadeOnPauseDurationMs);
    public string CrossfadeDurationDisplay => string.Format(L("Unit_Seconds"), CrossfadeDurationSeconds);
    public string ScrobbleThresholdDisplay => string.Format(L("Settings_Dynamic_Scrobble_Threshold"), ScrobbleThreshold);
    public bool AIFeaturesControlsEnabled => AIFeaturesEnabled;

    public IReadOnlyList<TagWriteModeOption> TagWriteModeOptions => new[]
    {
        new TagWriteModeOption(TagWriteMode.Never, L("Settings_Downloads_TagWriteMode_Never")),
        new TagWriteModeOption(TagWriteMode.DownloadsOnly, L("Settings_Downloads_TagWriteMode_DownloadsOnly")),
        new TagWriteModeOption(TagWriteMode.Always, L("Settings_Downloads_TagWriteMode_Always"))
    };
    
    public TagWriteMode TagWriteMode
    {
        get => _prefsService.Current.TagWriteMode;
        set
        {
            _prefsService.Update(p => p.TagWriteMode = value);
            OnPropertyChanged();
            Log.Information("[Settings] TagWriteMode changed to {Mode}", value);
        }
    }
    
}