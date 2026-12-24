using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Material.Icons;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.P2P;
using NullWave.ViewModels.Settings;

namespace NullWave.Views.Dialogs;

/// <summary>Remote control for the player of one paired device. Asks every 2 seconds what is playing, only while it is open.</summary>
public partial class RemoteWindow : Window
{
    private readonly DevicesViewModel? _devices;
    private readonly PairedDevice? _device;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly DispatcherTimer _volumeLater = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private bool _asking, _showing, _sending;

    public RemoteWindow() => InitializeComponent();   // the designer

    public RemoteWindow(DevicesViewModel devices, PairedDevice device) : this()
    {
        (_devices, _device) = (devices, device);
        Title = string.Format(L("Remote_Title"), device.Name);
        Display(null);
        _timer.Tick += (_, _) => _ = AskAsync();
        _volumeLater.Tick += (_, _) => { if (_sending) return; _volumeLater.Stop(); _ = SendAsync(PeerProtocol.Volume, (int)VolumeSlider.Value); };
        // A drag makes many steps; only where it rests is sent, after the command before it.
        VolumeSlider.ValueChanged += (_, _) => { if (!_showing) { _volumeLater.Stop(); _volumeLater.Start(); } };
        Opened += (_, _) => { _timer.Start(); _ = AskAsync(); };
        Closed += (_, _) => { _timer.Stop(); _volumeLater.Stop(); };
    }

    private static string L(string key) => LocalizationService.Instance[key];

    private async Task AskAsync()
    {
        if (_asking || _sending || _devices == null) return; // a slow answer must not pile up
        _asking = true;
        try
        {
            var now = await _devices.GetNowAsync(_device!);
            Display(now);
            if (now == null) StatusText.Text = L("Remote_NotAllowed");
            else if (StatusText.Text == L("Remote_Offline") || StatusText.Text == L("Remote_NotAllowed")) StatusText.Text = "";
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or OperationCanceledException)
        {
            Display(null);
            StatusText.Text = L("Remote_Offline");
        }
        finally { _asking = false; }
    }

    private void Display(PeerNow? now)
    {
        _showing = true;
        SongTitle.Text = now == null ? _device?.Name : now.Title ?? L("Remote_Nothing");
        SongArtist.Text = now?.Artist;
        TimeRow.IsVisible = now is { Seconds: > 0 };
        Progress.Maximum = Math.Max(1, now?.Seconds ?? 1);
        Progress.Value = now?.Position ?? 0;
        Elapsed.Text = DurationFormatter.Format(TimeSpan.FromSeconds(now?.Position ?? 0));
        Total.Text = DurationFormatter.Format(TimeSpan.FromSeconds(now?.Seconds ?? 0));
        Buttons.IsEnabled = now != null && now.Control != DeviceAccess.ReadOnly;
        VolumeRow.IsVisible = now?.Control == DeviceAccess.Full;
        if (!_volumeLater.IsEnabled && now != null) VolumeSlider.Value = now.Volume;
        PlayIcon.Kind = now?.Playing == true ? MaterialIconKind.Pause : MaterialIconKind.Play;
        PlayButton.Tag = now?.Playing == true ? "pause" : "play";
        AutomationProperties.SetName(PlayButton, L(now?.Playing == true ? "Remote_Pause" : "Remote_Play"));
        NextList.ItemsSource = now?.Next;
        NextPanel.IsVisible = now?.Next is { Length: > 0 };
        _showing = false;
    }

    private void OnCommand(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string command }) _ = SendAsync(command);
    }

    private async Task SendAsync(string command, int? volume = null)
    {
        if (_sending || _devices == null) return;
        _sending = true;
        if (volume == null) { Buttons.IsEnabled = false; StatusText.Text = L("Remote_Sending"); }
        try
        {
            StatusText.Text = await _devices.SendCommandAsync(_device!, command, volume) switch
            {
                RemoteResult.Done => "",
                RemoteResult.Denied => L("Remote_Denied"),
                _ => L("Remote_Offline"),
            };
        }
        finally { _sending = false; }
        await AskAsync();
    }
}
