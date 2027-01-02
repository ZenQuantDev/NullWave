using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using NullWave.Helpers;
using NullWave.Helpers.Imaging;
using NullWave.Models;

namespace NullWave.Services;

/// <summary>Settings as a .nwsettings file for another PC or a friend. Only the settings in <see cref="Allowed"/> are written and read, so a file
/// from someone else cannot switch on the network, plugins or sharing, or move a folder.</summary>
public static class SettingsFile
{
    public const string Extension = ".nwsettings";
    public const long MaxFileBytes = 256 * 1024;
    private const string VersionKey = "NullWaveSettings";
    private const int Version = 1;

    /// <summary>Setting → its valid values: null = yes or no, (Min, Max) = a number, a list = one of these (for a list setting: any of these).</summary>
    public static readonly IReadOnlyDictionary<string, object?> Allowed = new Dictionary<string, object?>
    {
        // Look
        [nameof(Preferences.ThemeMode)] = new[] { "Dark", "Light", "TrueBlack", "System" },
        [nameof(Preferences.AccentColor)] = new[] { ThemeService.CodenameAccent }.Concat(ThemeService.BaseAccents).Concat(ThemeService.DuotoneAccents).Select(a => a.Name).ToArray(),
        [nameof(Preferences.LogoLook)] = new[] { LogoPalette.Graphite, LogoPalette.White },
        [nameof(Preferences.TrackRowStyle)] = new[] { "Comfortable", "Compact", "Cozy" },
        [nameof(Preferences.FontScale)] = new[] { "Small", "Medium", "Large" },
        [nameof(Preferences.CompactMode)] = null,
        [nameof(Preferences.ProfileFrameStyle)] = new[] { "None", "Ring", "Glow" },
        [nameof(Preferences.MotionMode)] = new[] { "system", "reduced", "normal", "relaxed" },
        [nameof(Preferences.AutoEffectsTier)] = null,
        [nameof(Preferences.EffectsTier)] = Enum.GetNames<EffectsTier>(),
        [nameof(Preferences.WallpaperStyle)] = new[] { "None", "AccentGlow", "Scene", "BuiltIn", "NowPlaying", "Auto" }, // not Custom: the picture is not in the file
        [nameof(Preferences.WallpaperSceneId)] = WallpaperScenes.All.Select(s => s.Id).ToArray(),
        [nameof(Preferences.WallpaperBuiltInId)] = WallpaperBuiltIns.All.Select(b => b.Id).ToArray(),
        [nameof(Preferences.WallpaperOpacity)] = (0d, 100d),
        [nameof(Preferences.WallpaperBlur)] = (0d, 50d),
        [nameof(Preferences.WallpaperFit)] = new[] { "Fill", "Fit", "Stretch" },
        [nameof(Preferences.WallpaperFocalX)] = (0d, 1d),
        [nameof(Preferences.WallpaperFocalY)] = (0d, 1d),
        [nameof(Preferences.WallpaperRotation)] = new[] { WallpaperRotation.Off, "1", "5", "15", "60", WallpaperRotation.Track },
        [nameof(Preferences.SceneMotion)] = null,
        [nameof(Preferences.SceneReactive)] = null,
        [nameof(Preferences.WallpaperPlaylistArt)] = null,
        [nameof(Preferences.AccentFollowsMusic)] = null,
        [nameof(Preferences.LyricsLargeText)] = null,
        // Sound (the ranges of the sliders)
        [nameof(Preferences.FadeOnPauseEnabled)] = null,
        [nameof(Preferences.FadeOnPauseDurationMs)] = (100d, 2000d),
        [nameof(Preferences.CrossfadeEnabled)] = null,
        [nameof(Preferences.CrossfadeDurationSeconds)] = (1d, 12d),
        [nameof(Preferences.GaplessEnabled)] = null,
        [nameof(Preferences.EqualizerEnabled)] = null,
        [nameof(Preferences.EqualizerPreset)] = AudioSettings.Presets.Keys.Append("Custom").ToArray(),
        [nameof(Preferences.EqualizerPreamp)] = (-12d, (double)AudioSettings.MaxPreampDb),
        [nameof(Preferences.EqualizerBands)] = (-12d, 12d),
        [nameof(Preferences.ReplayGainMode)] = AudioSettings.ReplayGainModes,
        [nameof(Preferences.ReplayGainPreampDb)] = (-6d, 6d),
        [nameof(Preferences.MonoAudio)] = null,
        [nameof(Preferences.LoudnessLeveling)] = null,
        // Playback and queue
        [nameof(Preferences.AutoPlayNext)] = null,
        [nameof(Preferences.KeepAwakeWhilePlaying)] = null,
        [nameof(Preferences.KeepPlayingSimilar)] = null,
        [nameof(Preferences.PreferFileLyrics)] = null,
        [nameof(Preferences.SaveLyricsFiles)] = null,
        [nameof(Preferences.AutoResumeAudiobooks)] = null,
        [nameof(Preferences.AudiobookPlaybackRate)] = (0.5d, 3d),
        [nameof(Preferences.SkipPenaltyWindowSeconds)] = new[] { "5", "10", "15", "20", "30" },
        [nameof(Preferences.SkipPenaltyCap)] = new[] { "2", "3", "5", "10" },
        [nameof(Preferences.QueueAutoFillSize)] = (0d, 100d),
        [nameof(Preferences.QueueManualInsertAtBlockEnd)] = null,
        // Sidebar and messages
        [nameof(Preferences.SidebarWidth)] = new[] { "Narrow", "Normal", "Wide" },
        [nameof(Preferences.SidebarCollapsed)] = null,
        [nameof(Preferences.ShowSidebarFilters)] = null,
        [nameof(Preferences.ShowSidebarSources)] = null,
        [nameof(Preferences.ShowSidebarFolders)] = null,
        [nameof(Preferences.ShowSidebarUnpinned)] = null,
        [nameof(Preferences.SidebarSectionOrder)] = SidebarSections.DefaultOrder.ToArray(),
        [nameof(Preferences.SidebarCollapsedSections)] = SidebarSections.DefaultOrder.ToArray(),
        [nameof(Preferences.AutoSuggestPinEnabled)] = null,
        [nameof(Preferences.ShowInfoToasts)] = null,
        [nameof(Preferences.ShowSuccessToasts)] = null,
        [nameof(Preferences.ShowWarningToasts)] = null,
        [nameof(Preferences.SeasonalGreetingEnabled)] = null,
    };

    /// <summary>Never written and never read: names a place, person, device or song, switches something on that uses the network, records or shares,
    /// changes downloads or music files, or is a note NullWave keeps for itself.</summary>
    public static readonly IReadOnlySet<string> LeftOut = new HashSet<string>
    {
        // Folders, places, people, devices, songs
        nameof(Preferences.DownloadDirectory), nameof(Preferences.InboxFolder), nameof(Preferences.PhoneExportFolder), nameof(Preferences.PhoneFolderAuto), nameof(Preferences.PhoneFolderPath), nameof(Preferences.PhoneFolderMode), nameof(Preferences.PhoneFolderChosen), nameof(Preferences.PhoneFolderAlbums), nameof(Preferences.LastBrowsedPath), nameof(Preferences.PinnedFolders),
        nameof(Preferences.WallpaperPath), nameof(Preferences.WallpaperSlideshowFolder), nameof(Preferences.RecentWallpapers), nameof(Preferences.Latitude), nameof(Preferences.Longitude),
        nameof(Preferences.LocationName), nameof(Preferences.AudioOutputDevice), nameof(Preferences.PairedDevices), nameof(Preferences.SavedSearches), nameof(Preferences.PinnedItems), nameof(Preferences.ShownHints),
        nameof(Preferences.NavOrder), nameof(Preferences.SidebarItemOrder), nameof(Preferences.ProfileBannerColor), nameof(Preferences.Language),
        // Network, plugins, AI, sharing, recording
        nameof(Preferences.YtDlpProxy), nameof(Preferences.YtDlpGeoProxy), nameof(Preferences.ProxyMode), nameof(Preferences.ProxyUrl), nameof(Preferences.ProxyBypass), nameof(Preferences.YtDlpBrowserCookies),
        nameof(Preferences.AutoFetchMetadata), nameof(Preferences.ScrobbleToLastFm), nameof(Preferences.ScrobbleThreshold), nameof(Preferences.EnableYtDlp), nameof(Preferences.EnableOllama),
        nameof(Preferences.EnableOpenWeather), nameof(Preferences.EnableLastFm), nameof(Preferences.PluginConfigs), nameof(Preferences.StoreUpdateHints), nameof(Preferences.UpdateSchedule),
        nameof(Preferences.IncludePreReleases), nameof(Preferences.AutoSceneWeather), nameof(Preferences.AutoHealRadioStreams), nameof(Preferences.EnableTrackSharing), nameof(Preferences.KeepDevicesReachable),
        nameof(Preferences.SelectedAIModel), nameof(Preferences.UseLocalAI), nameof(Preferences.BatteryModel), nameof(Preferences.AutoPowerModelSwitch), nameof(Preferences.AIFeaturesEnabled),
        nameof(Preferences.AutoGenerateMoodPlaylist), nameof(Preferences.ExternalAIExportFormat), nameof(Preferences.ListeningStreakEnabled), nameof(Preferences.SongHistoryEnabled), nameof(Preferences.GameMusic), nameof(Preferences.DuckForVoice), nameof(Preferences.DuckApps),
        nameof(Preferences.StreakReminder), nameof(Preferences.OfferCopiedText), nameof(Preferences.SystemNotifications), nameof(Preferences.VerboseLogging), nameof(Preferences.DownloaderConsent), nameof(Preferences.PackageManagerInstallConsent),
        // Downloads, music files, backups
        nameof(Preferences.AudioQuality), nameof(Preferences.AudioFormat), nameof(Preferences.DownloadOnAdd), nameof(Preferences.AutoCleanMetadata), nameof(Preferences.PreventDuplicateDownloads),
        nameof(Preferences.MaxConcurrentDownloads), nameof(Preferences.MaxDownloadsPerSite), nameof(Preferences.UseAria2c), nameof(Preferences.OfferMixSplit), nameof(Preferences.SkipNonMusicParts),
        nameof(Preferences.SortDownloadsByArtist), nameof(Preferences.ThumbnailFormat), nameof(Preferences.ThumbnailMaxSide), nameof(Preferences.EmbeddedCoverSize), nameof(Preferences.TagWriteMode),
        nameof(Preferences.ImportMode), nameof(Preferences.WeeklyIntegrityCheck), nameof(Preferences.EnableAutoBackups), nameof(Preferences.BackupRetentionCount),
        // This PC and NullWave's own notes
        nameof(Preferences.Version), nameof(Preferences.LastIntegrityCheckUtc), nameof(Preferences.YtDlpRollbackVersion), nameof(Preferences.AnnouncedBadges), nameof(Preferences.AnnouncedBadgesSeeded),
        nameof(Preferences.HiddenBadges), nameof(Preferences.LastStoreCheckUtc), nameof(Preferences.StarterPluginsAsked), nameof(Preferences.StarterPluginsForNewUser), nameof(Preferences.SeasonalGreetingShown),
        nameof(Preferences.LastPage), nameof(Preferences.HasCompletedOnboarding), nameof(Preferences.SetupListOpen), nameof(Preferences.SettingsSidebarCollapsed), nameof(Preferences.LastUpdateCheckUtc),
        nameof(Preferences.LastSeenVersion), nameof(Preferences.UnlockedExclusiveWallpapers), nameof(Preferences.EnableExperimentalFeatures), nameof(Preferences.ForceAllFeatures),
        nameof(Preferences.SingleLetterShortcuts), nameof(Preferences.StreakReminderLastDay), nameof(Preferences.ControllerEnabled), nameof(Preferences.CloseToTray),
        nameof(Preferences.TaskbarPlayer), nameof(Preferences.TaskbarPlayerAt), nameof(Preferences.TaskbarPlayerHidePaused),
        nameof(Preferences.TaskbarPlayerCoverColour), nameof(Preferences.TaskbarPlayerCover), nameof(Preferences.TaskbarPlayerButtons), nameof(Preferences.TaskbarPlayerLine),
        nameof(Preferences.TaskbarPlayerBack), nameof(Preferences.TaskbarPlayerWidth), nameof(Preferences.TaskbarPlayerArtist), nameof(Preferences.TaskbarPlayerScroll),
        nameof(Preferences.TaskbarPlayerHover), nameof(Preferences.TaskbarPlayerLyrics), nameof(Preferences.TaskbarPlayerScreen),
        nameof(Preferences.DesktopCard), nameof(Preferences.DesktopCardX), nameof(Preferences.DesktopCardY), nameof(Preferences.DesktopCardSize), nameof(Preferences.DesktopCardSeeThrough), nameof(Preferences.DesktopCardLocked),
        nameof(Preferences.TaskbarPlayerMotion), nameof(Preferences.SongWindow), nameof(Preferences.SongWindowSeconds),
    };

    private static readonly IReadOnlyDictionary<string, PropertyInfo> Settings = Allowed.Keys.ToDictionary(name => name, name => typeof(Preferences).GetProperty(name)!);

    /// <summary>The allowed settings as they are now, for Undo: unlike the file it also remembers that the own picture was the wallpaper.</summary>
    public static IReadOnlyDictionary<string, object?> Take(Preferences prefs) =>
        Settings.ToDictionary(s => s.Key, s => s.Value.GetValue(prefs) switch { List<string> l => l.ToList(), List<float> l => l.ToList(), var value => value });

    /// <summary>The file text. A value the file may not hold (the own picture, a scene from a plugin) is left out.</summary>
    public static string Write(Preferences prefs)
    {
        var values = new Dictionary<string, object?> { [VersionKey] = Version };
        foreach (var (name, value) in Take(prefs))
            if (Allowed[name] is not string[] valid || value is List<string> || valid.Contains(Convert.ToString(value, CultureInfo.InvariantCulture), StringComparer.OrdinalIgnoreCase))
                values[name] = value is List<string> list ? list.Where(((string[])Allowed[name]!).Contains).ToList() : value;
        return JsonSerializer.Serialize(values, JsonText.Indented);
    }

    /// <summary>The valid settings in the text. Null when it is not a settings file or is from a newer version.</summary>
    public static IReadOnlyDictionary<string, object?>? Read(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(VersionKey, out var v) || v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out var version) || version is < 1 or > Version) return null;
            var values = new Dictionary<string, object?>();
            foreach (var (name, rule) in Allowed)
                if (root.TryGetProperty(name, out var el) && Valid(el, Settings[name].PropertyType, rule) is { } value) values[name] = value;
            return values;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException) { return null; } // the second: a text with half a character (\ud800)
    }

    /// <summary>The value in the type of the setting, numbers limited to their range; null when it is not valid.</summary>
    private static object? Valid(JsonElement el, Type type, object? rule)
    {
        switch (rule)
        {
            case null:
                return el.ValueKind switch { JsonValueKind.True => true, JsonValueKind.False => false, _ => null };
            case string[] valid when type == typeof(List<string>):
                return el.ValueKind == JsonValueKind.Array ? el.EnumerateArray().Select(e => OneOf(e, valid)).OfType<string>().Distinct().ToList() : null;
            case string[] valid when type == typeof(int):
                return el.ValueKind == JsonValueKind.Number && OneOf(el.GetRawText(), valid) is { } number ? int.Parse(number, CultureInfo.InvariantCulture) : null;
            case string[] valid:
                return OneOf(el, valid);
            case (double min, double max) when type == typeof(List<float>):
                if (el.ValueKind != JsonValueKind.Array || el.GetArrayLength() is not (0 or 10)) return null;
                var bands = el.EnumerateArray().Select(e => Number(e, min, max)).ToList();
                return bands.Contains(null) ? null : bands.Select(b => (float)b!.Value).ToList();
            case (double min, double max):
                return Number(el, min, max) is { } n ? Convert.ChangeType(type == typeof(int) ? Math.Round(n) : n, type, CultureInfo.InvariantCulture) : null;
            default:
                return null;
        }
    }

    private static string? OneOf(JsonElement el, string[] valid) => el.ValueKind == JsonValueKind.String ? OneOf(el.GetString()!, valid) : null;
    private static string? OneOf(string text, string[] valid) => valid.FirstOrDefault(v => string.Equals(v, text, StringComparison.OrdinalIgnoreCase));
    private static double? Number(JsonElement el, double min, double max) =>
        el.ValueKind == JsonValueKind.Number && el.TryGetDouble(out var n) && double.IsFinite(n) ? Math.Clamp(n, min, max) : null;

    /// <summary>Sets the values and returns how many settings really changed. A painting that is locked on this PC is skipped.</summary>
    public static int Apply(IReadOnlyDictionary<string, object?> values, Preferences into)
    {
        var changed = 0;
        bool Unlocked(string? id) => WallpaperBuiltIns.Find(id) is { } painting && WallpaperBuiltIns.IsUnlocked(painting, into.UnlockedExclusiveWallpapers);
        var painting = values.GetValueOrDefault(nameof(Preferences.WallpaperBuiltInId)) as string;
        foreach (var (name, value) in values)
        {
            if (name == nameof(Preferences.WallpaperBuiltInId) && !string.IsNullOrEmpty(painting) && !Unlocked(painting)) continue;
            if (name == nameof(Preferences.WallpaperStyle) && value is "BuiltIn" && !Unlocked(painting ?? into.WallpaperBuiltInId)) continue;
            var setting = Settings[name];
            if (JsonSerializer.Serialize(setting.GetValue(into)) == JsonSerializer.Serialize(value)) continue;
            setting.SetValue(into, value);
            changed++;
        }
        return changed;
    }
}
