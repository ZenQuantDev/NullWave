using NullWave.Views.Windows;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Avalonia.Threading;
using NullWave.Helpers;
using NullWave.Helpers.Logging;
using NullWave.Plugins.Contracts;
using NullWave.Services;
using NullWave.Services.Plugins;
using NullWave.Services.Security;
using NullWave.Services.SmartSorting;
using NullWave.Models;
using NullWave.ViewModels;
using NullWave.Views;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using NullWave.Tests.Support;
using Xunit;

// One app for all tests, as in real use. With one per test, late background work of an earlier test could take the next one's thread.
[assembly: Avalonia.Headless.AvaloniaTestIsolation(Avalonia.Headless.AvaloniaTestIsolationLevel.PerAssembly)]

namespace NullWave.Tests;

/// <summary>
/// Renders every settings tab (and the onboarding window) headless against a real SettingsViewModel
/// and fails on any Avalonia binding error, so a renamed or missing VM property is caught here
/// instead of silently blanking a control.
/// </summary>
[Collection("Database")]
public sealed class SettingsViewBindingTests
{
    // Avalonia.Headless.XUnit 12.x needs xunit v3; this project is on v2, so drive the session directly.
    internal static readonly HeadlessUnitTestSession Session = HeadlessUnitTestSession.StartNew(typeof(SettingsViewBindingTests));

    public static AppBuilder BuildAvaloniaApp()
    {
        Velopack.VelopackApp.Build().Run(); // as Program.Main does; UpdateService needs its locator
        var builder = AppBuilder.Configure<App>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
        var platform = builder.RuntimePlatformServicesInitializer;
        // The first thread that asks owns the dispatcher: ask before late background work of an earlier test does (failed on CI).
        return builder.UseRuntimePlatformSubsystem(() => { _ = Dispatcher.UIThread; platform?.Invoke(); });
    }

    public static TheoryData<string> Tabs()
    {
        var data = new TheoryData<string>();
        foreach (var t in typeof(App).Assembly.GetTypes()
                     .Where(t => t.Namespace == "NullWave.Views.Settings" && t.Name.EndsWith("Tab") && typeof(UserControl).IsAssignableFrom(t))
                     .OrderBy(t => t.Name))
            data.Add(t.Name);
        return data;
    }

    [Fact]
    public void Every_settings_tab_file_is_covered()
    {
        var files = Directory.GetFiles(Path.Combine(RepoFiles.Root, "Views", "Settings"), "*Tab.axaml")
            .Select(Path.GetFileNameWithoutExtension).OrderBy(n => n);
        Assert.Equal(files, Tabs().Cast<object[]>().Select(row => (string)row[0]));
    }

    [Theory]
    [MemberData(nameof(Tabs))]
    public Task Settings_tab_has_no_binding_errors(string tab) => AssertNoBindingErrors(vm =>
    {
        var view = (Control)Activator.CreateInstance(typeof(App).Assembly.GetType("NullWave.Views.Settings." + tab)!)!;
        view.DataContext = vm;
        return new Window { Width = 1200, Height = 900, Content = view };
    });

    // Dropdowns reload their lists on a language change and must not write a cleared choice back.
    [Theory]
    [MemberData(nameof(Tabs))]
    public Task Changing_language_changes_no_other_setting(string tab) => AssertLanguageKeepsSettings(vm =>
    {
        var view = (Control)Activator.CreateInstance(typeof(App).Assembly.GetType("NullWave.Views.Settings." + tab)!)!;
        view.DataContext = vm;
        return new Window { Width = 1200, Height = 900, Content = view };
    });

    // Seen on Settings > General: "Automatic online lookups" kept its English width, so the longer Russian heading was cut off.
    [Theory]
    [MemberData(nameof(Tabs))]
    public async Task Changing_language_cuts_no_text_off(string tab)
    {
        var cut = new List<string>();
        await CollectBindingErrors(vm =>
        {
            var view = (Control)Activator.CreateInstance(typeof(App).Assembly.GetType("NullWave.Views.Settings." + tab)!)!;
            view.DataContext = vm;
            return new Window { Width = 950, Height = 680, Content = view };
        }, (_, window) =>
        {
            window.UpdateLayout();
            try
            {
                foreach (var language in new[] { "ru-RU", "en-US" })
                {
                    Services.LocalizationService.Instance.SetLanguage(language);
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                    cut.AddRange(window.GetVisualDescendants().OfType<TextBlock>()
                        .Where(t => t.IsEffectivelyVisible && t.DesiredSize.Width > t.Bounds.Width + t.Margin.Left + t.Margin.Right + 1)
                        .Select(t => $"{language}: {t.Text} (wants {t.DesiredSize.Width:0}, has {t.Bounds.Width:0})"));
                }
            }
            finally { Services.LocalizationService.Instance.SetLanguage("en-US"); }
        });
        Assert.True(cut.Count == 0, string.Join("\n", cut));
    }

    [Fact]
    public Task Changing_language_when_setup_is_run_again_changes_no_other_setting() => AssertLanguageKeepsSettings(vm => new OnboardingWindow(vm));

    private static async Task AssertLanguageKeepsSettings(Func<SettingsViewModel, Window> createWindow)
    {
        var changed = new List<string>();
        await CollectBindingErrors(vm =>
        {
            // No dropdown on its first entry: falling back to that one must show up as a change.
            vm.UpdateScheduleIndex = 3;
            vm.SelectedEqualizerPreset = vm.EqualizerPresets[2];
            vm.SelectedEmbeddedCover = vm.EmbeddedCoverOptions[2];
            vm.ThumbnailFormatIndex = vm.ThumbnailSizeIndex = 2;
            (vm.AudioFormat, vm.AudioQuality, vm.ExportFormat, vm.YtDlpBrowserCookies) = ("flac", "192", "json", "firefox");
            (vm.MaxConcurrentDownloads, vm.MaxDownloadsPerSite, vm.BackupRetentionCount) = (3, 3, 7);
            return createWindow(vm);
        }, (prefs, window) =>
        {
            prefs.Changed += names => changed.AddRange(names.Where(n => n != nameof(Models.Preferences.Language)));
            int Blank() => window.GetLogicalDescendants().OfType<ComboBox>().Count(c => c.SelectedIndex < 0);
            var blank = Blank();
            try
            {
                foreach (var language in new[] { "ru-RU", "en-US" })
                {
                    Services.LocalizationService.Instance.SetLanguage(language);
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                    Dispatcher.UIThread.RunJobs();
                    Assert.Equal(blank, Blank());
                }
            }
            finally
            {
                Services.LocalizationService.Instance.SetLanguage("en-US");
                prefs.ResetToDefaults();
            }
        });
        Assert.Empty(changed);
    }

    [Fact]
    public Task Picking_a_scene_ends_Auto_on_the_page_too()
    {
        SettingsViewModel vm = null!;
        return CollectBindingErrors(created => { vm = created; return new Window(); }, (prefs, _) =>
        {
            vm.WallpaperStyle = "Auto";
            var raised = new List<string?>();
            vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
            vm.SelectWallpaperSceneCommand.Execute(WallpaperScenes.All[0].Id);
            Assert.False(vm.IsAutoWallpaper);
            Assert.Contains(nameof(vm.IsAutoWallpaper), raised); // or the Auto box with the weather switch stays
            prefs.ResetToDefaults();
            WallpaperService.Instance.ApplyFrom(prefs.Current);
        });
    }

    [Fact]
    public Task A_painting_ends_the_slideshow_on_the_page_too()
    {
        SettingsViewModel vm = null!;
        return CollectBindingErrors(created => { vm = created; return new Window(); }, (prefs, _) =>
        {
            var image = Path.Combine(Directory.CreateTempSubdirectory("nw-slides-").FullName, "a.png");
            File.WriteAllBytes(image, [1]);
            prefs.Update(p => { p.WallpaperStyle = "Custom"; p.WallpaperPath = image; p.WallpaperSlideshowFolder = Path.GetDirectoryName(image)!; });
            WallpaperService.Instance.ApplyFrom(prefs.Current);
            Assert.True(vm.HasSlideshow);
            var raised = new List<string?>();
            vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
            vm.SelectWallpaperBuiltInCommand.Execute(WallpaperBuiltIns.All.First(b => WallpaperBuiltIns.IsUnlocked(b, [])).Id);
            Assert.Equal("BuiltIn", vm.WallpaperStyle);
            Assert.False(vm.HasSlideshow);
            Assert.Contains(nameof(vm.HasSlideshow), raised);
            prefs.ResetToDefaults();
            WallpaperService.Instance.ApplyFrom(prefs.Current);
            try { Directory.Delete(Path.GetDirectoryName(image)!, true); } catch (IOException) { } // the picture may still be being read in the background
        });
    }

    [Fact]
    public Task The_default_audio_output_follows_the_language()
    {
        SettingsViewModel vm = null!;
        return CollectBindingErrors(created => { vm = created; return new Window(); }, (_, _) =>
        {
            vm.ListAudioOutputs = () => [("a", "Speakers"), ("b", "Headphones")];
            var english = vm.AudioOutputs[0].Label;
            try
            {
                LocalizationService.Instance.SetLanguage("ru-RU");
                Assert.NotEqual(english, vm.AudioOutputs[0].Label);
            }
            finally { LocalizationService.Instance.SetLanguage("en-US"); }
        });
    }

    // What a screen reader is told, asked the way it asks. Every tab, also the sections that are hidden today.
    [Theory]
    [MemberData(nameof(Tabs))]
    public async Task Every_setting_has_a_name_for_screen_readers(string tab)
    {
        var unnamed = new List<string>();
        await CollectBindingErrors(vm =>
        {
            var view = (Control)Activator.CreateInstance(typeof(App).Assembly.GetType("NullWave.Views.Settings." + tab)!)!;
            view.DataContext = vm;
            return new Window { Width = 1200, Height = 900, Content = view };
        }, (_, window) => unnamed.AddRange(window.GetVisualDescendants().OfType<Control>()
            .Where(x => x is ToggleSwitch or ComboBox or TextBox or RangeBase and not (ScrollBar or ProgressBar) && x.TemplatedParent == null)
            .Where(x => string.IsNullOrWhiteSpace(ControlAutomationPeer.CreatePeerForElement(x).GetName()))
            .Select(x => $"{x.GetType().Name} {x.Name} near '{Near(x)}'")));
        Assert.True(unnamed.Count == 0, $"{tab}: {unnamed.Count} without a name\n" + string.Join("\n", unnamed));
    }

    // The closed box showed the old language until the page was opened again: it keeps a copy of the chosen text.
    [Fact]
    public Task A_closed_choice_box_follows_the_language() => Session.Dispatch(() =>
    {
        var before = LocalizationService.Instance.CurrentLanguage;
        var chosen = new ComboBoxItem { [!ContentControl.ContentProperty] = (Avalonia.Data.Binding)new NullWave.Helpers.Localization.LocExtension("Common_Cancel").ProvideValue(null!) };
        var box = new ComboBox { Items = { new ComboBoxItem { Content = "JPEG" }, chosen }, SelectedIndex = 1 };
        var window = new Window { Content = box };
        try
        {
            LocalizationService.Instance.SetLanguage("en-US");
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var english = box.SelectionBoxItem;
            LocalizationService.Instance.SetLanguage("ru-RU");
            Dispatcher.UIThread.RunJobs();
            Assert.NotEqual(english, box.SelectionBoxItem);
            Assert.Equal(chosen.Content, box.SelectionBoxItem);
            box.SelectedIndex = 0;
            LocalizationService.Instance.SetLanguage("en-US");
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("JPEG", box.SelectionBoxItem); // a text that is not chosen changes nothing
        }
        finally { LocalizationService.Instance.SetLanguage(before); window.Close(); }
    }, default);

    private static string Near(Control c) => c.GetLogicalAncestors().Take(4)
        .SelectMany(a => a.GetLogicalDescendants().OfType<TextBlock>()).Select(t => t.Text).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t)) ?? "";

    [Fact]
    public Task Onboarding_window_has_no_binding_errors() => AssertNoBindingErrors(vm => new OnboardingWindow(vm));

    [Fact]
    public async Task Setup_card_lists_open_points_and_closes_itself_when_all_are_solved()
    {
        var before = DevMode.ShowV07Features;
        DevMode.ShowV07Features = false; // shown to everyone
        try
        {
            SettingsViewModel? seen = null;
            var errors = await CollectBindingErrors(vm =>
            {
                seen = vm;
                vm.YtDlpStatus = "2026.12.01"; vm.VlcStatus = "3.0.21"; vm.FfmpegStatus = "Not installed"; // known, so no real check runs
                vm.AIFeaturesEnabled = false;
                return new Window { Content = new NullWave.Views.Controls.SetupListCard { DataContext = vm } };
            }, (prefs, _) =>
            {
                Assert.False(seen!.ShowSetupList); // setup has not ended yet
                prefs.Update(p => p.SetupListOpen = true);
                seen.CheckSetupListAsync().GetAwaiter().GetResult(); // AI is off: completes at once
                Assert.True(seen.ShowSetupList && seen.SetupNeedsMusic && !seen.SetupNeedsAi);
                Assert.Equal("FFmpeg", seen.SetupMissingTools);

                seen.FfmpegStatus = "7.1";
                seen.SetHasSongs(true);
                Assert.False(seen.ShowSetupList);
                Assert.False(prefs.Current.SetupListOpen); // later starts do not check again
            });
            Assert.Empty(errors);
        }
        finally { DevMode.ShowV07Features = before; }
    }

    [Fact]
    public Task Choosing_test_versions_is_saved_and_forgets_the_last_answer()
    {
        SettingsViewModel vm = null!;
        return CollectBindingErrors(created => { vm = created; return new Window(); }, (prefs, _) =>
        {
            prefs.Update(p => p.IncludePreReleases = null);
            var before = vm.IncludePreReleases;
            vm.UpdateAvailable = true;
            vm.IncludePreReleases = before; // no change: nothing is forgotten or saved
            Assert.True(vm.UpdateAvailable);
            Assert.Null(prefs.Current.IncludePreReleases);
            vm.IncludePreReleases = !before;
            Assert.False(vm.UpdateAvailable);
            Assert.Equal(!before, prefs.Current.IncludePreReleases);
            prefs.Update(p => p.IncludePreReleases = null);
        });
    }

    [Fact]
    public Task Automatic_check_options_show_the_new_language_after_a_switch() =>
        CollectBindingErrors(vm => new Window { Width = 1200, Height = 900, Content = new NullWave.Views.Settings.UpdatesTab { DataContext = vm } }, (_, window) =>
        {
            var box = window.GetVisualDescendants().OfType<ComboBox>().First();
            try
            {
                Services.LocalizationService.Instance.SetLanguage("ru-RU");
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.Contains(box.SelectedItem as string, box.ItemsSource!.Cast<string>());
                Assert.Matches("[а-я]", (string)box.SelectionBoxItem!);
                Assert.Equal(Services.LocalizationService.Instance["Settings_Updates_Status_NotChecked"], ((SettingsViewModel)((Control)window.Content!).DataContext!).UpdateStatus);
            }
            finally { Services.LocalizationService.Instance.SetLanguage("en-US"); }
        });

    [Fact]
    public Task Only_one_local_AI_app_stays_on() => CollectBindingErrors(
        vm => new Window { Width = 1200, Height = 900, Content = new NullWave.Views.Settings.SmartSortingTab { DataContext = vm } }, (_, window) =>
        {
            var vm = (SettingsViewModel)((Control)window.Content!).DataContext!;
            Assert.Equal(["ollama", "lmstudio"], vm.AiApps.Select(r => r.Manifest.Id));
            vm.KeepOneAiApp(); // both start on here
            Assert.Equal("ollama", Assert.Single(vm.AiApps, r => r.IsEnabled).Manifest.Id);

            vm.SelectedAiApp = vm.AiApps[1];
            Assert.Equal("lmstudio", Assert.Single(vm.AiApps, r => r.IsEnabled).Manifest.Id);
            Assert.Equal("lmstudio", vm.SelectedAiApp?.Manifest.Id);

            vm.AiApps[1].UserToggled(false); // none is fine too
            Assert.Null(vm.SelectedAiApp);

            // One installed while the page shows another: the dropdown must not write its old choice back.
            var late = vm.AiApps[1];
            vm.PluginRows.Remove(late);
            vm.AiApps[0].UserToggled(true);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.Equal("ollama", vm.SelectedAiApp?.Manifest.Id);
            vm.PluginRows.Add(late);
            late.UserToggled(true);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.Equal(["ollama", "lmstudio"], vm.AiApps.Select(r => r.Manifest.Id));
            Assert.Equal("lmstudio", Assert.Single(vm.AiApps, r => r.IsEnabled).Manifest.Id);
        });

    // Onboarding opens on every start until it is finished; it must not undo a language the user already picked.
    [Fact]
    public async Task Onboarding_keeps_a_language_the_user_already_picked()
    {
        string? kept = null, saved = null;
        var osCulture = System.Globalization.CultureInfo.CurrentUICulture;
        await CollectBindingErrors(vm =>
        {
            vm.SelectedLanguage = "ru-RU";
            System.Globalization.CultureInfo.CurrentUICulture = new System.Globalization.CultureInfo("en-US");
            return new OnboardingWindow(vm);
        }, (prefs, window) =>
        {
            var vm = (SettingsViewModel)window.DataContext!;
            (kept, saved) = (vm.SelectedLanguage, prefs.Current.Language);
            System.Globalization.CultureInfo.CurrentUICulture = osCulture;
            vm.SelectedLanguage = "en-US"; // the language service is shared with the other tests
        });
        Assert.Equal("ru-RU", kept);
        Assert.Equal("ru-RU", saved);
    }

    // Typing a key and moving on by Back/Next/the rail must save it; only the keys step saves.
    [Fact]
    public Task Leaving_the_keys_step_saves_the_typed_key() => CollectBindingErrors(
        vm => new OnboardingWindow(vm),
        (_, window) =>
        {
            var vm = (SettingsViewModel)window.DataContext!;
            var show = typeof(OnboardingWindow).GetMethod("ShowStep", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            // The window's own store: a machine without a secret service keeps keys for the session only, so the file is no proof.
            var store = (KeyStoreService)typeof(SettingsViewModel).GetField("_keyStore", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(vm)!;
            try
            {
                store.DeleteKey("YouTube");
                vm.YouTubeApiKey = "AIzaOnboardingTestKey";
                show.Invoke(window, [4]);
                Assert.Null(store.GetKey("YouTube"));          // still on the keys step
                show.Invoke(window, [5]);
                Assert.Equal("AIzaOnboardingTestKey", store.GetKey("YouTube"));
            }
            finally { store.DeleteKey("YouTube"); }
        });

    [Fact]
    public void Last_fm_scrobbling_is_off_until_the_user_turns_it_on() => Assert.False(new NullWave.Models.Preferences().ScrobbleToLastFm);

    [Fact]
    public async Task Audio_sections_and_mix_splitting_are_shown_to_everyone()
    {
        var before = DevMode.ShowV07Features;
        DevMode.ShowV07Features = false; // also when the shell sets NULLWAVE_DEV
        try
        {
            await CollectBindingErrors(
                vm => new Window { Width = 900, Height = 700, Content = new NullWave.Views.Settings.AudioTab { DataContext = vm } },
                (_, window) =>
                {
                    var tab = (NullWave.Views.Settings.AudioTab)window.Content!;
                    Assert.True(tab.FindControl<ToggleSwitch>("EqualizerSwitch")!.IsEffectivelyVisible);
                    Assert.True(tab.FindControl<ComboBox>("AudioOutputBox")!.IsEffectivelyVisible);
                });
            await CollectBindingErrors(
                vm => new Window { Width = 900, Height = 700, Content = new NullWave.Views.Settings.DownloadsTab { DataContext = vm } },
                (_, window) => Assert.True(((NullWave.Views.Settings.DownloadsTab)window.Content!)
                    .FindControl<ToggleSwitch>("SplitMixSwitch")!.IsEffectivelyVisible));
        }
        finally { DevMode.ShowV07Features = before; }
    }

    // Guards the guard: if the sink stopped capturing, every test above would pass vacuously.
    [Fact]
    public async Task Sink_captures_a_broken_binding()
    {
        var errors = await CollectBindingErrors(_ => new Window
        {
            DataContext = new object(),
            Content = new TextBlock { [!TextBlock.TextProperty] = new Avalonia.Data.Binding("NoSuchProperty") },
        });
        Assert.Contains(errors, e => e.StartsWith("[Binding]") && e.Contains("NoSuchProperty"));
    }

    private static async Task AssertNoBindingErrors(Func<SettingsViewModel, Window> createWindow)
    {
        var errors = await CollectBindingErrors(createWindow);
        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors));
    }

    private static Task<List<string>> CollectBindingErrors(Func<SettingsViewModel, Window> createWindow,
        Action<PreferencesService, Window>? afterShow = null) =>
        Session.Dispatch(() =>
        {
            var events = new List<LogEvent>();
            var previous = Avalonia.Logging.Logger.Sink;
            Avalonia.Logging.Logger.Sink = new AvaloniaBindingLogSink(
                new LoggerConfiguration().WriteTo.Sink(new ListSink(events)).CreateLogger());

            using var prefs = new PreferencesService();
            using var db = new DatabaseService(prefs);
            var keyStore = new KeyStoreService(Path.Combine(NullWavePaths.DataDir, "keys.enc"));
            var library = new LibraryService(db, null, prefs, startBackgroundWork: false);
            using var localAI = new LocalAIService();
            var plugins = new PluginManager();
            var registry = new ProviderRegistry(prefs);
            using var vm = new SettingsViewModel(keyStore, new SecureDeleteService(keyStore), prefs, localAI, plugins,
                registry, new PluginHostFactory(prefs, keyStore, library));
            try
            {
                // Registered after construction like MainViewModel does, so PluginRows/Sources rows exist.
                IPlugin[] bundled =
                [
                    new NullWave.Plugins.LastFm.LastFmPlugin(), new NullWave.Plugins.Ollama.OllamaPlugin(),
                    new NullWave.Plugins.LmStudio.LmStudioPlugin(), new NullWave.Plugins.AccuWeather.AccuWeatherPlugin(),
                    new NullWave.Plugins.OpenMeteo.OpenMeteoPlugin(), new NullWave.Plugins.ListenBrainz.ListenBrainzPlugin(),
                    new NullWave.Plugins.MusicBrainz.MusicBrainzPlugin(),
                ];
                foreach (var plugin in bundled)
                {
                    plugins.Register(plugin);
                    if (plugin is IProvider provider) registry.Register(provider);
                }

                var window = createWindow(vm);
                window.Show();
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                afterShow?.Invoke(prefs, window);
                window.Close();
                return events.Select(e => e.RenderMessage()).ToList();
            }
            finally
            {
                Avalonia.Logging.Logger.Sink = previous;
            }
        }, default);

    private sealed class ListSink(List<LogEvent> events) : ILogEventSink
    {
        public void Emit(LogEvent logEvent) => events.Add(logEvent);
    }

    [Fact]
    public Task Alt_and_arrows_move_the_focused_sidebar_section_and_stop_at_the_ends() =>
        CollectBindingErrors(vm => new Window { Width = 1200, Height = 900, Content = new NullWave.Views.Settings.AppearanceTab { DataContext = vm } }, (prefs, window) =>
        {
            prefs.Update(p => p.SidebarSectionOrder = new());
            void Press(string id, Avalonia.Input.Key key, Avalonia.Input.KeyModifiers mods)
            {
                window.UpdateLayout();
                var row = window.GetVisualDescendants().OfType<ToggleSwitch>().First(t => t.DataContext is SidebarSectionRow r && r.Id == id);
                row.RaiseEvent(new Avalonia.Input.KeyEventArgs { RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Key = key, KeyModifiers = mods });
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            }
            Press("sources", Avalonia.Input.Key.Up, Avalonia.Input.KeyModifiers.None);
            Assert.Empty(prefs.Current.SidebarSectionOrder);
            Press("sources", Avalonia.Input.Key.Up, Avalonia.Input.KeyModifiers.Alt);
            Assert.Equal(["sources", "filters", "folders", "unpinned"], prefs.Current.SidebarSectionOrder);
            Press("sources", Avalonia.Input.Key.Up, Avalonia.Input.KeyModifiers.Alt);
            Press("filters", Avalonia.Input.Key.Down, Avalonia.Input.KeyModifiers.Alt);
            Assert.Equal(["sources", "folders", "filters", "unpinned"], prefs.Current.SidebarSectionOrder);
            prefs.Update(p => p.SidebarSectionOrder = new());
        });

    [Fact]
    public Task Reset_sidebar_restores_the_sections_and_keeps_the_pins()
    {
        SettingsViewModel vm = null!;
        return CollectBindingErrors(created => { vm = created; return new Window(); }, (prefs, _) =>
        {
            prefs.Update(p =>
            {
                p.PinnedItems.Clear();
                p.PinnedItems.Add(new PinnedItemData { Key = "search:x", Type = NavItemType.SavedSearch, Label = "x", TargetQuery = "x" });
                p.ShowSidebarFolders = false;
                p.SidebarCollapsedSections.Add("filters");
            });
            vm.MoveSidebarSectionUpCommand.Execute("unpinned");
            Assert.NotEmpty(prefs.Current.SidebarSectionOrder);

            vm.ResetSidebarCommand.Execute(null);

            Assert.Empty(prefs.Current.SidebarSectionOrder);
            Assert.Empty(prefs.Current.SidebarCollapsedSections);
            Assert.True(prefs.Current.ShowSidebarFolders);
            Assert.Equal("search:x", Assert.Single(prefs.Current.PinnedItems).Key);
        });
    }

    [Fact]
    public async Task Desktop_tab_binds_without_errors_and_every_control_has_a_name()
    {
        var errors = await CollectBindingErrors(
            vm =>
            {
                (vm.TaskbarPlayer, vm.DesktopCard, vm.SongWindow) = (true, true, true); // else most rows are hidden
                return new Window { Width = 1200, Height = 2000, Content = new NullWave.Views.Settings.DesktopTab { DataContext = vm } };
            },
            (prefs, window) =>
            {
                prefs.Update(p => p.TaskbarPlayer = p.DesktopCard = p.SongWindow = false);
                var controls = window.GetVisualDescendants().OfType<Control>()
                    .Where(c => c is ToggleSwitch or ComboBox or Slider && c.TemplatedParent == null).ToList();
                Assert.True(controls.Count > 15);
                Assert.All(controls, c => Assert.False(string.IsNullOrWhiteSpace(Avalonia.Automation.AutomationProperties.GetName(c))));
            });
        Assert.Empty(errors);
    }

    [Fact]
    public Task A_settings_row_names_its_control_by_its_title_and_keeps_an_own_name() =>
        Session.Dispatch(() =>
        {
            static string? Name(Control c) => Avalonia.Automation.AutomationProperties.GetName(c);
            var toggle = new ToggleSwitch();
            var row = new NullWave.Views.Controls.SettingRow { Title = "Width", Content = toggle };
            Assert.Equal("Width", Name(toggle));
            row.Title = "Ширина"; // a new language
            Assert.Equal("Ширина", Name(toggle));

            var named = new ToggleSwitch();
            Avalonia.Automation.AutomationProperties.SetName(named, "Own");
            _ = new NullWave.Views.Controls.SettingRow { Title = "Width", Content = named };
            Assert.Equal("Own", Name(named));
        }, default);

    [Fact]
    public Task Appearance_shows_a_tile_for_every_preset_and_marks_the_chosen_one() =>
        CollectBindingErrors(vm => new Window { Width = 1200, Height = 900, Content = new NullWave.Views.Settings.AppearanceTab { DataContext = vm } }, (prefs, window) =>
        {
            var before = (prefs.Current.ThemeMode, prefs.Current.AccentColor, prefs.Current.TrackRowStyle, prefs.Current.FontScale);
            var tiles = window.GetVisualDescendants().OfType<Button>().Where(b => b.DataContext is ThemeService.AppearancePresetDef).ToList();
            Assert.Equal(ThemeService.AppearancePresets.Select(p => p.Id), tiles.Select(t => t.CommandParameter));
            Assert.All(tiles, t => Assert.False(string.IsNullOrWhiteSpace(Avalonia.Automation.AutomationProperties.GetName(t))));

            tiles[3].Command!.Execute(tiles[3].CommandParameter);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("FocusMinimal", Assert.Single(tiles, t => t.Classes.Contains("active")).CommandParameter);
            prefs.Update(p => (p.ThemeMode, p.AccentColor, p.TrackRowStyle, p.FontScale) = before);
        });
}
