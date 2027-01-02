using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using NullWave.Helpers;
using NullWave.Services;
using NullWave.Services.Plugins;
using NullWave.Services.Security;
using NullWave.Services.SmartSorting;
using NullWave.ViewModels;
using Xunit;

namespace NullWave.Tests;

/// <summary>What is closed or made again must not stay in memory: the app runs all day.</summary>
[Collection("Database")]
public sealed class MemoryTests
{
    public static TheoryData<string> Tabs() => SettingsViewBindingTests.Tabs();

    // Each visit to Settings kept about 90 MB, because one page listened to the settings and never stopped.
    [Theory]
    [MemberData(nameof(Tabs))]
    public Task A_closed_settings_page_is_let_go(string tab) => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        using var prefs = new PreferencesService();
        using var db = new DatabaseService(prefs);
        var keys = new KeyStoreService(Path.Combine(NullWavePaths.DataDir, "keys.enc"));
        var library = new LibraryService(db, null, prefs, startBackgroundWork: false);
        using var ai = new LocalAIService();
        using var vm = new SettingsViewModel(keys, new SecureDeleteService(keys), prefs, ai, new PluginManager(),
            new ProviderRegistry(prefs), new PluginHostFactory(prefs, keys, library));

        var page = ShowAndClose(tab, vm);
        ShowAndClose(null, vm); // the headless platform remembers the last window
        for (var i = 0; i < 5 && page.IsAlive; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        Assert.False(page.IsAlive, page.Target is { } kept ? tab + " is still in memory after its window was closed, held by:\n" + HeldBy.Path(kept, vm) : "");
        GC.KeepAlive(vm);
    }, default);

    // Every announcement of the settings goes to every control on every open page, and a plugin says 13 things when it is looked at again.
    [Fact]
    public Task Plugins_that_start_or_change_cost_the_page_one_update() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        using var prefs = new PreferencesService();
        using var db = new DatabaseService(prefs);
        var keys = new KeyStoreService(Path.Combine(NullWavePaths.DataDir, "keys.enc"));
        var library = new LibraryService(db, null, prefs, startBackgroundWork: false);
        using var ai = new LocalAIService();
        var plugins = new PluginManager();
        using var vm = new SettingsViewModel(keys, new SecureDeleteService(keys), prefs, ai, plugins,
            new ProviderRegistry(prefs), new PluginHostFactory(prefs, keys, library));
        plugins.Register(new NullWave.Plugins.LastFm.LastFmPlugin());
        // Opened right at the start, the page was built again for each plugin that came in: it froze for 3 seconds.
        var built = 0;
        vm.Hub.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(vm.Hub.VisibleGroups)) built++; };
        plugins.Register(new NullWave.Plugins.ListenBrainz.ListenBrainzPlugin());
        plugins.Register(new NullWave.Plugins.OpenMeteo.OpenMeteoPlugin());
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(3, vm.Hub.VisibleGroups.Sum(g => g.Rows.Count));
        Assert.Equal(1, built);

        var row = vm.PluginRows[0];
        var announced = 0;
        vm.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(SettingsViewModel.IntegrationsNeedsAttention)) announced++; };
        row.RefreshFromPlugin();
        Assert.Equal(1, announced);

        announced = 0;
        row.IsEnabled = !row.IsEnabled;
        Assert.True(announced > 0);
        row.State = NullWave.Plugins.Contracts.PluginState.Unavailable;
        row.IsEnabled = true;
        Assert.True(vm.IntegrationsNeedsAttention);
    }, default);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference ShowAndClose(string? tab, SettingsViewModel vm)
    {
        var page = tab == null ? new Border() : (Control)Activator.CreateInstance(typeof(App).Assembly.GetType("NullWave.Views.Settings." + tab)!)!;
        page.DataContext = vm;
        var window = new Window { Width = 1200, Height = 900, Content = page };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        window.Close();
        Dispatcher.UIThread.RunJobs();
        return new WeakReference(page);
    }

    // Every page change shows its buttons again; each time a button got one more stored name that nothing removed.
    [Fact]
    public Task A_button_that_is_shown_again_keeps_one_name() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var icon = new Button { Content = new Border() };
        ToolTip.SetTip(icon, "Play");
        var text = new Button { Content = new StackPanel { Children = { new TextBlock { Text = "Add" } } } };
        var both = new StackPanel { Children = { icon, text } };
        var window = new Window { Content = both };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var before = (Frames(icon), Frames(text));
        for (var i = 0; i < 5; i++)
        {
            window.Content = null;
            Dispatcher.UIThread.RunJobs();
            window.Content = both;
            Dispatcher.UIThread.RunJobs();
        }
        Assert.Equal(before, (Frames(icon), Frames(text)));

        for (var i = 0; i < 5; i++) ToolTip.SetTip(icon, "Pause " + i); // a new language or state
        Assert.Equal("Pause 4", AutomationProperties.GetName(icon));
        Assert.Equal(before.Item1, Frames(icon));

        AutomationProperties.SetName(icon, "Mine");
        ToolTip.SetTip(icon, "Other");
        Assert.Equal("Mine", AutomationProperties.GetName(icon));
        window.Close();
    }, default);

    private static int Frames(AvaloniaObject o)
    {
        const BindingFlags any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        var store = typeof(AvaloniaObject).GetField("_values", any)!.GetValue(o)!;
        return ((ICollection)store.GetType().GetField("_frames", any)!.GetValue(store)!).Count;
    }

    // ViewModelBase keeps a list of all its objects for a language change; a song has up to a hundred lines.
    [Fact]
    public void A_line_of_lyrics_is_not_kept_for_language_changes() =>
        Assert.False(typeof(ViewModels.Base.ViewModelBase).IsAssignableFrom(typeof(LyricsLineItem)));
}
