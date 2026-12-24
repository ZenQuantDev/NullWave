using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using NullWave.Services.Plugins;
using NullWave.Services.Plugins.Store;
using Xunit;

namespace NullWave.Tests;

public class StarterPluginsTests
{
    private static readonly HashSet<string> Nothing = new(StringComparer.OrdinalIgnoreCase);

    private static string[] Ticked(Preferences p, IReadOnlySet<string>? present = null, bool afterSetup = false, bool key = false) =>
        StarterPlugins.Offer(p, present ?? Nothing, afterSetup, key).Where(x => x.Ticked).Select(x => x.Plugin.Id).Order().ToArray();

    [Fact]
    public void The_list_has_every_own_plugin_with_its_name_and_kind()
    {
        Assert.Equal(PluginTrust.BuiltInIds.Where(PluginTrust.IsBuiltInStorePlugin).Order(), StarterPlugins.All.Select(p => p.Id).Order());

        var dir = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(dir, "NullWave.csproj"))) dir = Path.GetDirectoryName(dir)!;
        var manifests = Directory.GetDirectories(Path.Combine(dir, "plugins"), "NullWave.Plugins.*").Select(d => Path.Combine(d, "plugin.json")).Where(File.Exists)
            .Select(f => JsonSerializer.Deserialize<PluginManifest>(File.ReadAllText(f), PluginDiscovery.ManifestJsonOptions)!).ToDictionary(m => m.Id);
        foreach (var p in StarterPlugins.All)
        {
            Assert.Equal(manifests[p.Id].Name, p.Name);
            Assert.Equal(manifests[p.Id].Kinds[0], p.Kind);
        }
    }

    [Fact]
    public void A_new_user_gets_the_free_set_and_ollama() =>
        Assert.Equal(["deezer", "lrclib", "musicbrainz", "ollama", "openmeteo", "radiobrowser"], Ticked(new Preferences(), afterSetup: true));

    [Fact]
    public void After_the_update_only_what_was_on_is_ticked()
    {
        var prefs = new Preferences { AIFeaturesEnabled = false };
        PluginEnabledState.Persist(prefs, "listenbrainz", true);
        PluginEnabledState.Persist(prefs, "openmeteo", false);
        Assert.Equal(["listenbrainz", "musicbrainz", "radiobrowser"], Ticked(prefs));
        Assert.Contains(StarterPlugins.Offer(prefs, Nothing, false, false), x => x is { Plugin.Id: "lrclib", Ticked: false }); // offered, not chosen for them
    }

    [Fact]
    public void OpenWeather_is_offered_only_with_a_key()
    {
        Assert.DoesNotContain("openweather", Ticked(new Preferences()));
        Assert.Contains("openweather", Ticked(new Preferences(), key: true));
    }

    [Fact]
    public void Nothing_is_offered_when_nothing_in_use_is_missing()
    {
        var all = StarterPlugins.All.Select(p => p.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Empty(StarterPlugins.Offer(new Preferences(), all, true, true));
        all.Remove("lrclib"); // never switched on: no reason to ask after an update
        Assert.Empty(StarterPlugins.Offer(new Preferences(), all, false, true));
    }
}
