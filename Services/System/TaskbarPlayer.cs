using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using NullWave.Helpers;
using NullWave.Services.Plugins.Store;
using NullWave.ViewModels;
using Serilog;

namespace NullWave.Services;

/// <summary>
/// Everything the small program shows. Song: the id, to see a change; Cover null = a note; Colour: of the cover, if it has one; Accent: of the line, null = as the text;
/// Progress below 0 = no line; Length in seconds; At: 0 = left end, 1 = right end; Announce: a new song may open the small window for Seconds;
/// Lyric: null = not wanted; Card: null = no card on the desktop.
/// </summary>
internal sealed record TaskbarPlayerState(string? Song, string Title, string Artist, string? Cover, string? Colour, string? Accent, bool Playing, double Progress, double Length,
    bool Favorite, bool Shown, double At, TaskbarLooks Looks, string? UpNext, bool Announce, int Seconds, double Volume, TaskbarLyric? Lyric, TaskbarCard? Card, TaskbarTexts Texts);

/// <summary>What the user chose; the words are in SettingsViewModel.Taskbar.cs.</summary>
internal sealed record TaskbarLooks(string Cover, string Buttons, string Line, string Back, int Width, bool Artist, bool Scroll, string Motion, bool Hover, string Screen);

/// <summary>The card on the desktop. X and Y: its upper left corner in real pixels, null = the small program chooses.</summary>
internal sealed record TaskbarCard(double? X, double? Y, string Size, string Back, bool Locked);

/// <summary>The words that are sung now; empty = nothing just now. Line: its number, so that the same words twice are seen as two. Seconds: until the next line, 0 = nothing follows.</summary>
internal sealed record TaskbarLyric(string Text, int Line, double Seconds);

internal sealed record TaskbarTexts(string Previous, string PlayPause, string Next, string Favorite, string Open, string UpNext, string Volume);

/// <summary>
/// The player in the Windows taskbar. The window belongs to a small program of its own (taskbar/NullWave.Taskbar): a window
/// inside the taskbar shares its input with Explorer, so a hanging NullWave would stop the taskbar. This class starts that
/// program while the setting is on, sends it the song and does what is clicked. Call it on the UI thread.
/// </summary>
internal sealed class TaskbarPlayer : IDisposable
{
    private const int MostStarts = 3; // in a run; then something is wrong on this PC and trying on helps nobody
    private static readonly Dictionary<string, string> NoVariables = [];

    private readonly MainViewModel _vm;
    private readonly Action _open, _menu;
    private readonly string _exe = Path.Combine(AppContext.BaseDirectory, "taskbar", "NullWave.Taskbar.exe");
    private Channel<TaskbarPlayerState> _states = NewestOnly();
    private TaskbarPlayerState? _last;
    private CancellationTokenSource? _stop;

    public static bool IsAvailable => OperatingSystem.IsWindows() && DevMode.ShowFutureFeatures;

    public TaskbarPlayer(MainViewModel vm, Action open, Action menu)
    {
        (_vm, _open, _menu) = (vm, open, menu);
        _vm.Player.PropertyChanged += OnPlayerChanged;
        _vm.Settings.PropertyChanged += OnSettingsChanged;
        _vm.Lyrics.PropertyChanged += OnLyricsChanged;
        LocalizationService.Instance.PropertyChanged += OnLanguageChanged;
        ThemeService.Instance.PropertyChanged += OnThemeChanged;
        if (_windows != null) _windows.ColorValuesChanged += OnWindowsColoursChanged;
        Update();
    }

    internal static bool ShouldShow(bool hasSong, bool playing, bool hidePaused, TimeSpan stoppedFor) =>
        hasSong && (playing || !hidePaused || stoppedFor < SongChange);

    /// <summary>A change of song passes through "stopped"; hiding at once would take the player away and bring it back each time.</summary>
    private static readonly TimeSpan SongChange = TimeSpan.FromSeconds(1.5);
    private bool _wasPlaying;
    private DateTime _stoppedAt; // long ago: a paused song at the start is not shown for a moment

    /// <summary>Steps of two points on a line of 300, or of a second in long ones: about one message a second instead of one per tick of the player.</summary>
    internal static double Line(float position, bool radio, double seconds)
    {
        var steps = Math.Max(150, seconds);
        return radio ? -1 : Math.Round(Math.Clamp(position, 0f, 1f) * steps) / steps;
    }

    private static Channel<TaskbarPlayerState> NewestOnly() =>
        Channel.CreateBounded<TaskbarPlayerState>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropOldest });

    private void OnPlayerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PlayerViewModel.CurrentTrack) or nameof(PlayerViewModel.CurrentTrackDisplay) or nameof(PlayerViewModel.CurrentArtistOrNowPlayingDisplay)
            or nameof(PlayerViewModel.AlbumArtPath) or nameof(PlayerViewModel.IsPlaying) or nameof(PlayerViewModel.Position) or nameof(PlayerViewModel.IsCurrentFavorite) or nameof(PlayerViewModel.Volume)) UpdateSoon();
    }

    private void OnLyricsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LyricsViewModel.CurrentIndex) && _vm.Lyrics.IsShownInTaskbar) UpdateSoon();
    }

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is { } name && (name.StartsWith(nameof(SettingsViewModel.TaskbarPlayer)) || name.StartsWith(nameof(SettingsViewModel.SongWindow)) || name.StartsWith(nameof(SettingsViewModel.DesktopCard)))) UpdateSoon();
    }

    private void OnLanguageChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LocalizationService.Version)) UpdateSoon();
    }

    private void OnThemeChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ThemeService.Accent)) UpdateSoon();
    }

    private readonly IPlatformSettings? _windows = Application.Current?.PlatformSettings;
    private void OnWindowsColoursChanged(object? sender, PlatformColorValues e) => UpdateSoon();

    /// <summary>The colour of the line for the choice in the settings; null = as the text. A cover without a colour, or not looked at yet, gives NullWave's.</summary>
    internal static string? LineColour(string choice, string? cover, string nullWave, string? windows) => choice switch
    {
        "cover" => cover ?? nullWave,
        "windows" => windows,
        "plain" => null,
        _ => nullWave,
    };

    private static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    private void UpdateSoon() => Dispatcher.UIThread.Post(Update);

    private bool _disposed;

    private void Update()
    {
        if (_disposed) return;
        _vm.Lyrics.IsShownInTaskbar = _vm.Settings.TaskbarPlayerLyrics && (_vm.Settings.TaskbarPlayer || _vm.Settings.DesktopCard);
        if (!_vm.Settings.TaskbarPlayer && !_vm.Settings.SongWindow && !_vm.Settings.DesktopCard) { Stop(); return; }
        var (player, settings, l) = (_vm.Player, _vm.Settings, LocalizationService.Instance);
        if (_wasPlaying && !player.IsPlaying)
        {
            _stoppedAt = DateTime.UtcNow;
            DispatcherTimer.RunOnce(Update, SongChange + TimeSpan.FromMilliseconds(100));
        }
        _wasPlaying = player.IsPlaying;
        var seconds = Math.Round(player.TrackDuration.TotalSeconds);
        if (player.AlbumArtPath != _colourOf) _ = FindColourAsync(player.AlbumArtPath);
        var song = player.CurrentTrack?.Id.ToString();
        if (song != _song) (_song, _upNext) = (song, settings.SongWindow && player.NextUp is { } next ? next.Title : null); // asked once: the list is long
        var state = new TaskbarPlayerState(song, player.CurrentTrackDisplay, player.CurrentArtistOrNowPlayingDisplay, player.AlbumArtPath, _colour,
            LineColour(settings.TaskbarLineColour, _colour, Hex(ThemeService.Instance.Accent), _windows is { } w ? Hex(w.GetColorValues().AccentColor1) : null),
            player.IsPlaying, Line(player.Position, player.IsRadio, seconds), seconds, player.IsCurrentFavorite,
            settings.TaskbarPlayer && ShouldShow(player.CurrentTrack != null, player.IsPlaying, settings.TaskbarPlayerHidePaused, DateTime.UtcNow - _stoppedAt),
            settings.TaskbarPlayerAt, settings.TaskbarLooks, _upNext, settings.SongWindow && !IsInFront(), settings.SongWindowSeconds,
            Math.Round(player.Volume, 2), _vm.Lyrics.IsShownInTaskbar ? new(_vm.Lyrics.SungLine ?? "", _vm.Lyrics.CurrentIndex, _vm.Lyrics.SungSeconds) : null, settings.TaskbarCard,
            new(l["Tray_Previous"], l[player.IsPlaying ? "Remote_Pause" : "Tray_Play"], l["Tray_Next"], l[player.IsCurrentFavorite ? "ContextMenu_RemoveFavorite" : "ContextMenu_AddFavorite"], l["Tray_Show"], l["Remote_UpNext"], l["Remote_Volume"]));
        if (state == _last) return;
        _last = state;
        _states.Writer.TryWrite(state);
        if (_stop != null) return;
        _stop = new CancellationTokenSource();
        var (states, stop) = (_states.Reader, _stop.Token);
        _ = Task.Run(() => RunAsync(states, stop)); // not on the UI thread: a busy NullWave must go on reading what the small program says
    }

    private string? _song, _upNext;

    /// <summary>The user works in NullWave now and sees the new song there. Asked from Windows: Avalonia's IsActive was seen true with Explorer in front.</summary>
    private static bool IsInFront()
    {
        _ = GetWindowThreadProcessId(GetForegroundWindow(), out var process);
        return process == Environment.ProcessId;
    }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out int process);

    private string? _colourOf, _colour;

    /// <summary>The main colour of the cover, as the accent that follows the music. The old one stays until the new one is known.</summary>
    private async Task FindColourAsync(string? cover)
    {
        _colourOf = cover;
        var found = cover == null ? null : await Task.Run(() => WallpaperService.SamplePixels(cover) is { } pixels ? WallpaperRules.DominantColor(pixels) : null);
        if (_colourOf != cover) return; // the next song was faster
        _colour = found is { } c ? Hex(Color.FromRgb(c.R, c.G, c.B)) : null;
        UpdateSoon();
    }

    private void Stop()
    {
        _stop?.Cancel();
        (_stop, _last, _states) = (null, null, NewestOnly());
    }

    private async Task RunAsync(ChannelReader<TaskbarPlayerState> states, CancellationToken stop)
    {
        for (var start = 1; start <= MostStarts && !stop.IsCancellationRequested; start++)
        {
            try { await RunOnceAsync(states, stop); }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { return; }
            catch (Exception ex) when (ex is IOException or Win32Exception or InvalidOperationException or JsonException or InvalidDataException or KeyNotFoundException)
            {
                Log.Warning(ex, "[Taskbar] The taskbar player failed (start {Start} of {Most})", start, MostStarts);
            }
        }
        if (!stop.IsCancellationRequested) Log.Warning("[Taskbar] The taskbar player ended {Most} times and is not started again in this run", MostStarts);
    }

    private async Task RunOnceAsync(ChannelReader<TaskbarPlayerState> states, CancellationToken stop)
    {
        var folder = Path.GetDirectoryName(_exe)!;
        using var program = PlainChildProcess.Start(new LaunchSpec(_exe, [Environment.ProcessId.ToString()], folder, folder, "", NoVariables),
            ChildLauncher.ChildEnvironment(NoVariables));
        using var ended = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var pipe = new PluginPipe(program.Output, program.Input);
        var problems = LogProblemsAsync(program.Error);
        var sending = SendAsync(pipe, states, ended.Token);
        try
        {
            while (await pipe.ReadAsync().WaitAsync(stop) is { } message)
            {
                var what = message.GetProperty("do").GetString();
                double Number(string name) => message.TryGetProperty(name, out var n) ? n.GetDouble() : 0;
                var (number, x, y) = (Number("by") + Number("at"), Number("x"), Number("y")); // a message has "by", "at", or "x" and "y"
                Dispatcher.UIThread.Post(() => { if (what == "place") _vm.Settings.PlaceDesktopCard(x, y); else Do(what, number); });
            }
        }
        finally
        {
            ended.Cancel();
            try { await sending; } catch (Exception ex) when (ex is OperationCanceledException or IOException) { }
            try
            {
                program.Input.Close(); // it takes its window away and ends by itself
                await program.WaitForExitAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(3));
                await problems;
            }
            catch (Exception ex) when (ex is TimeoutException or IOException) { program.Kill(); }
        }
    }

    private async Task SendAsync(PluginPipe pipe, ChannelReader<TaskbarPlayerState> states, CancellationToken ct)
    {
        if (_last is { } now) await pipe.WriteAsync(now); // a program that was started again knows nothing yet
        await foreach (var state in states.ReadAllAsync(ct)) await pipe.WriteAsync(state);
    }

    private static async Task LogProblemsAsync(Stream errors)
    {
        using var reader = new StreamReader(errors);
        while (await reader.ReadLineAsync() is { } line) Log.Debug("[Taskbar] {Problem}", line);
    }

    private void Do(string? what, double number)
    {
        if (_disposed) return;
        var player = _vm.Player;
        switch (what)
        {
            case "open": _open(); break;
            case "menu": _menu(); break;
            case "volume": player.Volume = Math.Clamp(player.Volume + (float)(number * 0.05), 0f, 1f); break;
            case "move": _vm.Settings.TaskbarPlayerAt = number; break;
            case "seek": player.SeekTo((float)Math.Clamp(number, 0, 1)); break;
            case "previous" or "playPause" or "next" or "favorite":
                var command = what switch { "previous" => player.PreviousTrackCommand, "next" => player.NextTrackCommand, "favorite" => player.ToggleCurrentFavoriteCommand, _ => player.PlayPauseCommand };
                if (command.CanExecute(null)) command.Execute(null);
                break;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _vm.Player.PropertyChanged -= OnPlayerChanged;
        _vm.Settings.PropertyChanged -= OnSettingsChanged;
        _vm.Lyrics.PropertyChanged -= OnLyricsChanged;
        LocalizationService.Instance.PropertyChanged -= OnLanguageChanged;
        ThemeService.Instance.PropertyChanged -= OnThemeChanged;
        if (_windows != null) _windows.ColorValuesChanged -= OnWindowsColoursChanged;
        Stop();
    }
}