using System;
using Avalonia.Controls;
using Avalonia.Threading;
using NullWave.Helpers.Imaging;
using NullWave.ViewModels;

namespace NullWave.Services;

/// <summary>The icon next to the clock: what is playing or downloading, play/pause, next, open and quit.</summary>
public sealed class TrayService : IDisposable
{
    private readonly MainViewModel _vm;
    private readonly Action _show, _quit;
    private readonly TrayIcon _icon;
    private (int Done, int Total)? _list;

    public TrayService(MainViewModel vm, Action show, Action quit)
    {
        _vm = vm;
        _show = show;
        _quit = quit;
        _icon = new TrayIcon { IsVisible = false };
        _icon.Clicked += (_, _) => _show();
        // Off the UI thread and several times a second: only the counts are kept, the text is written on the UI thread.
        _vm.Downloads.PlaylistBatchProgress += OnListProgress;
        _vm.Downloads.PlaylistBatchCompleted += OnListDone;
        _vm.Downloads.DownloadCompleted += OnChanged;
        _vm.Downloads.BecameIdle += UpdateTextSoon;
        _vm.Player.PropertyChanged += OnPlayerChanged;
    }

    public bool IsVisible
    {
        get => _icon.IsVisible;
        set
        {
            if (value)
            {
                // Built on each showing, so the language and the accent are the current ones.
                _icon.Icon = AppIcon.Build();
                _icon.Menu = BuildMenu();
                UpdateText();
            }
            _icon.IsVisible = value;
        }
    }

    private NativeMenu BuildMenu()
    {
        var l = LocalizationService.Instance;
        NativeMenuItem Item(string key, Action run)
        {
            var item = new NativeMenuItem(l[key]);
            item.Click += (_, _) => run();
            return item;
        }
        return new NativeMenu
        {
            Items =
            {
                Item("Tray_Show", _show),
                new NativeMenuItemSeparator(),
                Item("Tray_PlayPause", () => _vm.Player.PlayPauseCommand.Execute(null)),
                Item("Tray_Next", () => _vm.Player.NextTrackCommand.Execute(null)),
                new NativeMenuItemSeparator(),
                Item("Tray_Quit", _quit)
            }
        };
    }

    private void OnListProgress(int done, int total, int skipped) { _list = (done + skipped, total); UpdateTextSoon(); }
    private void OnListDone(int done, int failed, int skipped) { _list = null; UpdateTextSoon(); }
    private void OnChanged(string id, string path, bool interactive) => UpdateTextSoon();
    private void OnPlayerChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PlayerViewModel.CurrentTrack) or nameof(PlayerViewModel.IsPlaying)) UpdateTextSoon();
    }

    private void UpdateTextSoon() => Dispatcher.UIThread.Post(UpdateText);

    private void UpdateText()
    {
        var l = LocalizationService.Instance;
        var text = "NullWave";
        if (_vm.Player is { IsPlaying: true, CurrentTrack: { } track }) text = $"{track.Artist} - {track.Title}";
        if (_vm.Downloads.IsBusy)
            text += "\n" + (_list is { } p ? string.Format(l["Tray_DownloadingCount"], p.Done, p.Total) : l["Tray_Downloading"]);
        _icon.ToolTipText = text.Length > 120 ? text[..120] : text; // Windows takes 127 characters
    }

    public void Dispose()
    {
        _vm.Downloads.PlaylistBatchProgress -= OnListProgress;
        _vm.Downloads.PlaylistBatchCompleted -= OnListDone;
        _vm.Downloads.DownloadCompleted -= OnChanged;
        _vm.Downloads.BecameIdle -= UpdateTextSoon;
        _vm.Player.PropertyChanged -= OnPlayerChanged;
        _icon.Dispose();
    }
}
