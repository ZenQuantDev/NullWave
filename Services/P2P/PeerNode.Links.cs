using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Models;
using Serilog;

namespace NullWave.Services.P2P;

// Lasting connections: finds paired devices again and keeps one PeerLink open to each (docs/PAIRING.md, steps 1 and 2).
public sealed partial class PeerNode
{
    private const int MaxAddresses = 4;

    private readonly Dictionary<string, PeerLink> _links = new(); // by key hash; guarded by _gate
    private readonly HashSet<(string KeyHash, CancellationToken Stop)> _searching = new(); // running SearchAsync calls; guarded by _gate
    private CancellationTokenSource? _linkStop;
    private CancellationTokenSource _wake = new();

    /// <summary>Waits between attempts to reach a device; the last one repeats.</summary>
    public IReadOnlyList<TimeSpan> RetryWaits { get; init; } =
        [TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15), TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5)];

    public TimeSpan PingInterval { get; init; } = TimeSpan.FromSeconds(30);
    public TimeSpan SilenceLimit { get; init; } = TimeSpan.FromSeconds(75);

    /// <summary>A device came online, went offline or removed this one.</summary>
    public event Action? LinksChanged;

    /// <summary>True between <see cref="StartLinks"/> and <see cref="StopLinks"/>.</summary>
    public bool KeepsLinks => _linkStop != null;

    /// <summary>True while a lasting connection to this device is open.</summary>
    public bool IsOnline(string keyHash) => LinkOf(keyHash) != null;

    /// <summary>The open connection to a device, or null when it is offline.</summary>
    public PeerLink? LinkOf(string keyHash)
    {
        lock (_gate) return _links.GetValueOrDefault(keyHash);
    }

    /// <summary>Starts looking for all paired devices and accepts lasting connections from them. The listener is separate: see <see cref="Start"/>.</summary>
    public void StartLinks()
    {
        if (KeepsLinks) return;
        EnsureTls13Supported();
        _linkStop = new CancellationTokenSource();
        NetworkChange.NetworkAddressChanged += OnNetworkChanged;
        FindDevices();
    }

    /// <summary>Closes all lasting connections and stops looking for devices.</summary>
    public void StopLinks()
    {
        if (_linkStop is not { } stop) return;
        _linkStop = null;
        NetworkChange.NetworkAddressChanged -= OnNetworkChanged;
        stop.Cancel();
    }

    /// <summary>Tries again at once instead of waiting for the next attempt.</summary>
    public void TryNow() => Interlocked.Exchange(ref _wake, new CancellationTokenSource()).Cancel();

    private void OnNetworkChanged(object? sender, EventArgs e) => TryNow();

    /// <summary>Marks a device as the user's own or as a friend's. This sets what it may do back to the standard for that kind.</summary>
    public void SetMine(string keyHash, bool mine) =>
        UpdateDevice(keyHash, d => d with { IsMine = mine, Access = mine ? DeviceAccess.Full : DeviceAccess.ReadOnly });

    private PairedDevice? Find(string keyHash) => _prefs.Current.PairedDevices.FirstOrDefault(d => d.KeyHash == keyHash);

    // The list is replaced, never edited in place: the listener reads it from other threads.
    private void UpdateDevice(string keyHash, Func<PairedDevice, PairedDevice> change)
    {
        _prefs.Update(p => p.PairedDevices = [.. p.PairedDevices.Select(d => d.KeyHash == keyHash ? change(d) : d)]);
        _prefs.Save();
    }

    // Starts a search for each paired device that has none yet.
    private void FindDevices()
    {
        if (_linkStop is not { } stop) return;
        foreach (var device in _prefs.Current.PairedDevices)
        {
            lock (_gate)
                if (!_searching.Add((device.KeyHash, stop.Token))) continue;
            _ = SearchAsync(device.KeyHash, stop.Token);
        }
    }

    // Runs as long as the device is paired: connects, stays until the connection ends, waits, tries again.
    private async Task SearchAsync(string keyHash, CancellationToken stop)
    {
        try
        {
            var misses = 0;
            while (!stop.IsCancellationRequested && Find(keyHash) is { EndedByPeer: false } device)
            {
                // When the other side has connected, there is nothing to do but look again later.
                if (IsOnline(keyHash) || await TryLinkAsync(device, stop)) misses = 0;
                else misses++;
                if (stop.IsCancellationRequested) return;
                await WaitAsync(RetryWaits[Math.Clamp(misses - 1, 0, RetryWaits.Count - 1)], stop);
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        catch (Exception ex) { Log.Warning("[P2P] Stopped looking for a device: {Error}", ex.GetType().Name); }
        finally { lock (_gate) _searching.Remove((keyHash, stop)); }
    }

    private async Task WaitAsync(TimeSpan time, CancellationToken stop)
    {
        using var either = CancellationTokenSource.CreateLinkedTokenSource(stop, Volatile.Read(ref _wake).Token);
        try { await Task.Delay(time, either.Token); }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested)
        {
            // Woken by a network change: these come in bursts, and a new network needs a moment.
            await Task.Delay(RetryWaits[0] < TimeSpan.FromSeconds(1) ? RetryWaits[0] : TimeSpan.FromSeconds(1), stop);
        }
    }

    // Tries the saved addresses in turn. True when a lasting connection was made; returns after it has ended.
    private async Task<bool> TryLinkAsync(PairedDevice device, CancellationToken stop)
    {
        foreach (var text in device.Addresses)
        {
            if (!IPEndPoint.TryParse(text, out var address) || !PairingInvite.IsLocalAddress(address.Address)) continue;
            try
            {
                await using var session = await ConnectAsync(address.Address, address.Port, device.KeyHash, stop, FirstAddressTimeout);
                session.ExtendTimeout(Timeout);
                var hello = await session.RequestAsync(Hello(), PeerProtocol.Hello);
                Seen(device.KeyHash, hello, address);
                if (hello.Can?.Contains(PeerProtocol.CanLink) != true) return false; // 0.7.0, or "keep reachable" is off there
                await session.RequestAsync(new(PeerProtocol.Link), PeerProtocol.Ok);
                session.KeepOpen();
                await RunLinkAsync(session.Stream, device.KeyHash, openedHere: true, stop);
                return true;
            }
            catch (Exception ex) when (!stop.IsCancellationRequested
                && ex is SocketException or IOException or AuthenticationException or OperationCanceledException or PeerException or InvalidDataException)
            {
                Log.Debug("[P2P] A saved address did not work: {Error}", ex.GetType().Name);
            }
        }
        return false;
    }

    // Registers the connection as the one to this device and serves it until it ends.
    private async Task RunLinkAsync(Stream stream, string keyHash, bool openedHere, CancellationToken stop)
    {
        if (_linkStop is not { } linkStop) return;
        using var end = CancellationTokenSource.CreateLinkedTokenSource(stop, linkStop.Token);
        var link = new PeerLink(stream, openedHere, (request, ct) => AnswerLinkAsync(keyHash, request, ct))
        {
            PingInterval = PingInterval,
            SilenceLimit = SilenceLimit,
        };
        if (!Register(keyHash, link)) return;
        Log.Information("[P2P] Paired device {Key} is online", keyHash[..8]);
        LinksChanged?.Invoke();
        try { await link.RunAsync(end.Token); }
        finally
        {
            bool current;
            lock (_gate)
                if (current = _links.GetValueOrDefault(keyHash) == link)
                {
                    _links.Remove(keyHash);
                    _syncData.Remove(keyHash); // the next connection asks from the start
                }
            if (current) _received.TryRemove(keyHash, out _); // an offer ends with the connection
            if (link.SaidBye) UpdateDevice(keyHash, d => d with { EndedByPeer = true });
            else if (current) UpdateDevice(keyHash, d => d with { LastSeenUtc = link.LastHeardUtc }); // not "now": the silence before the end was no sign of life
            if (current)
            {
                Log.Information("[P2P] Paired device {Key} is offline", keyHash[..8]);
                LinksChanged?.Invoke();
            }
        }
    }

    // One connection per device. When both sides connected at once, both keep the one opened by the device with the smaller key hash.
    // A second connection from the same side replaces the first: that side knows that its old one is dead.
    private bool Register(string keyHash, PeerLink link)
    {
        PeerLink? old;
        lock (_gate)
        {
            if (_links.TryGetValue(keyHash, out old) && old.OpenedHere != link.OpenedHere
                && link.OpenedHere != string.CompareOrdinal(_identity.PublicKeyHash, keyHash) < 0) return false;
            _links[keyHash] = link;
        }
        old?.Close();
        return true;
    }

    private async Task<PeerMessage> AnswerLinkAsync(string keyHash, PeerMessage request, CancellationToken end)
    {
        using var question = CancellationTokenSource.CreateLinkedTokenSource(end);
        return IsPaired(keyHash) && await AnswerAsync(keyHash, request, question) is { } reply ? reply : new(PeerProtocol.Error);
    }

    // Who we are, where we can be reached and what we are able to do. Only ever sent to a paired device.
    private PeerMessage Hello()
    {
        var hello = new PeerMessage(PeerProtocol.Hello, Name: _name) { Can = KeepsLinks ? [PeerProtocol.CanLink, PeerProtocol.CanList, PeerProtocol.CanRemote, .. GiveSync != null ? [PeerProtocol.CanSync] : Array.Empty<string>()] : null };
        if (LocalEndpoint is not { } endpoint) return hello;
        return hello with { Port = endpoint.Port, Hosts = endpoint.Address.Equals(IPAddress.Any) ? OwnAddresses() : null };
    }

    private static string[] OwnAddresses()
    {
        try
        {
            var lan = LanAddress();
            return [.. VpnAddresses(lan).Prepend(lan).Select(a => a.ToString())];
        }
        catch (Exception ex) when (ex is InvalidOperationException or NetworkInformationException) { return []; }
    }

    // Saves when and where a device was reached. The address that worked comes first, then what the device says, then older ones.
    private void Seen(string keyHash, PeerMessage hello, IPEndPoint? worked)
    {
        _can[keyHash] = hello.Can ?? [];
        var told = hello.Port is >= 1 and <= 65535
            ? (hello.Hosts ?? []).Take(MaxAddresses)
                .Select(h => IPAddress.TryParse(h, out var a) && PairingInvite.IsLocalAddress(a) && !IPAddress.IsLoopback(a) ? new IPEndPoint(a, hello.Port.Value) : null)
            : [];
        UpdateDevice(keyHash, d => d with
        {
            LastSeenUtc = _clock.GetUtcNow().UtcDateTime,
            Addresses = [.. told.Prepend(worked).OfType<IPEndPoint>().Select(a => a.ToString()).Concat(d.Addresses).Distinct().Take(MaxAddresses)],
        });
    }
}
