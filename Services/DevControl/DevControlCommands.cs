using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using NullWave.Helpers;
using NullWave.Helpers.Diagnostics;
using NullWave.Helpers.Logging;
using NullWave.Models;
using NullWave.ViewModels;
using Serilog;
using Serilog.Events;

namespace NullWave.Services.DevControl;

/// <summary>
/// Command dispatch for the dev control channel. Validation and refusals run first (pure, testable);
/// anything that touches view models or controls runs on the Avalonia UI thread.
/// </summary>
public sealed partial class DevControlCommands
{
    public const string ScratchRefusal = "refused: destructive command needs a scratch NULLWAVE_HOME";

    public static readonly string[] MainPages = ["Library", "Playlists", "Radio", "Audiobooks", "FileBrowser"];
    public static readonly string[] SettingsTabs =
        ["General", "Appearance", "Audio", "Downloads", "Integrations", "ApiKeys", "SmartFeatures", "Maintenance", "Updates", "About", "Help", "DevTools"];

    // Command names that delete or reset data; invoke refuses them outside a scratch home.
    private static readonly string[] DestructiveWords = ["Delete", "Remove", "Purge", "Clear", "Reset", "Wipe", "Sweep", "Seed", "Uninstall", "Restore"];

    private readonly MainViewModel? _vm;
    private readonly Func<bool> _isScratchHome;

    public DevControlCommands(MainViewModel? vm, Func<bool>? isScratchHome = null)
    {
        _vm = vm;
        _isScratchHome = isScratchHome ?? (() => DevMode.IsScratchHome);
    }

    /// <summary>Daily measured seconds and their spread, to tune the streak thresholds later.</summary>
    public static object ListeningStats(IReadOnlyDictionary<DateOnly, double> days, DateTime nowUtc)
    {
        var streak = ListeningStreaks.Compute(days, nowUtc);
        (string Name, double From, double To)[] buckets =
            [("<5m", 0, 300), ("5-10m", 300, 600), ("10-15m", 600, 900), ("15-30m", 900, 1800), ("30-60m", 1800, 3600), ("60m+", 3600, double.MaxValue)];
        return new
        {
            current = streak.Current,
            longest = streak.Longest,
            shields = streak.Shields,
            freezesUsed = streak.FreezesUsed,
            todaySeconds = Math.Round(streak.TodaySeconds),
            totalSeconds = Math.Round(days.Values.Sum()),
            distribution = buckets.Select(b => new { bucket = b.Name, days = days.Values.Count(s => s >= b.From && s < b.To) }).ToArray(),
            days = days.OrderByDescending(d => d.Key).Take(400)
                .Select(d => new { day = d.Key.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), seconds = Math.Round(d.Value) }).ToArray()
        };
    }

    private MainViewModel Vm => _vm ?? throw new DevCommandException("app not ready");

    /// <summary>Runs one command of the dev channel and returns its answer. An unknown command or a wrong argument throws DevCommandException.</summary>
    public Task<object?> ExecuteAsync(string cmd, JsonElement args, CancellationToken ct)
    {
        if (cmd == "set_setting")
            Log.Information("[DevControl] set_setting {Name} = {Value}", Str(args, "name"), Truncate(args.TryGetProperty("value", out var v) ? v.ToString() : "", 200));
        else
            Log.Information("[DevControl] {Cmd}", cmd);

        switch (cmd)
        {
            case "ping":
                return Task.FromResult<object?>(new { version = AppVersionInfo.Current, pid = Environment.ProcessId, devMode = DevMode.IsEnabled, home = NullWavePaths.DataDir });
            case "state": return Ui(State);
            case "listening_stats": return Ui(() => ListeningStats(Vm.LibraryService.GetListeningDays(), DateTime.UtcNow));
            case "navigate":
            {
                var (page, tab) = ParsePage(Str(args, "page") ?? throw new DevCommandException("missing \"page\""), Str(args, "settingsTab"));
                return Ui(() => Navigate(page, tab));
            }
            case "list_settings": return Ui(() => ListSettings(Vm.Settings));
            case "get_setting":
            {
                var name = RequireSettingName(args);
                return Ui(() => GetSetting(Vm.Settings, name));
            }
            case "set_setting":
            {
                var name = RequireSettingName(args);
                if (!args.TryGetProperty("value", out var value)) throw new DevCommandException("missing \"value\"");
                var copy = value.Clone();
                return Ui(() => SetSetting(Vm.Settings, name, copy));
            }
            case "import_url":
            {
                var url = Str(args, "url") ?? throw new DevCommandException("missing \"url\"");
                return Ui(() => ImportUrl(url));
            }
            case "play":
            {
                if (args.ValueKind == JsonValueKind.Object && args.EnumerateObject().Any(p => p.Name != "id"))
                    throw new DevCommandException("play takes only \"id\"");   // a misspelled key (trackId) used to just resume playback
                if (Str(args, "id") is not { } id) return Ui(() => PlayPause(wantPlaying: true));
                return Ui(() =>
                {
                    var track = Vm.LibraryService.GetAll().FirstOrDefault(t => t.Id.ToString() == id)
                                ?? throw new DevCommandException($"no track with id '{id}'");
                    Vm.Player.PlayTrack(track);
                    return new { playing = track.Title };
                });
            }
            case "pause": return Ui(() => PlayPause(wantPlaying: false));
            case "toggle": return Ui(() => PlayPause(wantPlaying: null));
            case "next": return Ui(() => Run(Vm.Player.NextTrackCommand));
            case "previous": return Ui(() => Run(Vm.Player.PreviousTrackCommand));
            case "seek":
            {
                var seconds = Num(args, "seconds") ?? throw new DevCommandException("missing \"seconds\"");
                return Ui(() => Seek(seconds));
            }
            case "volume":
            {
                var percent = Num(args, "percent") ?? throw new DevCommandException("missing \"percent\"");
                return Ui(() => { Vm.Player.Volume = (float)Math.Clamp(percent, 0, 100) / 100f; return new { percent = Math.Round(Vm.Player.Volume * 100) }; });
            }
            case "search":
            {
                var query = Str(args, "query") ?? throw new DevCommandException("missing \"query\"");
                var limit = Limit(args, 50);
                return Ui(() => TrackPage(Vm.LibraryService.Search(query), 0, limit));
            }
            case "list_tracks":
            {
                var limit = Limit(args, 50);
                var offset = Math.Max(0, (int)(Num(args, "offset") ?? 0));
                return Ui(() => TrackPage(Vm.LibraryService.GetAll(), offset, limit));
            }
            case "invoke":
            {
                var path = Str(args, "path") ?? throw new DevCommandException("missing \"path\"");
                if (IsDestructiveName(path) && !_isScratchHome()) throw new DevCommandException(ScratchRefusal);
                object? parameter = args.TryGetProperty("parameter", out var p) ? JsonToPlain(p) : null;
                return UiAsync(() => InvokeAsync(path, parameter));
            }
            case "click":
            {
                var target = Str(args, "automationId") ?? Str(args, "name") ?? throw new DevCommandException("missing \"automationId\" or \"name\"");
                var button = Str(args, "button") ?? "left";
                if (button is not ("left" or "right" or "double")) throw new DevCommandException("button must be left, right or double");
                var window = Str(args, "window");
                var index = (int)(Num(args, "index") ?? 0);
                return Ui(() => Click(target, button, window, index));
            }
            case "scroll":
            {
                var target = Str(args, "automationId") ?? Str(args, "name") ?? throw new DevCommandException("missing \"automationId\" or \"name\"");
                var delta = Num(args, "delta");
                var intoView = args.TryGetProperty("intoView", out var iv) && iv.ValueKind == JsonValueKind.True;
                if (delta == null && !intoView) throw new DevCommandException("give \"delta\" or \"intoView\": true");
                var window = Str(args, "window");
                var index = (int)(Num(args, "index") ?? 0);
                return Ui(() => Scroll(target, delta, intoView, window, index));
            }
            case "key":
            {
                var text = Str(args, "gesture") ?? throw new DevCommandException("missing \"gesture\"");
                var gesture = Keymap.ParseGesture(text) ?? throw new DevCommandException($"cannot parse gesture '{text}' (e.g. \"Space\", \"Ctrl+L\", \"Alt+Up\", \"Ctrl+Shift+Tab\")");
                var window = Str(args, "window");
                var focus = Str(args, "focus");
                if (gesture.Key == Key.Delete && !_isScratchHome()) throw new DevCommandException(ScratchRefusal);
                return Ui(() => PressKey(gesture, window, focus));
            }
            case "screenshot":
            {
                var path = ResolveScreenshotPath(Str(args, "path"), restrict: true);
                var window = Str(args, "window");
                return ScreenshotWhenSettledAsync(path, window, Num(args, "scale"), ct);
            }
            case "logs":
            {
                var lines = Math.Clamp((int)(Num(args, "lines") ?? 100), 1, 2000);
                var levelText = Str(args, "level");
                LogEventLevel? level = null;
                if (levelText != null)
                    level = Enum.TryParse<LogEventLevel>(levelText, true, out var l) ? l : throw new DevCommandException($"unknown level '{levelText}' (Verbose, Debug, Information, Warning, Error, Fatal)");
                return Task.FromResult<object?>(Logs(lines, level));
            }
            case "controls":
            {
                var kind = Str(args, "kind") ?? "interactive";
                if (kind is not ("interactive" or "text" or "image" or "all")) throw new DevCommandException("kind must be interactive, text, image or all");
                var filter = Str(args, "filter");
                var window = Str(args, "window");
                var limit = Limit(args, 200);
                return Ui(() => Controls(kind, filter, window, limit));
            }
            case "set_text":
            {
                var target = Str(args, "automationId") ?? Str(args, "name") ?? throw new DevCommandException("missing \"automationId\" or \"name\"");
                var text = Str(args, "text") ?? throw new DevCommandException("missing \"text\"");
                return Ui(() => SetText(target, text));
            }
            case "window":
            {
                var window = Str(args, "window");
                var (width, height, state) = (Num(args, "width"), Num(args, "height"), Str(args, "state"));
                return UiAsync(() => ResizeWindow(window, width, height, state));
            }
            case "pick": return Task.FromResult<object?>(Pick(args));
            case "problems":
            {
                var reset = args.TryGetProperty("reset", out var r) && r.ValueKind == JsonValueKind.True;
                var found = InAppLogSink.Problems(reset);
                return Task.FromResult<object?>(new { count = found.Length, problems = found.Select(p => new { level = p.Level, times = p.Count, message = p.Message }).ToArray() });
            }
            case "wait_idle":
                return WaitIdleAsync(TimeSpan.FromMilliseconds(Math.Clamp(Num(args, "timeoutMs") ?? 10_000, 100, 600_000)), ct);
            case "seed":
            {
                if (!_isScratchHome()) throw new DevCommandException(ScratchRefusal);
                var count = (int)(Num(args, "count") ?? 100);
                if (count is < 1 or > 10_000) throw new DevCommandException("count must be 1..10000");
                return Ui(() => { Vm.Settings.RequestSeedLibrary(count); return new { seeded = count, libraryCount = Vm.LibraryService.GetAll().Count }; });
            }
            case "remove_seeded":
                if (!_isScratchHome()) throw new DevCommandException(ScratchRefusal);
                return Ui(() => { Vm.Settings.DevRemoveSeededCommand.Execute(null); return new { libraryCount = Vm.LibraryService.GetAll().Count }; });
            case "exit":
                // Answer first; the shutdown runs once the response is on its way.
                Dispatcher.UIThread.Post(async () => { await Task.Delay(300); Vm.ExitCommand.Execute(null); });
                return Task.FromResult<object?>(new { exiting = true });
            default:
                throw new DevCommandException($"unknown command '{cmd}'");
        }
    }

    // ---- UI-thread helpers -------------------------------------------------------------

    /// <summary>Lets the UI queue drain and animations (theme and accent fades) finish first: a shot taken right after a change showed the old frame.</summary>
    private static async Task<object?> ScreenshotWhenSettledAsync(string path, string? window, double? scale, CancellationToken ct)
    {
        await WaitIdleAsync(TimeSpan.FromSeconds(3), ct);
        await Task.Delay(450, ct);
        return await Dispatcher.UIThread.InvokeAsync(() => Screenshot(path, window, scale));
    }

    private static async Task<object?> Ui(Func<object?> work) => await Dispatcher.UIThread.InvokeAsync(work);
    private static async Task<object?> UiAsync(Func<Task<object?>> work) => await Dispatcher.UIThread.InvokeAsync(work);

    private static IReadOnlyList<Window> Windows() =>
        Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d
            ? d.Windows.Where(w => w.IsVisible).ToList()
            : [];

    private static Window? MainWindow() =>
        (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

    private static Window? FindWindow(string name) =>
        Windows().FirstOrDefault(w => string.Equals(w.GetType().Name, name, StringComparison.OrdinalIgnoreCase)
                                   || string.Equals(w.Title, name, StringComparison.OrdinalIgnoreCase));

    private object State()
    {
        var vm = Vm;
        var settingsOpen = Windows().Any(w => w is Views.Windows.SettingsWindow);
        var track = vm.Player.CurrentTrack;
        var duration = track?.Duration.TotalSeconds ?? 0;
        return new
        {
            page = vm.CurrentPage,
            settingsPage = settingsOpen ? vm.Settings.CurrentSettingsPage : null,
            windows = Windows().Select(w => w.GetType().Name).ToArray(),
            openPopups = OpenPopups().Count(),
            nowPlaying = track == null ? null : new
            {
                title = track.Title,
                artist = track.Artist,
                position = Math.Round(vm.Player.Position * duration, 1),
                duration = Math.Round(duration, 1),
                isPlaying = vm.Player.IsPlaying,
            },
            volume = Math.Round(vm.Player.Volume * 100),
            activeDownloads = vm.BackgroundWork.Downloads,
            backfillRunning = vm.BackgroundWork.Backfill,
            queueLength = vm.LibraryService.GetQueue().Count,
            libraryCount = vm.LibraryService.GetAll().Count,
            toasts = vm.ActiveToasts.Select(t => new { type = t.Type.ToString(), title = t.Title, message = t.Message }).ToArray(),
        };
    }

    /// <summary>Splits "Settings/General" and checks names; returns canonical casing.</summary>
    public static (string Page, string? Tab) ParsePage(string page, string? tab)
    {
        var slash = page.IndexOf('/');
        if (slash >= 0) { tab ??= page[(slash + 1)..]; page = page[..slash]; }
        if (string.Equals(page, "Settings", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(tab)) return ("Settings", null);
            var t = SettingsTabs.FirstOrDefault(x => string.Equals(x, tab, StringComparison.OrdinalIgnoreCase))
                    ?? throw new DevCommandException($"unknown settings tab '{tab}' ({string.Join(", ", SettingsTabs)})");
            return ("Settings", t);
        }
        if (string.Equals(page, "Profile", StringComparison.OrdinalIgnoreCase)) return ("Profile", null);
        var p = MainPages.FirstOrDefault(x => string.Equals(x, page, StringComparison.OrdinalIgnoreCase))
                ?? throw new DevCommandException($"unknown page '{page}' ({string.Join(", ", MainPages)}, Settings[/Tab], Profile)");
        return (p, null);
    }

    /// <summary>Opens a page by name; <paramref name="tab"/> picks the page inside Settings.</summary>
    internal object Navigate(string page, string? tab)
    {
        var vm = Vm;
        switch (page)
        {
            case "Settings":
                if (tab != null) vm.Settings.NavigateSettingsCommand.Execute(tab);
                if (!Windows().Any(w => w is Views.Windows.SettingsWindow)) vm.OpenSettingsCommand.Execute(null);
                break;
            case "Profile":
                if (!Windows().Any(w => w is Views.Windows.ProfileWindow)) vm.OpenProfileCommand.Execute(null);
                break;
            default:
                var command = page switch
                {
                    "Library" => vm.NavigateLibraryCommand,
                    "Playlists" => vm.NavigatePlaylistsCommand,
                    "Radio" => vm.NavigateRadioCommand,
                    "Audiobooks" => vm.NavigateAudiobooksCommand,
                    _ => vm.NavigateToFileBrowserCommand,
                };
                command.Execute(null);
                break;
        }
        return new { page = vm.CurrentPage, settingsPage = page == "Settings" ? vm.Settings.CurrentSettingsPage : null };
    }

    private object ImportUrl(string url)
    {
        var input = Vm.Input;
        var previous = input.InputUrl;
        input.InputUrl = url;
        if (!input.IsInputUrlValid)
        {
            input.InputUrl = previous;
            throw new DevCommandException("the Add box rejects this URL");
        }
        if (!input.AddTrackCommand.CanExecute(null)) throw new DevCommandException("Add is not available right now");
        input.AddTrackCommand.Execute(null);
        return new { accepted = true, source = input.SelectedSource.ToString() };
    }

    private object PlayPause(bool? wantPlaying)
    {
        var player = Vm.Player;
        if (wantPlaying == null || wantPlaying != player.IsPlaying) player.PlayPauseCommand.Execute(null);
        return new { isPlaying = player.IsPlaying };
    }

    private static object Run(ICommand command)
    {
        if (!command.CanExecute(null)) throw new DevCommandException("command cannot execute right now");
        command.Execute(null);
        return new { executed = true };
    }

    private object Seek(double seconds)
    {
        var duration = Vm.Player.CurrentTrack?.Duration.TotalSeconds ?? 0;
        if (duration <= 0) throw new DevCommandException("nothing seekable is playing");
        Vm.Player.SeekTo((float)(Math.Clamp(seconds, 0, duration) / duration));
        return new { position = Math.Round(Vm.Player.Position * duration, 1), duration };
    }

    private static object TrackPage(IReadOnlyList<Track> all, int offset, int limit) => new
    {
        total = all.Count,
        tracks = all.Skip(offset).Take(limit).Select(t => new
        {
            id = t.Id,
            title = t.Title,
            artist = t.Artist,
            album = t.Album,
            duration = Math.Round(t.Duration.TotalSeconds, 1),
            playCount = t.PlayCount,
            skipCount = t.SkipCount,
        }).ToArray(),
    };

    private async Task<object?> InvokeAsync(string path, object? parameter)
    {
        object? current = Vm;
        foreach (var segment in path.Split('.'))
        {
            if (current == null) throw new DevCommandException($"'{path}': null before '{segment}'");
            var prop = current.GetType().GetProperty(segment, BindingFlags.Public | BindingFlags.Instance)
                       ?? throw new DevCommandException($"'{path}': no public property '{segment}' on {current.GetType().Name}");
            current = prop.GetValue(current);
        }
        if (current is not ICommand command) throw new DevCommandException($"'{path}' is not a command");
        if (!command.CanExecute(parameter)) throw new DevCommandException($"'{path}' cannot execute right now");
        if (command is IAsyncRelayCommand asyncCommand) await asyncCommand.ExecuteAsync(parameter);
        else command.Execute(parameter);
        return new { executed = path };
    }

    /// <summary>True when the name of a command contains a word such as delete or wipe, so a test must not press it by accident.</summary>
    internal static bool IsDestructiveName(string path) =>
        DestructiveWords.Any(w => path.Contains(w, StringComparison.OrdinalIgnoreCase));

    private static Control FindControl(string id, string? window = null, int index = 0) => FindControl(id, window, index, out _);

    /// <summary>
    /// The first lookup rule (AutomationId, x:Name, AutomationProperties.Name, button text, label text) that finds anything
    /// wins; <paramref name="index"/> picks among its hits, in window order. <paramref name="matches"/> is how many there were,
    /// so a caller can see that a name was ambiguous.
    /// </summary>
    private static Control FindControl(string id, string? window, int index, out int matches)
    {
        var roots = window == null ? Roots() : [FindWindow(window) ?? throw new DevCommandException($"no open window '{window}'")];
        var controls = VisibleControls(roots);
        var hits = new Func<List<Control>>[]
        {
            () => controls.Where(c => AutomationProperties.GetAutomationId(c) == id).ToList(),
            () => controls.Where(c => c.Name == id).ToList(),
            () => controls.Where(c => AutomationProperties.GetName(c) == id).ToList(),
            () => controls.Where(c => c is not TextBox && IsInteractive(c) && TextOf(c) == id).ToList(),
            () => controls.OfType<TextBlock>().Where(t => t.Text == id).OrderByDescending(t => t.FindAncestorOfType<ListBoxItem>() != null).Cast<Control>().ToList(),
        }.Select(rule => rule()).FirstOrDefault(list => list.Count > 0)
            ?? throw new DevCommandException($"no visible control with AutomationId, Name or text '{id}'" + (window == null ? "" : $" in {window}"));
        matches = hits.Count;
        if (index < 0 || index >= hits.Count) throw new DevCommandException($"index {index} is out of range: '{id}' has {hits.Count} match(es)");
        return hits[index];
    }

    private object Click(string id, string button, string? window = null, int index = 0)
    {
        var control = FindControl(id, window, index, out var matches);
        if (button != "left")
        {
            if (button == "right") control.RaiseEvent(new ContextRequestedEventArgs());
            else DoubleTap(control);
            return new { clicked = id, type = control.GetType().Name, matches };
        }
        // Found by its label: the thing to click is the row or button around it.
        if (control is TextBlock)
            control = control.GetVisualAncestors().OfType<Control>().FirstOrDefault(IsInteractive) ?? control;
        RefuseDestructiveClick(control, id);
        var peer = ControlAutomationPeer.CreatePeerForElement(control);
        if (peer is IInvokeProvider invoke) invoke.Invoke();
        else if (peer is IToggleProvider toggle) toggle.Toggle();
        else if (peer is ISelectionItemProvider item) item.Select(); // tabs and list items
        else if (control is ICommandSource { Command: { } cmd } source && cmd.CanExecute(source.CommandParameter)) cmd.Execute(source.CommandParameter);
        else throw new DevCommandException($"'{id}' ({control.GetType().Name}) is not clickable");
        return new { clicked = id, type = control.GetType().Name, matches };
    }

    private static object Scroll(string id, double? delta, bool intoView, string? window = null, int index = 0)
    {
        var control = FindControl(id, window, index);
        if (intoView && delta == null) { control.BringIntoView(); return new { broughtIntoView = id }; }
        var viewer = control as ScrollViewer
            ?? control.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault()
            ?? control.FindAncestorOfType<ScrollViewer>()
            ?? throw new DevCommandException($"'{id}' has no ScrollViewer");
        var maxY = Math.Max(0, viewer.Extent.Height - viewer.Viewport.Height);
        viewer.Offset = new Vector(viewer.Offset.X, Math.Clamp(viewer.Offset.Y + (delta ?? 0), 0, maxY));
        if (intoView) control.BringIntoView();
        return new { offsetY = viewer.Offset.Y, maxY };
    }

    /// <summary>
    /// Raises KeyDown then KeyUp on the focused element of a window (or the window itself). Both are routed
    /// events with tunnel + bubble routing, so window tunnel handlers, the focused control and the window's
    /// bubbling handler all see them in the same order as real input. Modifier keys are not sent separately.
    /// </summary>
    private static object PressKey(KeyGesture gesture, string? windowName, string? focusId)
    {
        var window = windowName == null ? MainWindow() : FindWindow(windowName);
        if (window == null) throw new DevCommandException(windowName == null ? "no main window" : $"no open window '{windowName}' (type name or title)");
        if (focusId != null)
        {
            // A list is not focusable itself; its first focusable item (e.g. a ListBoxItem) is.
            var control = FindControl(focusId);
            var focusable = control.GetSelfAndVisualDescendants().OfType<InputElement>().FirstOrDefault(c => c.Focusable && c.IsEffectivelyVisible);
            if (focusable?.Focus(NavigationMethod.Tab) != true) throw new DevCommandException($"'{focusId}' cannot take focus");
        }
        var target = window.FocusManager?.GetFocusedElement() is Interactive f && TopLevel.GetTopLevel(f as Visual) == window ? f : window;
        var down = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = gesture.Key, KeyModifiers = gesture.KeyModifiers, Source = target };
        target.RaiseEvent(down);
        target.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = gesture.Key, KeyModifiers = gesture.KeyModifiers, Source = target });
        return new { gesture = Keymap.Format(gesture), window = window.GetType().Name, target = target.GetType().Name, targetName = (target as Control)?.Name, targetTip = target is Control c ? ToolTip.GetTip(c)?.ToString() : null, handled = down.Handled };
    }

    /// <summary>Default: data dir/dev-screenshots/&lt;timestamp&gt;.png. Restricted paths must sit under the data dir or temp.</summary>
    public static string ResolveScreenshotPath(string? requested, bool restrict)
    {
        var path = string.IsNullOrWhiteSpace(requested)
            ? Path.Combine(NullWavePaths.DataDir, "dev-screenshots", $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}.png")
            : Path.GetFullPath(requested);
        if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) throw new DevCommandException("screenshot path must end in .png");
        if (restrict && !IsUnder(path, NullWavePaths.DataDir) && !IsUnder(path, Path.GetTempPath()))
            throw new DevCommandException("screenshot path must be under the data dir or the temp dir");
        return path;
    }

    private static bool IsUnder(string path, string dir)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dir)) + Path.DirectorySeparatorChar;
        return Path.GetFullPath(path).StartsWith(root, StringComparison.OrdinalIgnoreCase);
    }

    /// <param name="requestedScale">Pixels per layout unit, 1 to 3 (sharp pictures for the website); default the scale of the screen.</param>
    internal static object Screenshot(string path, string? windowName, double? requestedScale = null)
    {
        // "Popup" is the newest open flyout, menu or dropdown: they are separate top levels that a window screenshot leaves out.
        TopLevel? window = string.Equals(windowName, "Popup", StringComparison.OrdinalIgnoreCase)
            ? OpenPopups().LastOrDefault()
            : windowName == null ? MainWindow() : FindWindow(windowName);
        if (window == null) throw new DevCommandException(windowName == null ? "no main window" : $"no open window '{windowName}' (type name or title, or \"Popup\" for the open flyout)");
        var scale = requestedScale is { } s ? Math.Clamp(s, 1, 3) : window.RenderScaling;
        var size = new PixelSize(Math.Max(1, (int)(window.Bounds.Width * scale)), Math.Max(1, (int)(window.Bounds.Height * scale)));
        using var bitmap = new RenderTargetBitmap(size, new Vector(96 * scale, 96 * scale));
        bitmap.Render(window);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using (var file = File.Create(path)) bitmap.Save(file, PngBitmapEncoderOptions.Default);
        return new { path, width = size.Width, height = size.Height, window = window.GetType().Name };
    }

    private static object Logs(int lines, LogEventLevel? level)
    {
        // shortcut: the in-app sink keeps the last InAppLogSink.MaxBufferedLines lines; tail the log file if more history is needed.
        var entries = InAppLogSink.GetEntries().Where(e => level == null || e.Level >= level).ToList();
        return new { lines = entries.Skip(Math.Max(0, entries.Count - lines)).Select(e => e.Line).ToArray(), buffered = InAppLogSink.MaxBufferedLines };
    }

    /// <summary>Waits until a Background-priority post runs twice in a row with nothing newer queued in between.</summary>
    public static async Task<object?> WaitIdleAsync(TimeSpan timeout, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < timeout)
        {
            ct.ThrowIfCancellationRequested();
            var t0 = sw.ElapsedMilliseconds;
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            // No busy flag exists for maintenance/backfill, so "idle" means the UI queue drains quickly.
            if (sw.ElapsedMilliseconds - t0 < 50) return new { idle = true, waitedMs = sw.ElapsedMilliseconds };
            await Task.Delay(50, ct);
        }
        return new { idle = false, waitedMs = sw.ElapsedMilliseconds };
    }

    // ---- settings reflection (pure; unit-tested on a fake object) ----------------------

    /// <summary>True for settings that may hold a key, password or proxy address. Their values are never shown or changed here.</summary>
    public static bool IsSecretSetting(string name) =>
        name != "ProxyMode" &&
        (DiagnosticsRedactor.IsSecretName(name) ||
         new[] { "Key", "Secret", "Token", "Password", "Proxy" }.Any(w => name.Contains(w, StringComparison.OrdinalIgnoreCase)));

    private static bool IsSimple(Type t)
    {
        t = Nullable.GetUnderlyingType(t) ?? t;
        return t == typeof(bool) || t == typeof(int) || t == typeof(double) || t == typeof(float) || t == typeof(string) || t.IsEnum;
    }

    private static IEnumerable<PropertyInfo> SettingProperties(object target) =>
        target.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.CanWrite && p.GetMethod!.IsPublic && p.SetMethod!.IsPublic
                        && p.GetIndexParameters().Length == 0 && IsSimple(p.PropertyType))
            .OrderBy(p => p.Name, StringComparer.Ordinal);

    private static PropertyInfo SettingProperty(object target, string name) =>
        SettingProperties(target).FirstOrDefault(p => p.Name == name)
        ?? throw new DevCommandException($"no settable simple property '{name}' (see list_settings)");

    private static string TypeName(Type t)
    {
        var u = Nullable.GetUnderlyingType(t);
        return u != null ? TypeName(u) + "?" : t.IsEnum ? "enum:" + t.Name : t.Name.ToLowerInvariant() switch { "boolean" => "bool", "int32" => "int", "single" => "float", var n => n };
    }

    private static object? Plain(object? value) => value is Enum e ? e.ToString() : value;

    /// <summary>Every simple setting with its type, value and choices; secret values show as "&lt;hidden&gt;".</summary>
    public static object ListSettings(object target) =>
        SettingProperties(target).Select(p => new
        {
            name = p.Name,
            type = TypeName(p.PropertyType),
            value = IsSecretSetting(p.Name) ? "<hidden>" : Plain(p.GetValue(target)),
            options = (Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType) is { IsEnum: true } et ? Enum.GetNames(et) : null,
        }).ToArray();

    private static string RequireSettingName(JsonElement args)
    {
        var name = Str(args, "name") ?? throw new DevCommandException("missing \"name\"");
        if (IsSecretSetting(name)) throw new DevCommandException($"refused: '{name}' looks like a secret");
        return name;
    }

    /// <summary>One setting by name; refuses secret ones.</summary>
    public static object GetSetting(object target, string name)
    {
        if (IsSecretSetting(name)) throw new DevCommandException($"refused: '{name}' looks like a secret");
        var p = SettingProperty(target, name);
        return new { name, type = TypeName(p.PropertyType), value = Plain(p.GetValue(target)) };
    }

    /// <summary>Sets through the real property setter, so the same logic runs as the UI control.</summary>
    public static object SetSetting(object target, string name, JsonElement value)
    {
        if (IsSecretSetting(name)) throw new DevCommandException($"refused: '{name}' looks like a secret");
        var p = SettingProperty(target, name);
        p.SetValue(target, ConvertJson(value, p.PropertyType, name));
        return new { name, value = Plain(p.GetValue(target)) };
    }

    /// <summary>Turns a JSON value into the type of the setting, or throws with a readable reason.</summary>
    public static object? ConvertJson(JsonElement value, Type type, string name = "value")
    {
        var underlying = Nullable.GetUnderlyingType(type);
        if (value.ValueKind == JsonValueKind.Null)
        {
            if (underlying != null || !type.IsValueType) return null;
            throw new DevCommandException($"'{name}' cannot be null");
        }
        var t = underlying ?? type;
        try
        {
            if (t == typeof(bool) && value.ValueKind is JsonValueKind.True or JsonValueKind.False) return value.GetBoolean();
            if (t == typeof(int) && value.ValueKind == JsonValueKind.Number) return value.GetInt32();
            if (t == typeof(double) && value.ValueKind == JsonValueKind.Number) return value.GetDouble();
            if (t == typeof(float) && value.ValueKind == JsonValueKind.Number) return value.GetSingle();
            // A value wrapped in quotes twice ("\"Light\"") is a client mistake, and would be saved with the quotes in it.
            if (t == typeof(string) && value.ValueKind == JsonValueKind.String)
                return value.GetString() is { Length: >= 2 } s && s[0] == '"' && s[^1] == '"' ? s[1..^1] : value.GetString();
            if (t.IsEnum && value.ValueKind == JsonValueKind.String && Enum.TryParse(t, value.GetString(), true, out var e) && Enum.IsDefined(t, e!)) return e;
            if (t.IsEnum && value.ValueKind == JsonValueKind.Number && Enum.IsDefined(t, value.GetInt32())) return Enum.ToObject(t, value.GetInt32());
        }
        catch (FormatException) { /* falls through to the type error */ }
        throw new DevCommandException($"'{name}' expects {TypeName(type)}, got {value.ValueKind} {Truncate(value.ToString(), 50)}");
    }

    // ---- arg helpers -------------------------------------------------------------------

    private static string? Str(JsonElement args, string name) =>
        args.ValueKind == JsonValueKind.Object && args.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static double? Num(JsonElement args, string name) =>
        args.ValueKind == JsonValueKind.Object && args.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;

    private static int Limit(JsonElement args, int fallback) => Math.Clamp((int)(Num(args, "limit") ?? fallback), 1, 1000);

    private static object? JsonToPlain(JsonElement v) => v.ValueKind switch
    {
        JsonValueKind.String => v.GetString(),
        JsonValueKind.Number => v.TryGetInt32(out var i) ? i : v.GetDouble(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Null => null,
        _ => throw new DevCommandException("parameter must be a string, number, bool or null"),
    };

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max] + $"...({s.Length} chars)";
}
