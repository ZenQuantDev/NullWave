using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using NullWave.Helpers.Imaging;
using NullWave.Models;
using NullWave.ViewModels;

namespace NullWave.Services;

/// <summary>The icon next to the clock: what is playing or downloading, the player buttons, open and quit.</summary>
public sealed class TrayService : IDisposable
{
    private readonly MainViewModel _vm;
    private readonly Action _show, _quit;
    private readonly TrayIcon _icon;
    private readonly IDisposable? _windowsMenu;
    private readonly ConcurrentDictionary<PlaylistImport, (int Done, int Total)> _lists = new(); // several can run at once

    public TrayService(MainViewModel vm, Action show, Action quit)
    {
        _vm = vm;
        _show = show;
        _quit = quit;
        _icon = new TrayIcon { IsVisible = false };
        _icon.Clicked += (_, _) => _show();
        // Avalonia only gives an icon to the system when it is in the application's list.
        if (Application.Current is { } app) TrayIcon.SetIcons(app, [_icon]);
        if (OperatingSystem.IsWindows()) _windowsMenu = new WindowsTrayMenu(Entries);
        // Off the UI thread and several times a second: only the counts are kept, the text is written on the UI thread.
        _vm.Downloads.PlaylistBatchProgress += OnListProgress;
        _vm.Downloads.PlaylistBatchCompleted += OnListDone;
        _vm.Downloads.DownloadCompleted += OnChanged;
        _vm.Downloads.BecameIdle += UpdateSoon;
        _vm.Player.PropertyChanged += OnPlayerChanged;
        LocalizationService.Instance.PropertyChanged += OnLanguageChanged;
    }

    /// <summary>The same menu at the mouse pointer, for the player in the Windows taskbar.</summary>
    public void ShowMenu()
    {
        if (OperatingSystem.IsWindows()) (_windowsMenu as WindowsTrayMenu)?.Show();
    }

    public bool IsVisible
    {
        get => _icon.IsVisible;
        set
        {
            if (value) _icon.Icon = AppIcon.Build(); // on each showing, so the accent is the current one
            _icon.IsVisible = value;
            Update();
        }
    }

    private IReadOnlyList<TrayEntry> Entries()
    {
        var l = LocalizationService.Instance;
        var player = _vm.Player;
        var entries = new List<TrayEntry>();
        if (SongText() is { } song) entries.Add(new(Shorten(song, 60)));
        if (DownloadText() is { } downloads) entries.Add(new(downloads));
        if (entries.Count > 0) entries.Add(new());
        entries.Add(new(l[player.IsPlaying ? "Tray_Pause" : "Tray_Play"], () => player.PlayPauseCommand.Execute(null)));
        entries.Add(new(l["Tray_Next"], () => player.NextTrackCommand.Execute(null)));
        entries.Add(new(l["Tray_Previous"], () => player.PreviousTrackCommand.Execute(null)));
        if (player.CurrentTrack != null)
            entries.Add(new(l["Tray_Favorite"], () => { player.ToggleCurrentFavoriteCommand.Execute(null); Update(); }, player.IsCurrentFavorite));
        entries.Add(new());
        entries.Add(new(l["Tray_Show"], _show));
        entries.Add(new(l["Tray_Quit"], _quit));
        return entries;
    }

    /// <summary>The same menu for Linux, and for Windows when <see cref="WindowsTrayMenu"/> cannot take the click.</summary>
    private NativeMenu BuildMenu()
    {
        var menu = new NativeMenu();
        foreach (var (text, run, isChecked) in Entries())
        {
            if (text == null) { menu.Items.Add(new NativeMenuItemSeparator()); continue; }
            var item = new NativeMenuItem(text.Replace("_", "__")) { IsEnabled = run != null };
            if (isChecked is { } on) { item.ToggleType = MenuItemToggleType.CheckBox; item.IsChecked = on; }
            item.Click += (_, _) => run?.Invoke();
            menu.Items.Add(item);
        }
        return menu;
    }

    private string? SongText()
    {
        if (_vm.Player is not { CurrentTrack: { } track } player) return null;
        var song = player.HasNowPlaying ? player.NowPlayingDisplay : string.IsNullOrWhiteSpace(track.Artist) ? track.Title : $"{track.Artist} - {track.Title}";
        return player.IsPlaying ? song : string.Format(LocalizationService.Instance["Tray_Paused"], song);
    }

    private string? DownloadText()
    {
        if (!_vm.Downloads.IsBusy) return null;
        var l = LocalizationService.Instance;
        var lists = _lists.Values;
        return lists.Count > 0 ? string.Format(l["Tray_DownloadingCount"], lists.Sum(p => p.Done), lists.Sum(p => p.Total)) : l["Tray_Downloading"];
    }

    private static string Shorten(string text, int length) => text.Length > length ? text[..(length - 1)] + "…" : text;

    private void OnListProgress(PlaylistImport import, int done, int total, int skipped) { _lists[import] = (done + skipped, total); UpdateSoon(); }
    private void OnListDone(PlaylistImport import, int done, int failed, int skipped) { _lists.TryRemove(import, out _); UpdateSoon(); }
    private void OnChanged(string id, string path, bool interactive) => UpdateSoon();
    private void OnPlayerChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PlayerViewModel.CurrentTrack) or nameof(PlayerViewModel.IsPlaying) or nameof(PlayerViewModel.NowPlayingDisplay)
            or nameof(PlayerViewModel.IsCurrentFavorite)) UpdateSoon();
    }

    private void OnLanguageChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LocalizationService.Version)) UpdateSoon();
    }

    private void UpdateSoon() => Dispatcher.UIThread.Post(Update);

    private void Update()
    {
        if (!_icon.IsVisible) return;
        var text = Shorten(SongText() ?? "NullWave", 80); // Windows takes 127 characters, the download line included
        if (DownloadText() is { } downloads) text += "\n" + downloads;
        _icon.ToolTipText = text;
        _icon.Menu = BuildMenu();
    }

    public void Dispose()
    {
        _vm.Downloads.PlaylistBatchProgress -= OnListProgress;
        _vm.Downloads.PlaylistBatchCompleted -= OnListDone;
        _vm.Downloads.DownloadCompleted -= OnChanged;
        _vm.Downloads.BecameIdle -= UpdateSoon;
        _vm.Player.PropertyChanged -= OnPlayerChanged;
        LocalizationService.Instance.PropertyChanged -= OnLanguageChanged;
        _windowsMenu?.Dispose();
        if (Application.Current is { } app) TrayIcon.SetIcons(app, null);
        _icon.Dispose();
    }
}
