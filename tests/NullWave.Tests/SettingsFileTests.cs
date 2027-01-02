using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class SettingsFileTests
{
    private static readonly PropertyInfo[] Settings = typeof(Preferences).GetProperties(BindingFlags.Public | BindingFlags.Instance);

    private static string File(string settings) => "{\"NullWaveSettings\": 1" + (settings.Length == 0 ? "" : ", " + settings) + "}";

    private static Preferences Load(string settings, Preferences? into = null)
    {
        into ??= new Preferences();
        SettingsFile.Apply(SettingsFile.Read(File(settings))!, into);
        return into;
    }

    [Fact]
    public void Every_setting_is_decided()
    {
        Assert.Empty(SettingsFile.Allowed.Keys.Intersect(SettingsFile.LeftOut));
        // A new setting must be put into one of the two lists: LeftOut when it names a place, person, device or song, or switches something on.
        Assert.Equal(Settings.Select(p => p.Name).Order(), SettingsFile.Allowed.Keys.Concat(SettingsFile.LeftOut).Order());
    }

    [Fact]
    public void Allowed_settings_survive_a_round_trip()
    {
        var bands = Enumerable.Range(0, 10).Select(i => i - 4.5f).ToList();
        var from = new Preferences
        {
            ThemeMode = "TrueBlack", AccentColor = "Teal", CrossfadeEnabled = true, CrossfadeDurationSeconds = 9, EqualizerPreset = "Custom",
            EqualizerBands = bands, SkipPenaltyCap = 10, WallpaperFocalX = 0.25, SidebarSectionOrder = ["unpinned", "filters", "sources", "folders"], AutoPlayNext = false,
        };
        var to = new Preferences();
        Assert.Equal(10, SettingsFile.Apply(SettingsFile.Read(SettingsFile.Write(from))!, to));
        Assert.Equal(SettingsFile.Write(from), SettingsFile.Write(to));
        Assert.Equal(bands, to.EqualizerBands);
        Assert.Equal(0, SettingsFile.Apply(SettingsFile.Read(SettingsFile.Write(from))!, to)); // the same file again changes nothing
    }

    [Fact]
    public void The_defaults_are_all_written_and_valid()
    {
        var values = SettingsFile.Read(SettingsFile.Write(new Preferences()))!;
        Assert.Equal(["WallpaperBuiltInId"], SettingsFile.Allowed.Keys.Except(values.Keys)); // empty until a painting is picked
    }

    [Fact]
    public void Nothing_personal_is_in_the_file()
    {
        var prefs = new Preferences { WallpaperStyle = "Custom", WallpaperSceneId = "SECRET" };
        foreach (var p in Settings.Where(p => SettingsFile.LeftOut.Contains(p.Name)))
        {
            if (p.PropertyType == typeof(string)) p.SetValue(prefs, "SECRET");
            else if (p.PropertyType == typeof(List<string>)) p.SetValue(prefs, new List<string> { "SECRET" });
        }
        prefs.PinnedItems.Add(JsonSerializer.Deserialize<PinnedItemData>("{}")!);
        prefs.SidebarItemOrder["SECRET"] = ["SECRET"];
        var text = SettingsFile.Write(prefs);
        Assert.DoesNotContain("SECRET", text);
        Assert.DoesNotContain("Custom", text); // the picture cannot travel, so the style does not either
        Assert.All(SettingsFile.LeftOut, name => Assert.DoesNotContain($"\"{name}\"", text));
    }

    [Fact]
    public void A_file_from_someone_else_changes_only_allowed_settings()
    {
        var mine = new Preferences { DownloadDirectory = "mine", WallpaperStyle = "Custom", WallpaperPath = "my.png" };
        Load("""
            "YtDlpBrowserCookies": "firefox", "DownloadDirectory": "C:\\evil", "InboxFolder": "C:\\evil", "EnableTrackSharing": true, "KeepDevicesReachable": true,
            "PluginConfigs": [{"Id": "x", "Enabled": true}], "ScrobbleToLastFm": true, "ProxyMode": "Custom", "ProxyUrl": "http://evil", "ForceAllFeatures": true,
            "SongHistoryEnabled": false, "StoreUpdateHints": true, "WallpaperStyle": "Custom", "WallpaperPath": "C:\\evil.png", "TagWriteMode": 2, "SystemNotifications": true, "CompactMode": true
            """, mine);
        Assert.True(mine.CompactMode);
        mine.CompactMode = false;
        Assert.Equal(JsonSerializer.Serialize(new Preferences { DownloadDirectory = "mine", WallpaperStyle = "Custom", WallpaperPath = "my.png" }), JsonSerializer.Serialize(mine));
    }

    [Fact]
    public void Values_out_of_range_are_limited_and_wrong_ones_skipped()
    {
        var p = Load("""
            "CrossfadeDurationSeconds": 999, "FadeOnPauseDurationMs": -5, "EqualizerPreamp": 1e30, "WallpaperOpacity": 1e999, "ThemeMode": "Pink", "AccentColor": 7,
            "SkipPenaltyCap": 4, "SkipPenaltyWindowSeconds": "30", "GaplessEnabled": "true", "MonoAudio": null, "EqualizerBands": [1, 2, 3], "ReplayGainPreampDb": "NaN",
            "SidebarSectionOrder": ["folders", "SECRET", "folders"], "FontScale": "large"
            """);
        Assert.Equal((12, 100, 8f), (p.CrossfadeDurationSeconds, p.FadeOnPauseDurationMs, p.EqualizerPreamp));
        Assert.Equal((40, "Light", "Christmas Rose", 3, 15), (p.WallpaperOpacity, p.ThemeMode, p.AccentColor, p.SkipPenaltyCap, p.SkipPenaltyWindowSeconds));
        Assert.False(p.GaplessEnabled || p.MonoAudio);
        Assert.Empty(p.EqualizerBands);
        Assert.Equal(0f, p.ReplayGainPreampDb);
        Assert.Equal(["folders"], p.SidebarSectionOrder);
        Assert.Equal("Large", p.FontScale);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("{\"NullWaveSettings\": 2, \"ThemeMode\": \"Dark\"}")]
    [InlineData("{\"NullWaveSettings\": \"1\"}")]
    [InlineData("{\"NullWaveSettings\": 1, \"EqualizerPreamp\": NaN}")]
    [InlineData("{\"NullWaveSettings\": 1, \"ThemeMode\": \"\\ud800\"}")]
    public void Another_file_is_refused(string text) => Assert.Null(SettingsFile.Read(text));

    [Fact]
    public void A_look_file_is_refused() => Assert.Null(SettingsFile.Read(LookFile.Export(new Preferences(), null)));

    [Fact]
    public void A_locked_painting_is_not_taken()
    {
        var locked = WallpaperBuiltIns.All.First(b => !WallpaperBuiltIns.IsUnlocked(b, [])).Id;
        var p = Load($"\"WallpaperStyle\": \"BuiltIn\", \"WallpaperBuiltInId\": \"{locked}\"");
        Assert.Equal(("None", ""), (p.WallpaperStyle, p.WallpaperBuiltInId));
        p = Load($"\"WallpaperStyle\": \"BuiltIn\", \"WallpaperBuiltInId\": \"{locked}\"", new Preferences { UnlockedExclusiveWallpapers = [locked] });
        Assert.Equal(("BuiltIn", locked), (p.WallpaperStyle, p.WallpaperBuiltInId));
    }

    [Fact]
    public void Undo_brings_back_the_own_picture_too()
    {
        var p = new Preferences { WallpaperStyle = "Custom", WallpaperPath = "my.png", EqualizerBands = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10] };
        var asItWas = JsonSerializer.Serialize(p);
        var before = SettingsFile.Take(p);
        Load("\"WallpaperStyle\": \"Scene\", \"EqualizerBands\": [], \"ThemeMode\": \"Dark\"", p);
        Assert.NotEqual(asItWas, JsonSerializer.Serialize(p));
        SettingsFile.Apply(before, p);
        Assert.Equal(asItWas, JsonSerializer.Serialize(p));
    }
}
