using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullWave.Helpers;
using NullWave.Helpers.Converters;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.P2P;
using NullWave.Services.Security;
using Serilog;

namespace NullWave.ViewModels.Settings;

/// <summary>A paired device in the list, with its state in words ("Online", "Last seen: 2 hours ago").</summary>
public sealed record DeviceRow(PairedDevice Device, bool IsOnline, string State, bool CanRemote = false, bool CanSync = false)
{
    /// <summary>Same form as the code on that device's own profile. Only to look at: trust uses the full key.</summary>
    public string ShortKey { get; } = IdentityService.ShortForm(Device.KeyHash);
}

/// <summary>The Devices card in Profile > Sharing. The listener is off at every start unless "Keep reachable" is on.</summary>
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

    /// <summary>Set by MainViewModel: what is playing here, the volume, and the window for a list that arrived.</summary>
    public Func<Task<PeerNow?>>? NowPlaying { get; set; }
    public Func<int, Task<bool>>? SetVolume { get; set; }
    public Func<ListOffer, SharedList, Task>? ReceiveList { get; set; }

    /// <summary>Lists that paired devices offer and nobody has looked at yet.</summary>
    public ObservableCollection<ListOffer> Offers { get; } = new();

    /// <summary>What a paired device may do with the player here; in dev mode only until pairing is finished.</summary>
    public bool ShowAccess => DevMode.ShowV07Features;
    /// <summary>Lasting connections, "Keep reachable" and "My device / A friend's"; in dev mode only until they are finished.</summary>
    public bool ShowLinks => DevMode.ShowV07Features;

    [ObservableProperty] private string _status = string.Empty;
    [ObservableProperty] private string _inviteText = string.Empty;
    [ObservableProperty] private Bitmap? _inviteQr;
    [ObservableProperty] private string _joinText = string.Empty;
    [ObservableProperty] private string _pairPrompt = string.Empty; // the pairing code on either side
    [ObservableProperty] private bool _isAskingToPair; // host: Allow / Deny shown
    [ObservableProperty] private bool _isChoosingKind; // the prompt is about a new device, so "My device / A friend's" is shown
    [ObservableProperty] private int _newDeviceKind;    // 0 = a friend's (allows less), 1 = my device
    private bool _pairingAllowed;
    private TaskCompletionSource<bool>? _pairAnswer;

    public ObservableCollection<DeviceRow> Devices { get; } = new();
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
                NowPlaying = () => NowPlaying?.Invoke() ?? Task.FromResult<PeerNow?>(null),
                SetVolume = v => SetVolume?.Invoke(v) ?? Task.FromResult(false),
                GiveSync = !ShowSync ? null : key => Dispatcher.UIThread.InvokeAsync(() => Sync!.GiveAsync(key)),
            };
            StartSync(_node);
            _node.ListOffered += offer => Dispatcher.UIThread.Post(() => ShowOffer(offer));
            _node.DevicePaired += device => Dispatcher.UIThread.Post(() =>
            {
                ApplyKind(device);
                ClearInvite(); // single use
                Status = L("Settings_Devices_PairedWith", device.Name);
            });
            _node.LinksChanged += () => Dispatcher.UIThread.Post(() => { Refresh(); SyncNewlyOnline(); });
            return _node;
        }
    }

    // "A friend's" changes nothing: new devices start as that, and a device that is paired again keeps what it was.
    private void ApplyKind(PairedDevice device)
    {
        if (ShowLinks && NewDeviceKind == 1) Node.SetMine(device.KeyHash, true);
        Refresh();
    }

    /// <summary>At start: makes this PC reachable for paired devices if the user has switched that on.</summary>
    public void StartIfReachable()
    {
        if (ShowLinks && _prefs.Current.KeepDevicesReachable) ApplyReachable();
    }

    /// <summary>The page was opened: shows the current state and looks for offline devices at once.</summary>
    public void PageOpened()
    {
        Refresh();
        _node?.TryNow();
    }

    /// <summary>Paired devices can find this PC while NullWave runs, not only while this page allows pairing. Saved.</summary>
    public bool KeepReachable
    {
        get => _prefs.Current.KeepDevicesReachable;
        set
        {
            if (value == KeepReachable) return;
            _prefs.Update(p => p.KeepDevicesReachable = value);
            _prefs.Save();
            ApplyReachable();
            OnPropertyChanged();
        }
    }

    private void ApplyReachable()
    {
        try
        {
            if (KeepReachable)
            {
                Node.Start(PeerNode.BindAddress());
                Node.StartLinks();
            }
            else
            {
                _node?.StopLinks();
                if (!IsPairingAllowed) _node?.Stop();
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[Devices] Could not make this PC reachable");
            Status = L("Settings_Devices_StartFailed", ex.Message);
        }
        Refresh();
    }

    // ---- Lists and remote ----

    /// <summary>Devices that are online and take lists; empty while links are hidden.</summary>
    public IReadOnlyList<PairedDevice> ListTargets =>
        ShowLinks && _node is { } node ? _prefs.Current.PairedDevices.Where(d => node.Can(d.KeyHash, PeerProtocol.CanList)).ToList() : [];

    public Task<bool> OfferListAsync(PairedDevice device, SharedList list, IReadOnlyList<string?> covers) => Node.OfferListAsync(device.KeyHash, list, covers);
    public Task<byte[]?> FetchCoverAsync(ListOffer offer, int song) => Node.FetchCoverAsync(offer, song);
    public Task<PeerNow?> GetNowAsync(PairedDevice device) => Node.GetNowAsync(device.KeyHash);
    public Task<RemoteResult> SendCommandAsync(PairedDevice device, string command, int? volume = null) => Node.SendCommandAsync(device.KeyHash, command, volume);

    private void ShowOffer(ListOffer offer)
    {
        foreach (var old in Offers.Where(o => o.KeyHash == offer.KeyHash).ToList()) Offers.Remove(old); // that one ended with its connection
        Offers.Add(offer);
        ToastService.Instance.Show(L("Share_Arrived", offer.DeviceName, offer.Name, offer.Count), ToastType.Info, 12000,
            actionText: L("Share_Look"), actionCallback: () => LookCommand.Execute(offer), scope: "share-" + offer.KeyHash, priority: ToastPriority.High);
    }

    /// <summary>Fetches an offered list and opens it.</summary>
    [RelayCommand]
    private async Task LookAsync(ListOffer? offer)
    {
        if (offer == null || !Offers.Remove(offer)) return;
        try
        {
            var list = await Node.FetchListAsync(offer);
            if (ReceiveList != null) await ReceiveList(offer, list);
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or InvalidDataException or OperationCanceledException)
        {
            Log.Information("[Share] The list could not be fetched: {Error}", ex.GetType().Name);
            ToastService.Instance.Show(L("Share_Gone", offer.DeviceName), ToastType.Warning, scope: "share-" + offer.KeyHash);
        }
        catch (Exception ex) { Log.Warning(ex, "[Share] The list could not be imported"); }
    }

    [RelayCommand]
    private void DeclineOffer(ListOffer? offer)
    {
        if (offer == null) return;
        Offers.Remove(offer);
        _node?.DeclineList(offer);
    }

    private async Task<bool> AskToPairAsync(PairRequest request)
    {
        var answer = await Dispatcher.UIThread.InvokeAsync(() =>
        {
            var tcs = _pairAnswer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            PairPrompt = L("Settings_Devices_Confirm", request.Name, request.Code);
            Status = string.Empty;
            NewDeviceKind = 0;
            IsChoosingKind = ShowLinks;
            IsAskingToPair = true;
            request.Expired.Register(() => Dispatcher.UIThread.Post(() =>
            {
                if (_pairAnswer != tcs) return;
                _pairAnswer = null;
                PairPrompt = string.Empty;
                IsAskingToPair = IsChoosingKind = false;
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
        get => _pairingAllowed;
        set
        {
            if (value == IsPairingAllowed) return;
            try
            {
                if (value)
                {
                    Node.Start(PeerNode.BindAddress());
                    _pairingAllowed = true;
                    NewInvite();
                }
                else
                {
                    _pairingAllowed = false;
                    Node.CancelInvite();
                    if (!Node.KeepsLinks) Node.Stop();
                    ClearInvite();
                    Status = string.Empty;
                }
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[Devices] Could not change the listener");
                _pairingAllowed = false;
                _node?.CancelInvite();
                if (_node?.KeepsLinks != true) _node?.Stop();
                ClearInvite();
                Status = L("Settings_Devices_StartFailed", ex.Message);
            }
            OnPropertyChanged();
        }
    }

    [RelayCommand]
    private void NewInvite()
    {
        if (_node == null || !IsPairingAllowed) return;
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
                NewDeviceKind = 0;
                IsChoosingKind = ShowLinks;
                Status = string.Empty;
            }));
            JoinText = string.Empty;
            ApplyKind(device);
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
        finally { PairPrompt = string.Empty; IsChoosingKind = false; }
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

    /// <summary>Marks a device as the user's own or as a friend's.</summary>
    public void SetMine(PairedDevice device, bool mine)
    {
        if (device.IsMine == mine) return;
        Node.SetMine(device.KeyHash, mine);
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
        foreach (var device in _prefs.Current.PairedDevices)
        {
            var online = _node?.IsOnline(device.KeyHash) == true;
            Devices.Add(new DeviceRow(device, online, ShowLinks ? StateOf(device, online) : string.Empty,
                ShowLinks && _node?.Can(device.KeyHash, PeerProtocol.CanRemote) == true, ShowSync && device.IsMine));
        }
        OnPropertyChanged(nameof(HasNoDevices));
    }

    private static string StateOf(PairedDevice device, bool online) =>
        online ? L("Settings_Devices_Online")
        : device.EndedByPeer ? L("Settings_Devices_Ended")
        : device.LastSeenUtc is { } seen
            ? L("Settings_Devices_LastSeen", RelativeTimeConverter.Instance.Convert(seen, typeof(string), null, CultureInfo.CurrentCulture) ?? "")
            : string.Empty;

    public void Dispose()
    {
        _look?.Stop();
        _node?.Dispose();
    }
}
