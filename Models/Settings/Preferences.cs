using System;
using System.Collections.Generic;

namespace NullWave.Models;

public class Preferences
{
    public int Version { get; set; } = 2;
    public string AudioQuality { get; set; } = "best";
    public string AudioFormat { get; set; } = "mp3";
    public string DownloadDirectory { get; set; } = string.Empty;
    /// <summary>Audio files dropped into this folder are added to the library where they lie. Empty means off.</summary>
    public string InboxFolder { get; set; } = string.Empty;
    /// <summary>Legacy yt-dlp-only proxy; moved into ProxyUrl (Custom) on load. Kept so old prefs.json files read.</summary>
    public string YtDlpProxy { get; set; } = string.Empty;
    public string YtDlpGeoProxy { get; set; } = string.Empty;
    // One proxy for all app HTTP and yt-dlp (D7). Off | System | Custom; the password is in the keystore ("Proxy:ProxyUrl").
    public string ProxyMode { get; set; } = "System";
    public string ProxyUrl { get; set; } = string.Empty;
    public string ProxyBypass { get; set; } = "localhost;127.0.0.1;::1";
    public string YtDlpBrowserCookies { get; set; } = string.Empty;
    public bool AutoFetchMetadata { get; set; } = true;
    public bool AutoPlayNext { get; set; } = true;
    public bool DownloadOnAdd { get; set; } = true;
    public bool ScrobbleToLastFm { get; set; } = true;
    public bool AutoCleanMetadata { get; set; } = true;
    public bool PreventDuplicateDownloads { get; set; } = true;
    public string AccentColor    { get; set; } = "Oxeye Daisy";
    public string TrackRowStyle  { get; set; } = "Comfortable";
    public string FontScale      { get; set; } = "Medium";
    public bool   CompactMode    { get; set; } = false;
    public string SidebarWidth   { get; set; } = "Normal";
    public string ProfileFrameStyle { get; set; } = "None";
    public string SelectedAIModel { get; set; } = "qwen2.5:7b";
    public bool   UseLocalAI      { get; set; } = true;
    public double Latitude        { get; set; } = 0.0;
    public double Longitude       { get; set; } = 0.0;
    public bool   AutoGenerateMoodPlaylist { get; set; } = false;
    public string MoodRefreshInterval      { get; set; } = "Never";
    public string AIConfidenceThreshold    { get; set; } = "70%";
    public string ExternalAIExportFormat { get; set; } = "txt";
    public float ScrobbleThreshold { get; set; } = 0.50f;
    public int SkipPenaltyWindowSeconds { get; set; } = 15;
    public int SkipPenaltyCap { get; set; } = 3;
    public int MaxConcurrentDownloads { get; set; } = 2;
    public string BatteryModel { get; set; } = "qwen2.5:3b";
    public string PerformanceModel { get; set; } = "qwen2.5:7b";
    public bool AutoPowerModelSwitch { get; set; } = false;
    public bool AIFeaturesEnabled { get; set; } = true;
    public bool FadeOnPauseEnabled { get; set; } = true;
    public int FadeOnPauseDurationMs { get; set; } = 300;
    public bool CrossfadeEnabled { get; set; } = false;
    public int CrossfadeDurationSeconds { get; set; } = 5;
    public bool EqualizerEnabled { get; set; } = false;
    public string EqualizerPreset { get; set; } = "Flat"; // an AudioSettings.Presets key, or "Custom"
    public float EqualizerPreamp { get; set; } = 0f;      // dB, -20..20
    public List<float> EqualizerBands { get; set; } = new(); // "Custom" bands in dB; empty = flat
    public string ReplayGainMode { get; set; } = "Track";  // Off | Track | Album; applies when the engine starts
    public float ReplayGainPreampDb { get; set; } = 0f;    // -6..6
    public bool MonoAudio { get; set; } = false;
    public string AudioOutputDevice { get; set; } = string.Empty; // empty = system default
    public bool UseAria2c { get; set; } = false;
    /// <summary>YouTube downloads: cut intros, outros and talking that are not music (SponsorBlock), needs FFmpeg.</summary>
    /// <summary>Pasting a long YouTube video that has chapters asks whether to split it into an album.</summary>
    public bool OfferMixSplit { get; set; } = true;
    /// <summary>Once a week, check that downloaded files are still there and unchanged.</summary>
    public bool WeeklyIntegrityCheck { get; set; } = true;
    public DateTime? LastIntegrityCheckUtc { get; set; }
    /// <summary>The yt-dlp version that was installed before the last update, kept so a broken update can be undone.</summary>
    public string? YtDlpRollbackVersion { get; set; }
    public bool SkipNonMusicParts { get; set; } = false;
    public bool VerboseLogging { get; set; } = false;
    public bool EnableYtDlp { get; set; } = true;
    public bool EnableOllama { get; set; } = true;
    public bool EnableOpenWeather { get; set; } = true;
    public bool EnableLastFm { get; set; } = true;
    public bool EnableSoundCloud { get; set; } = true;
    public List<PluginConfig> PluginConfigs { get; set; } = new();
    public List<string> NavOrder { get; set; } = new();
    public List<PinnedItemData> PinnedItems { get; set; } = new();
    public bool AutoSuggestPinEnabled { get; set; } = true;
    public int QueueAutoFillSize { get; set; } = 20;
    public bool QueueManualInsertAtBlockEnd { get; set; } = true;
    public bool KeepPlayingSimilar { get; set; }
    public bool LyricsLargeText { get; set; }
    public bool SidebarCollapsed { get; set; } = false;
    public string LastPage { get; set; } = "Library";
    public bool HasCompletedOnboarding { get; set; } = false;
    public bool SettingsSidebarCollapsed { get; set; } = false;
    public string Language { get; set; } = "en-US";
    public string ProfileBannerColor { get; set; } = "accent";
    public bool EnableTrackSharing { get; set; } = false;
    public List<PairedDevice> PairedDevices { get; set; } = new();
    public bool EnableAutoBackups { get; set; } = true;
    public int BackupRetentionCount { get; set; } = 3;
    public bool AutoResumeAudiobooks { get; set; } = true;
    public float AudiobookPlaybackRate { get; set; } = 1.0f;
    public string ThemeMode { get; set; } = "Light"; // "Dark", "Light", "TrueBlack", "System"
    public string LastSeenVersion { get; set; } = string.Empty;
    public bool AutoEffectsTier { get; set; } = true;
    public bool AutoHealRadioStreams { get; set; } = true;
    public string EffectsTier { get; set; } = "Standard"; // Parsed as EffectsTier enum at runtime
    public string ComposeMode { get; set; } = "lowlatency";
    public string WallpaperStyle { get; set; } = "None";
    public string WallpaperPath { get; set; } = string.Empty;
    public int WallpaperOpacity { get; set; } = 40;   // percent
    public int WallpaperBlur { get; set; } = 0;
    public string WallpaperFit { get; set; } = "Fill"; // Fill | Fit | Stretch
    public string WallpaperSceneId { get; set; } = "aurora";
    public string WallpaperBuiltInId { get; set; } = string.Empty;
    public string WallpaperRotation { get; set; } = "Off"; // Off | 1 | 5 | 15 | 60 (minutes) | Track
    public List<string> RecentWallpapers { get; set; } = new(); // W3: imported images, newest first, at most 8
    public bool AccentFollowsMusic { get; set; } = false; // W2: tint the accent from the playing cover; the saved accent is not changed
    public bool AutoSceneWeather { get; set; } = false; // W6: in Auto, rain/clear sky change the daytime scene (needs a weather provider)
    public List<string> UnlockedExclusiveWallpapers { get; set; } = new();
    public bool EnableExperimentalFeatures { get; set; } = false;
    public bool ForceAllFeatures { get; set; } = false;
    public bool SingleLetterShortcuts { get; set; } = true;
    public bool ListeningStreakEnabled { get; set; } = true;
    public bool ControllerEnabled { get; set; } = false;
    public DownloaderConsent? DownloaderConsent { get; set; }
    public bool? PackageManagerInstallConsent { get; set; }
    /// <summary>Cover inside audio files: 0 = as it comes, -1 = none, otherwise the widest it may be, in pixels.</summary>
    public int EmbeddedCoverSize { get; set; } = 0;
    public TagWriteMode TagWriteMode { get; set; } = TagWriteMode.DownloadsOnly;
    public string ImportMode { get; set; } = "Ask";
    public List<string> PinnedFolders { get; set; } = new();
    public string LastBrowsedPath { get; set; } = string.Empty;
}