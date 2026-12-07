using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.P2P;
using NullWave.Services.Security;
using Serilog;

namespace NullWave.ViewModels.Settings;

/// <summary>Settings > General > Devices. The listener is off at every start; only the device list is saved.</summary>
public partial class DevicesViewModel : ObservableObject, IDisposable
{
    private readonly PreferencesService _prefs;
    private readonly Func<IdentityService> _identityFactory;
    private IdentityService? _identity;
    private PeerNode? _node;

    /// <summary>Set by MainViewModel; builds this user's profile card.</summary>
    public Func<ProfileSharePayload>? ProfileProvider { get; set; }

    [ObservableProperty] private string _status = string.Empty;
    [ObservableProperty] private string _inviteText = string.Empty;
    [ObservableProperty] private Bitmap? _inviteQr;
    [ObservableProperty] private string _joinText = string.Empty;

    public ObservableCollection<PairedDevice> Devices { get; } = new();
    public bool HasNoDevices => Devices.Count == 0;

    public DevicesViewModel(PreferencesService prefs, Func<IdentityService> identity)
    {
        _prefs = prefs;
        _identityFactory = identity;
        Refresh();
    }

    private static string L(string key) => LocalizationService.Instance[key];
    private static string L(string key, object arg) => string.Format(CultureInfo.CurrentCulture, L(key), arg);

    private IdentityService Identity => _identity ??= _identityFactory();

    private PeerNode Node
    {
        get
        {
            if (_node != null) return _node;
            _node = new PeerNode(Identity, _prefs, BuildProfileAsync);
            _node.DevicePaired += device => Dispatcher.UIThread.Post(() =>
            {
                Refresh();
                ClearInvite(); // single use
                Status = L("Settings_Devices_PairedWith", device.Name);
            });
            return _node;
        }
    }

    private async Task<string> BuildProfileAsync() => await Dispatcher.UIThread.InvokeAsync(() =>
        ProfileShareService.Encode(ProfileProvider?.Invoke() ?? new ProfileSharePayload(), Identity));

    public bool IsPairingAllowed
    {
        get => _node?.IsListening == true;
        set
        {
            if (value == IsPairingAllowed) return;
            try
            {
                if (value)
                {
                    Node.Start(PeerNode.BindAddress());
                    NewInvite();
                }
                else
                {
                    Node.Stop();
                    ClearInvite();
                    Status = string.Empty;
                }
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[Devices] Could not change the listener");
                _node?.Stop();
                ClearInvite();
                Status = L("Settings_Devices_StartFailed", ex.Message);
            }
            OnPropertyChanged();
        }
    }

    [RelayCommand]
    private void NewInvite()
    {
        if (_node?.IsListening != true) return;
        InviteText = _node.CreateInvite().ToString();
        InviteQr = ProfileShareService.GenerateQrBitmap(InviteText, 4);
        Status = L("Settings_Devices_Waiting", (int)PeerNode.InviteLifetime.TotalMinutes);
    }

    [RelayCommand]
    private async Task CopyInviteAsync()
    {
        if (InviteText.Length > 0 && await ClipboardHelper.SetTextAsync(InviteText))
            Status = L("Settings_Devices_Copied");
    }

    [RelayCommand]
    private async Task JoinAsync()
    {
        if (!PairingInvite.TryParse(JoinText, out var invite))
        {
            Status = L("Settings_Devices_BadInvite");
            return;
        }
        try
        {
            Status = L("Settings_Devices_Connecting");
            var (device, profile) = await Node.JoinAsync(invite!);
            JoinText = string.Empty;
            Refresh();
            Status = profile == null
                ? L("Settings_Devices_PairedWith", device.Name)
                : L("Settings_Devices_PairedWithProfile", $"{device.Name} ({PeerProtocol.CleanName(profile.Name)})");
        }
        catch (Exception ex)
        {
            Log.Warning("[Devices] Pairing failed: {Error}", ex.GetType().Name);
            Status = L("Settings_Devices_JoinFailed", ex.Message);
        }
    }

    [RelayCommand]
    private void Remove(PairedDevice? device)
    {
        if (device == null) return;
        Node.Unpair(device.KeyHash);
        Refresh();
    }

    private void ClearInvite()
    {
        InviteText = string.Empty;
        InviteQr = null;
    }

    private void Refresh()
    {
        Devices.Clear();
        foreach (var device in _prefs.Current.PairedDevices) Devices.Add(device);
        OnPropertyChanged(nameof(HasNoDevices));
    }

    public void Dispose() => _node?.Dispose();
}
