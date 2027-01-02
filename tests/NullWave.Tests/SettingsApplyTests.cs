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

    [Fact] // the switch is the quick way, a drag the exact one
    public Task The_side_switch_keeps_a_dragged_taskbar_player_where_it_is() => With(settings =>
    {
        settings.TaskbarPlayerAt = 0.7;
        Assert.True(settings.TaskbarPlayerRight);
        settings.TaskbarPlayerRight = true;
        Assert.Equal(0.7, settings.TaskbarPlayerAt);
        settings.TaskbarPlayerRight = false;
        Assert.Equal(0, settings.TaskbarPlayerAt);
    });

    [Fact]
    public Task The_choices_of_the_taskbar_player_are_kept_and_stay_in_their_limits() => With(settings =>
    {
        Assert.Equal((0, 0, 0, 0, 300), (settings.TaskbarPlayerCover, settings.TaskbarPlayerButtons, settings.TaskbarPlayerLine, settings.TaskbarPlayerBack, settings.TaskbarPlayerWidth));
        settings.TaskbarPlayerButtons = 2;
        settings.TaskbarPlayerButtons = -1; // a list that is being filled says this
        Assert.Equal(2, settings.TaskbarPlayerButtons);
        Assert.Equal("play", settings.TaskbarLooks.Buttons);
        settings.TaskbarPlayerWidth = 9000;
        Assert.Equal(480, settings.TaskbarPlayerWidth);
        Assert.Equal((false, "main"), (settings.TaskbarLooks.Hover, settings.TaskbarLooks.Screen));
        (settings.TaskbarPlayerHover, settings.TaskbarPlayerScreen) = (true, 1);
        Assert.Equal((true, "second"), (settings.TaskbarLooks.Hover, settings.TaskbarLooks.Screen));
        settings.TaskbarPlayerScreen = 3;
        Assert.Equal("fourth", settings.TaskbarLooks.Screen);
        Assert.True(settings.HasThirdScreen && settings.HasFourthScreen); // chosen with that screen plugged in: the box still says so without it
    });

    [Fact]
    public Task The_card_on_the_desktop_is_off_at_first_and_keeps_its_place() => With(settings =>
    {
        Assert.Null(settings.TaskbarCard);
        settings.DesktopCard = true;
        Assert.Equal(new TaskbarCard(null, null, "normal", "solid", false), settings.TaskbarCard); // no place yet: the small program chooses one
        settings.PlaceDesktopCard(-1500.5, 40);
        (settings.DesktopCardSize, settings.DesktopCardBack, settings.DesktopCardLocked) = (2, 3, true);
        Assert.Equal(new TaskbarCard(-1500.5, 40, "large", "none", true), settings.TaskbarCard);
    });

    [Fact]
    public Task The_looks_can_be_changed_while_only_the_card_is_on() => With(settings =>
    {
        (settings.TaskbarPlayer, settings.DesktopCard) = (true, false);
        Assert.True(settings.ShowTaskbarLooks);
        var raised = 0;
        settings.PropertyChanged += (_, e) => raised += e.PropertyName == nameof(settings.ShowTaskbarLooks) ? 1 : 0;
        settings.TaskbarPlayer = false;
        Assert.False(settings.ShowTaskbarLooks);
        settings.DesktopCard = true;
        Assert.True(settings.ShowTaskbarLooks); // the switch for the sung line too: it asks lyrics sources for every song
        Assert.Equal(2, raised);
    });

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
