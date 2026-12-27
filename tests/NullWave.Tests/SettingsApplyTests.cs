using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.Plugins;
using NullWave.Services.Security;
using NullWave.Services.SmartSorting;
using NullWave.ViewModels;
using Xunit;

namespace NullWave.Tests;

/// <summary>Settings from a file or another device are applied while Settings is open.</summary>
public class SettingsApplyTests
{
    private static Task With(Action<SettingsViewModel> test) => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var dir = Directory.CreateTempSubdirectory("nw-settings-apply-").FullName;
        try
        {
            var keys = new KeyStoreService(Path.Combine(dir, "keys.enc"), new byte[32]);
            using var prefs = new PreferencesService(Path.Combine(dir, "prefs.json"));
            using var db = new DatabaseService(prefs);
            using var library = new LibraryService(db, null, prefs, startBackgroundWork: false);
            using var ai = new LocalAIService();
            using var settings = new SettingsViewModel(keys, new SecureDeleteService(keys), prefs, ai, new PluginManager(),
                new ProviderRegistry(prefs), new PluginHostFactory(prefs, keys, library));
            test(settings);
        }
        finally { Directory.Delete(dir, true); }
        return true;
    }, default);

    [Fact]
    public Task Equalizer_sliders_show_the_loaded_values() => With(settings =>
    {
        var shown = settings.EqualizerBands; // the Audio tab was opened
        var loaded = Enumerable.Range(0, shown.Count).Select(i => (float)(i - 4)).ToList();

        settings.UseSettings(new Dictionary<string, object?> { [nameof(Preferences.EqualizerPreset)] = "Custom", [nameof(Preferences.EqualizerBands)] = loaded });

        Assert.Equal(loaded, shown.Select(b => b.Value));
    });

    [Fact]
    public Task A_loaded_effects_level_is_applied_at_once() => With(settings =>
    {
        var raised = 0;
        settings.EffectsTierPreferencesChanged += () => raised++;

        settings.UseSettings(new Dictionary<string, object?> { [nameof(Preferences.AutoEffectsTier)] = false });

        Assert.Equal(1, raised);
    });
}
