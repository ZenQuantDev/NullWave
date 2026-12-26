using NullWave.Models;
using NullWave.Services.Plugins;
using Xunit;

namespace NullWave.Tests;

public class PluginEnabledStateTests
{
    [Fact]
    public void Absent_entry_defaults_to_enabled()
    {
        Assert.True(PluginEnabledState.Resolve(new Preferences(), "radiobrowser"));
    }

    [Fact]
    public void Persist_creates_entry_keyed_by_id()
    {
        var prefs = new Preferences();

        PluginEnabledState.Persist(prefs, "radiobrowser", false);

        Assert.Single(prefs.PluginConfigs);
        Assert.Equal("radiobrowser", prefs.PluginConfigs[0].Name);
        Assert.False(PluginEnabledState.Resolve(prefs, "radiobrowser"));
    }

    [Fact]
    public void Persist_updates_existing_entry_without_duplicating()
    {
        var prefs = new Preferences();
        PluginEnabledState.Persist(prefs, "radiobrowser", false);

        PluginEnabledState.Persist(prefs, "radiobrowser", true);

        Assert.Single(prefs.PluginConfigs);
        Assert.True(PluginEnabledState.Resolve(prefs, "radiobrowser"));
    }

    [Fact]
    public void Resolve_is_case_insensitive()
    {
        var prefs = new Preferences();
        PluginEnabledState.Persist(prefs, "RadioBrowser", false);

        Assert.False(PluginEnabledState.Resolve(prefs, "radiobrowser"));
    }

    [Fact]
    public void Disabled_choice_survives_a_preferences_round_trip()
    {
        var prefs = new Preferences();
        PluginEnabledState.Persist(prefs, "radiobrowser", false);

        var json = System.Text.Json.JsonSerializer.Serialize(prefs);
        var restored = System.Text.Json.JsonSerializer.Deserialize<Preferences>(json)!;

        Assert.False(PluginEnabledState.Resolve(restored, "radiobrowser"));
    }

    [Fact]
    public void Formerly_built_in_plugins_follow_their_old_switch_until_toggled()
    {
        var prefs = new Preferences { EnableLastFm = false, EnableOpenWeather = true, EnableOllama = false };

        Assert.False(PluginEnabledState.Resolve(prefs, "lastfm"));
        Assert.True(PluginEnabledState.Resolve(prefs, "openweather"));
        Assert.False(PluginEnabledState.Resolve(prefs, "ollama"));

        // A saved choice beats the old switch.
        PluginEnabledState.Persist(prefs, "lastfm", true);
        Assert.True(PluginEnabledState.Resolve(prefs, "lastfm"));
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("1.0", true)]
    [InlineData("1", true)]
    [InlineData("1.1", true)]
    [InlineData("1.2", true)]
    [InlineData("1.4", true)]
    [InlineData("1.5", false)] // built for a newer host: may use members this one lacks
    [InlineData("2.0", false)]
    [InlineData("0.9", false)]
    [InlineData("x", false)]
    public void Plugin_api_version_must_match_major_and_not_need_a_newer_minor(string? apiVersion, bool expected) =>
        Assert.Equal(expected, NullWave.Plugins.Contracts.ContractsInfo.IsCompatible(apiVersion));
}
