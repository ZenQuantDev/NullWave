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
    /// <summary>Stops the PC from going to sleep while a song plays.</summary>
    public bool KeepAwakeWhilePlaying { get; set; } = false;
    public bool DownloadOnAdd { get; set; } = true;
    public bool ScrobbleToLastFm { get; set; } = false;
    public bool AutoCleanMetadata { get; set; } = true;
    public bool PreventDuplicateDownloads { get; set; } = true;
    public string AccentColor    { get; set; } = "Christmas Rose";
    /// <summary>Colour of the NullWave logo: Graphite (default) or White. A paired accent overrides it.</summary>
    public string LogoLook       { get; set; } = "Graphite";
    public string TrackRowStyle  { get; set; } = "Comfortable";
    public string FontScale      { get; set; } = "Medium";
    public bool   CompactMode    { get; set; } = false;
    public string SidebarWidth   { get; set; } = "Normal";
    public string ProfileFrameStyle { get; set; } = "None";
    public string SelectedAIModel { get; set; } = "qwen3.5:4b";
    public bool   UseLocalAI      { get; set; } = true;
    public double Latitude        { get; set; } = 0.0;
    public double Longitude       { get; set; } = 0.0;
    public string LocationName    { get; set; } = string.Empty; // the city the coordinates belong to
    public bool   AutoGenerateMoodPlaylist { get; set; } = false;
    public string ExternalAIExportFormat { get; set; } = "txt";
    public float ScrobbleThreshold { get; set; } = 0.50f;
    public int SkipPenaltyWindowSeconds { get; set; } = 15;
    public int SkipPenaltyCap { get; set; } = 3;
    public int MaxConcurrentDownloads { get; set; } = 2;
    public int MaxDownloadsPerSite { get; set; } = 5;   // 5 = no limit beyond MaxConcurrentDownloads
    public string BatteryModel { get; set; } = "qwen3.5:2b";
    public bool AutoPowerModelSwitch { get; set; } = false;
    public bool AIFeaturesEnabled { get; set; } = true;
    public bool FadeOnPauseEnabled { get; set; } = true;
    public int FadeOnPauseDurationMs { get; set; } = 300;
    public bool CrossfadeEnabled { get; set; } = false;
    public int CrossfadeDurationSeconds { get; set; } = 5;
    /// <summary>Starts the next song a split second early so albums play without a gap. Ignored while crossfade is on.</summary>
    public bool GaplessEnabled { get; set; } = false;
    public bool EqualizerEnabled { get; set; } = false;
    public string EqualizerPreset { get; set; } = "Flat"; // an AudioSettings.Presets key, or "Custom"
    public float EqualizerPreamp { get; set; } = 0f;      // dB, -20..20
    public List<float> EqualizerBands { get; set; } = new(); // "Custom" bands in dB; empty = flat
    public string ReplayGainMode { get; set; } = "Track";  // Off | Track | Album; applies when the engine starts
    public float ReplayGainPreampDb { get; set; } = 0f;    // -6..6
    public bool MonoAudio { get; set; } = false;
    public bool LoudnessLeveling { get; set; } = false;   // lowers loud tracks using a one-time scan (loudness.json)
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
    /// <summary>New downloads move into a folder named after the artist once the download queue is empty.</summary>
    public bool SortDownloadsByArtist { get; set; } = false;
    /// <summary>Saved covers: "original" (as downloaded), "jpeg" or "webp".</summary>
    public string ThumbnailFormat { get; set; } = "original";
    /// <summary>Longest side of a saved cover in pixels; 0 keeps the downloaded size.</summary>
    public int ThumbnailMaxSide { get; set; } = 0;
    public bool VerboseLogging { get; set; } = false;
    public bool EnableYtDlp { get; set; } = true;
    public bool EnableOllama { get; set; } = true;
    public bool EnableOpenWeather { get; set; } = true;
    public bool EnableLastFm { get; set; } = false;   // off on a fresh install: Last.fm API keys need a Pro account since 2026-12-01
    public List<PluginConfig> PluginConfigs { get; set; } = new();
    public List<string> NavOrder { get; set; } = new();
    public List<string> SavedSearches { get; set; } = new();   // search-box menu, newest first, at most 20
    public List<string> ShownHints { get; set; } = new();   // tips already shown once
    public List<string> AnnouncedBadges { get; set; } = new();   // earned badges already shown in a toast
    public bool AnnouncedBadgesSeeded { get; set; }               // first run records the badges already earned without a toast
    public List<string> HiddenBadges { get; set; } = new();       // Easter-egg badges unlocked on this PC (local, unsigned)
    public bool StoreUpdateHints { get; set; }                    // off by default: ask the plugin store for updates once a day
    public DateTime? LastStoreCheckUtc { get; set; }
    public bool StarterPluginsAsked { get; set; }                 // NullWave's own plugins from the store were offered and answered
    public bool StarterPluginsForNewUser { get; set; }            // that offer came after the setup; the next start asks in the same words
    public bool SeasonalGreetingEnabled { get; set; } = true;   // the Christmas and New Year toast; off = never shown
    public string SeasonalGreetingShown { get; set; } = "";       // id of the last Christmas or New Year greeting toast, so each shows once
    public List<PinnedItemData> PinnedItems { get; set; } = new();
    public bool AutoSuggestPinEnabled { get; set; } = true;
    public bool ShowSidebarFilters { get; set; } = true;
    public bool ShowSidebarSources { get; set; } = true;
    public bool ShowSidebarFolders { get; set; } = true;
    public bool ShowSidebarUnpinned { get; set; } = true;
    /// <summary>Order of the sidebar sections (ids from SidebarSections); empty = the default order.</summary>
    public List<string> SidebarSectionOrder { get; set; } = new();
    /// <summary>Order of the rows inside a sidebar box: the box id to the row keys (ViewModels/Shell/SidebarRows.cs); a missing box = the default order.</summary>
    public Dictionary<string, List<string>> SidebarItemOrder { get; set; } = new();
    /// <summary>Sections the user folded up (filters, sources).</summary>
    public List<string> SidebarCollapsedSections { get; set; } = new();
    /// <summary>Animation speed: "system" (follow the OS, the default), "reduced" (none), "normal" or "relaxed" (longer).</summary>
    public string MotionMode { get; set; } = "system";
    // Notification kinds shown as toasts; errors always show.
    public bool ShowInfoToasts { get; set; } = true;
    public bool ShowSuccessToasts { get; set; } = true;
    public bool ShowWarningToasts { get; set; } = true;
    /// <summary>Finished work and errors also as messages of the operating system, when NullWave is not in front.</summary>
    public bool SystemNotifications { get; set; }
    public int QueueAutoFillSize { get; set; } = 20;
    public bool QueueManualInsertAtBlockEnd { get; set; } = true;
    public bool KeepPlayingSimilar { get; set; }
    public bool LyricsLargeText { get; set; }
    /// <summary>Lyrics stored in the song file win over online ones.</summary>
    public bool PreferFileLyrics { get; set; } = true;
    /// <summary>Timed lyrics are written as a .lrc file beside the song when they are shown.</summary>
    public bool SaveLyricsFiles { get; set; }
    public bool SidebarCollapsed { get; set; } = false;
    public string LastPage { get; set; } = "Library";
    public bool HasCompletedOnboarding { get; set; } = false;
    /// <summary>The "Finish setting up" card may show; set when setup ends, cleared when the card is closed or everything is solved.</summary>
    public bool SetupListOpen { get; set; }
    public bool SettingsSidebarCollapsed { get; set; } = false;
    /// <summary>Language code; empty until the user (or onboarding, from the OS language) picks one. Empty shows English.</summary>
    public string Language { get; set; } = "";
    public string ProfileBannerColor { get; set; } = "accent";
    public bool EnableTrackSharing { get; set; } = false;
    public List<PairedDevice> PairedDevices { get; set; } = new();
    /// <summary>Paired devices can connect while NullWave runs. Off: only while the Sharing page allows pairing.</summary>
    public bool KeepDevicesReachable { get; set; }
    public bool EnableAutoBackups { get; set; } = true;
    /// <summary>When NullWave looks for a new version by itself: Never (default), Startup, Daily or Weekly.</summary>
    public string UpdateSchedule { get; set; } = "Never";
    public bool? IncludePreReleases { get; set; }                // offer test versions; null = only when a test version is installed
    /// <summary>When the last update check (manual or scheduled) succeeded.</summary>
    public DateTime? LastUpdateCheckUtc { get; set; }
    public int BackupRetentionCount { get; set; } = 3;
    public bool AutoResumeAudiobooks { get; set; } = true;
    public float AudiobookPlaybackRate { get; set; } = 1.0f;
    public string ThemeMode { get; set; } = "Light"; // "Dark", "Light", "TrueBlack", "System"
    public string LastSeenVersion { get; set; } = string.Empty;
    public bool AutoEffectsTier { get; set; } = true;
    public bool AutoHealRadioStreams { get; set; } = true;
    public string EffectsTier { get; set; } = "Standard"; // Parsed as EffectsTier enum at runtime
    public string WallpaperStyle { get; set; } = "None";
    public string WallpaperPath { get; set; } = string.Empty;
    public int WallpaperOpacity { get; set; } = 40;   // percent
    public int WallpaperBlur { get; set; } = 0;
    public string WallpaperFit { get; set; } = "Fill"; // Fill | Fit | Stretch
    public double WallpaperFocalX { get; set; } = 0.5; // W10: 0 to 1, used with Fill; 0.5 = centred
    public double WallpaperFocalY { get; set; } = 0.5;
    public string WallpaperSceneId { get; set; } = "aurora";
    public string WallpaperBuiltInId { get; set; } = string.Empty;
    public string WallpaperRotation { get; set; } = "Off"; // Off | 1 | 5 | 15 | 60 (minutes) | Track
    public string WallpaperSlideshowFolder { get; set; } = string.Empty; // W11: with the Custom style, rotation walks through this folder instead of one image
    public List<string> RecentWallpapers { get; set; } = new(); // W3: imported images, newest first, at most 8
    public bool SceneMotion { get; set; } = false;   // W12: slow drift on data scenes (Full effects only)
    public bool SceneReactive { get; set; } = false; // W13: data scenes follow the music level (Full effects only)
    public bool WallpaperPlaylistArt { get; set; } = false; // W14: an open playlist shows its own cover as the wallpaper (off by default)
    public bool AccentFollowsMusic { get; set; } = false; // W2: tint the accent from the playing cover; the saved accent is not changed
    public bool AutoSceneWeather { get; set; } = false; // W6: in Auto, rain/clear sky change the daytime scene (needs a weather provider)
    public List<string> UnlockedExclusiveWallpapers { get; set; } = new();
    public bool EnableExperimentalFeatures { get; set; } = false;
    public bool ForceAllFeatures { get; set; } = false;
    public bool SingleLetterShortcuts { get; set; } = true;
    public bool ListeningStreakEnabled { get; set; } = true;
    public bool SongHistoryEnabled { get; set; } = true;       // one row per counted play, only in the library database on this PC
    public bool StreakReminder { get; set; } = false;       // opt-in: one in-app message on an evening when the streak is at risk
    public string StreakReminderLastDay { get; set; } = "";   // streak day (yyyy-MM-dd) already reminded
    public bool ControllerEnabled { get; set; } = false;
    public string PhoneExportFolder { get; set; } = "";     // where "Send to phone" copied last
    public bool DuckForVoice { get; set; }                  // quieter music while one of DuckApps makes sound (Windows)
    public List<string> DuckApps { get; set; } = new();     // exe names without path and ending: "discord"
    public bool GameMusic { get; set; }                     // looks which Steam game runs and learns what is played with it
    public bool PhoneFolderAuto { get; set; }               // that folder follows the library by itself
    public string PhoneFolderPath { get; set; } = "";       // the folder that does; "Send to phone" may copy elsewhere in between
    public string PhoneFolderMode { get; set; } = "all";    // all, artists or playlists
    public List<string> PhoneFolderChosen { get; set; } = new(); // artist keys or playlist ids
    public bool PhoneFolderAlbums { get; set; }
    public bool CloseToTray { get; set; } = false;          // closing the window hides it next to the clock
    public bool TaskbarPlayer { get; set; }                 // song and buttons in the Windows taskbar
    public double TaskbarPlayerAt { get; set; }             // 0 = left end, 1 = beside the clock, or where it was dragged
    public bool TaskbarPlayerHidePaused { get; set; }
    public string TaskbarPlayerCover { get; set; } = "square"; // square, round, record (turns) or none
    public string TaskbarPlayerButtons { get; set; } = "all"; // all, favorite (and all), play or none
    public string TaskbarPlayerLine { get; set; } = "wave"; // wave, plain or none
    public string TaskbarPlayerBack { get; set; } = "none"; // none, card or cover (its colour)
    public int TaskbarPlayerWidth { get; set; } = 300;
    public bool TaskbarPlayerArtist { get; set; } = true;
    public bool TaskbarPlayerScroll { get; set; } = true;   // long titles
    public string TaskbarPlayerMotion { get; set; } = "normal"; // normal, slow or off
    public bool TaskbarPlayerHover { get; set; }            // its buttons only under the mouse
    public bool TaskbarPlayerLyrics { get; set; }           // the sung line in place of the artist; asks the lyrics sources for every song
    public string TaskbarPlayerScreen { get; set; } = "main"; // main, second, third or fourth
    public bool DesktopCard { get; set; }                   // the song on the Windows desktop, behind all windows
    public double? DesktopCardX { get; set; }               // real pixels, upper left corner; null = not dragged yet
    public double? DesktopCardY { get; set; }
    public string DesktopCardSize { get; set; } = "normal"; // small, normal or large
    public string DesktopCardBack { get; set; } = "solid";  // solid, glass (see-through), cover (its colour) or none
    public bool DesktopCardLocked { get; set; }
    public bool SongWindow { get; set; }                    // small window above the taskbar when the song changes
    public int SongWindowSeconds { get; set; } = 5;
    public string TaskbarPlayerColour { get; set; } = "cover"; // of the line: cover, nullwave, windows or plain
    public bool OfferCopiedText { get; set; } = true;       // look at the clipboard for a link or profile code to offer
    public DownloaderConsent? DownloaderConsent { get; set; }
    public bool? PackageManagerInstallConsent { get; set; }
    /// <summary>Cover inside audio files: 0 = as it comes, -1 = none, otherwise the widest it may be, in pixels.</summary>
    public int EmbeddedCoverSize { get; set; } = 0;
    public TagWriteMode TagWriteMode { get; set; } = TagWriteMode.DownloadsOnly;
    public string ImportMode { get; set; } = "Ask";
    public List<string> PinnedFolders { get; set; } = new();
    public string LastBrowsedPath { get; set; } = string.Empty;
}