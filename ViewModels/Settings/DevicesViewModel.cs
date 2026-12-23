using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Threading;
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

/// <summary>The Devices card in Profile > Sharing. The listener is off at every start; only the device list is saved.</summary>
public partial class DevicesViewModel : ObservableObject, IDisposable
{
    private readonly PreferencesService _prefs;
    private readonly Func<IdentityService> _identityFactory;
    private IdentityService? _identity;
    private PeerNode? _node;

    /// <summary>Set by MainViewModel; builds this user's profile card.</summary>
    public Func<ProfileSharePayload>? ProfileProvider { get; set; }

    /// <summary>Set by MainViewModel; runs a whitelisted remote command (play, pause, next, previous).</summary>
    public Func<string, Task<bool>>? RunCommand { get; set; }

    /// <summary>Per-device access levels need a guest-side remote, which is not built yet; shown in dev mode only.</summary>
    public bool ShowAccess => DevMode.ShowV07Features;
    public DeviceAccess[] AccessLevels { get; } = [DeviceAccess.ReadOnly, DeviceAccess.Ask, DeviceAccess.Full];

    [ObservableProperty] private string _status = string.Empty;
    [ObservableProperty] private string _inviteText = string.Empty;
    [ObservableProperty] private Bitmap? _inviteQr;
    [ObservableProperty] private string _joinText = string.Empty;
    [ObservableProperty] private string _pairPrompt = string.Empty; // the pairing code on either side
    [ObservableProperty] private bool _isAskingToPair; // host: Allow / Deny shown
    private TaskCompletionSource<bool>? _pairAnswer;

    public ObservableCollection<PairedDevice> Devices { get; } = new();
    public bool HasNoDevices => Devices.Count == 0;

    public DevicesViewModel(PreferencesService prefs, Func<IdentityService> identity)
    {
        _prefs = prefs;
        _identityFactory = identity;
        Refresh();
    }

    private static string L(string key) => LocalizationService.Instance[key];
    private static string L(string key, params object[] args) => string.Format(CultureInfo.CurrentCulture, L(key), args);

    private IdentityService Identity => _identity ??= _identityFactory();

    private PeerNode Node
    {
        get
        {
            if (_node != null) return _node;
            _node = new PeerNode(Identity, _prefs, BuildProfileAsync)
            {
                ConfirmPair = AskToPairAsync,
                ConfirmCommand = AskCommandAsync,
                RunCommand = c => RunCommand?.Invoke(c) ?? Task.FromResult(false),
            };
            _node.DevicePaired += device => Dispatcher.UIThread.Post(() =>
            {
                Refresh();
                ClearInvite(); // single use
                Status = L("Settings_Devices_PairedWith", device.Name);
            });
            return _node;
        }
    }

    private async Task<bool> AskToPairAsync(PairRequest request)
    {
        var answer = await Dispatcher.UIThread.InvokeAsync(() =>
        {
            var tcs = _pairAnswer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            PairPrompt = L("Settings_Devices_Confirm", request.Name, request.Code);
            Status = string.Empty;
            IsAskingToPair = true;
            request.Expired.Register(() => Dispatcher.UIThread.Post(() =>
            {
                if (_pairAnswer != tcs) return;
                _pairAnswer = null;
                PairPrompt = string.Empty;
                IsAskingToPair = false;
                tcs.TrySetResult(false); // no answer is a deny; an answer already given is kept
                if (!tcs.Task.Result) // the invite is used up
                {
                    ClearInvite();
                    Status = L("Settings_Devices_HostDeclined");
                }
            }));
            return tcs;
        });
        return await answer.Task;
    }

    private async Task<bool> AskCommandAsync(string name, string command, CancellationToken expired)
    {
        var tcs = await Dispatcher.UIThread.InvokeAsync(() =>
        {
            if (_pairAnswer != null) return null; // one question at a time; the second is a no
            var t = _pairAnswer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            PairPrompt = L("Settings_Devices_AskCommand", name, L("Settings_Devices_Cmd_" + command));
            IsAskingToPair = true;
            expired.Register(() => Dispatcher.UIThread.Post(() =>
            {
                if (_pairAnswer != t) return;
                _pairAnswer = null; PairPrompt = string.Empty; IsAskingToPair = false;
                t.TrySetResult(false);
            }));
            return t;
        });
        return tcs != null && await tcs.Task;
    }

    [RelayCommand]
    private void AllowPair() => _pairAnswer?.TrySetResult(true);

    [RelayCommand]
    private void DenyPair() => _pairAnswer?.TrySetResult(false);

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
            Status = L(PairingInvite.IsOtherVersion(JoinText) ? "Settings_Devices_OtherVersion" : "Settings_Devices_BadInvite");
            return;
        }
        try
        {
            Status = L("Settings_Devices_Connecting");
            var (device, profile) = await Node.JoinAsync(invite!, code => Dispatcher.UIThread.Post(() =>
            {
                PairPrompt = L("Settings_Devices_GuestCode", code);
                Status = string.Empty;
            }));
            JoinText = string.Empty;
            Refresh();
            Status = profile == null
                ? L("Settings_Devices_PairedWith", device.Name)
                : L("Settings_Devices_PairedWithProfile", $"{device.Name} ({PeerProtocol.CleanName(profile.Name)})");
        }
        catch (Exception ex)
        {
            // PeerException texts are fixed strings and a socket error is a code; neither carries the invite.
            Log.Warning("[Devices] Pairing failed: {Error}", ex switch
            {
                PeerException => ex.Message,
                System.Net.Sockets.SocketException s => $"SocketException {s.SocketErrorCode}",
                _ => ex.GetType().Name
            });
            Status = L("Settings_Devices_JoinFailed", Explain(ex));
        }
        finally { PairPrompt = string.Empty; }
    }

    // A timeout or dropped connection has only a technical text ("A task was canceled").
    internal static string Explain(Exception ex) =>
        ex is OperationCanceledException or System.Net.Sockets.SocketException or System.IO.IOException or System.Security.Authentication.AuthenticationException
            ? L("Settings_Devices_NoAnswer") : ex.Message;

    /// <summary>Changes what a paired device may do.</summary>
    public void SetAccess(PairedDevice device, DeviceAccess access)
    {
        if (device.Access == access) return;
        Node.SetAccess(device.KeyHash, access);
        Refresh();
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
