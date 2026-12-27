using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services.Security;
using Serilog;

namespace NullWave.Services.P2P;

/// <summary>The peer answered "error" or something the protocol does not allow.</summary>
public sealed class PeerException(string message) : Exception(message);

/// <summary>A guest with a valid token asks to pair. <see cref="Expired"/> fires on timeout, disconnect or once answered.</summary>
public sealed record PairRequest(string Name, string Code, CancellationToken Expired);

/// <summary>
/// LAN pairing over TLS 1.3 with mutual authentication. No CA is involved: each side is identified only by the
/// SHA-256 of its public key. Nothing listens until <see cref="Start"/> is called. Never log invites or tokens.
/// </summary>
public sealed partial class PeerNode : IDisposable
{
    public const int DefaultPort = 53318;
    public static readonly TimeSpan InviteLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan FailureWindow = TimeSpan.FromMinutes(1);
    private const int MaxFailures = 5;
    private const int MaxMessagesPerConnection = 8;

    private readonly IdentityService _identity;
    private readonly PreferencesService _prefs;
    private readonly Func<Task<string>> _profile;
    private readonly TimeProvider _clock;
    private readonly string _name;
    private readonly object _gate = new();
    // Each with a timestamp that does not follow the clock: a clock set back would otherwise stretch both limits.
    private readonly Dictionary<IPAddress, List<(DateTimeOffset At, long Stamp)>> _failures = new();
    private long _invited;
    private readonly SemaphoreSlim _slots = new(4);
    private X509Certificate2? _certificate;
    private TcpListener? _listener;
    private CancellationTokenSource? _stop;
    private PairingInvite? _invite;

    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>How long the host user has to answer; no answer is a deny.</summary>
    public TimeSpan ConfirmTimeout { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>Asks the host user to allow a pairing (true = allow). Unset means every pairing is declined.</summary>
    public Func<PairRequest, Task<bool>>? ConfirmPair { get; init; }

    /// <summary>Raised after an incoming pairing succeeded, on the thread context that called Start.</summary>
    public event Action<PairedDevice>? DevicePaired;

    /// <summary>Runs a whitelisted command on the UI thread; true if it ran.</summary>
    public Func<string, Task<bool>>? RunCommand { get; init; }

    /// <summary>Asks the person whether this device may run this command. No answer in <see cref="ConfirmTimeout"/> is a no.</summary>
    public Func<string, string, CancellationToken, Task<bool>>? ConfirmCommand { get; init; }

    public PeerNode(IdentityService identity, PreferencesService prefs, Func<Task<string>> profile,
        TimeProvider? clock = null, string? name = null)
    {
        _identity = identity;
        _prefs = prefs;
        _profile = profile;
        _clock = clock ?? TimeProvider.System;
        _name = PeerProtocol.CleanName(name ?? Environment.MachineName);
    }

    public bool IsListening => _listener != null;
    public IPEndPoint? LocalEndpoint => _listener?.LocalEndpoint as IPEndPoint;

    /// <summary>Dev mode only: NULLWAVE_P2P_LOOPBACK=1 keeps the listener on 127.0.0.1 (no firewall prompt).</summary>
    public static IPAddress BindAddress(bool devMode, string? loopbackOverride) =>
        devMode && loopbackOverride == "1" ? IPAddress.Loopback : IPAddress.Any;

    /// <summary>The address the listener binds to: all interfaces normally, loopback only for the dev override.</summary>
    public static IPAddress BindAddress() =>
        BindAddress(DevMode.IsEnabled, Environment.GetEnvironmentVariable("NULLWAVE_P2P_LOOPBACK"));

    /// <summary>Throws if this system cannot do TLS 1.3, which pairing requires. Called before listening.</summary>
    public static void EnsureTls13Supported()
    {
        if (OperatingSystem.IsMacOS() || (OperatingSystem.IsWindows() && !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 20348)))
            throw new PlatformNotSupportedException(LocalizationService.Instance["Settings_Devices_NeedsTls13"]);
    }

    private X509Certificate2 Certificate => _certificate ??= _identity.CreateTlsCertificate();

    // ---- Paired devices ----

    /// <summary>True if a device with this public-key hash is in the paired list.</summary>
    public bool IsPaired(string keyHash) => _prefs.Current.PairedDevices.Any(d => d.KeyHash == keyHash);

    // The list is replaced, never edited in place: the listener reads it from other threads.
    private PairedDevice Remember(string? name, string keyHash, IEnumerable<IPEndPoint> addresses)
    {
        var old = Find(keyHash);
        var now = _clock.GetUtcNow().UtcDateTime;
        // Paired again: what the user chose for it stays.
        var device = (old ?? new PairedDevice("", keyHash, now)) with
        {
            Name = PeerProtocol.CleanName(name), PairedUtc = now, EndedByPeer = false,
            LastSeenUtc = now,
            Addresses = [.. addresses.Select(a => a.ToString()).Concat(old?.Addresses ?? []).Distinct().Take(MaxAddresses)],
        };
        _prefs.Update(p => p.PairedDevices = [.. p.PairedDevices.Where(d => d.KeyHash != keyHash), device]);
        _prefs.Save();
        FindDevices();
        TryNow();
        return device;
    }

    /// <summary>Changes what a paired device may do (read only, ask, full). Saved at once.</summary>
    public void SetAccess(string keyHash, DeviceAccess access) => UpdateDevice(keyHash, d => d with { Access = access });

    /// <summary>Forgets a paired device; its next connection is refused. If it is online, it is told and disconnected.</summary>
    public void Unpair(string keyHash)
    {
        _prefs.Update(p => p.PairedDevices = [.. p.PairedDevices.Where(d => d.KeyHash != keyHash)]);
        _prefs.Save();
        _ = LinkOf(keyHash)?.SayByeAsync();
    }

    // ---- Listener ----

    /// <summary>Starts listening for connections. Strangers get in only with an open invite, paired devices always.</summary>
    public void Start(IPAddress address, int port = DefaultPort)
    {
        EnsureTls13Supported();
        if (IsListening) return;
        _ = Certificate; // fail here, not on the first connection, if there is no identity key

        var listener = new TcpListener(address, port);
        try { listener.Start(); }
        catch (SocketException) when (port != 0)
        {
            listener = new TcpListener(address, 0); // port taken: any free one, the invite carries it
            listener.Start();
        }
        _listener = listener;
        _stop = new CancellationTokenSource();
        // Awaits keep the caller's context: in the app the UI thread, so preference writes raise Changed there.
        _ = AcceptAsync(listener, _stop.Token);
        Log.Information("[P2P] Listening on {Address}:{Port}", address, LocalEndpoint!.Port);
    }

    /// <summary>Stops listening and drops any open invite.</summary>
    public void Stop()
    {
        if (_listener == null) return;
        _stop?.Cancel();
        _listener.Stop();
        _listener = null;
        lock (_gate) _invite = null;
        Log.Information("[P2P] Listener stopped");
    }

    /// <summary>Makes the open invite useless. Paired devices can still connect while the listener is on.</summary>
    public void CancelInvite()
    {
        lock (_gate) _invite = null;
    }

    /// <summary>A new single-use invite; it replaces any earlier one.</summary>
    public PairingInvite CreateInvite()
    {
        var endpoint = LocalEndpoint ?? throw new InvalidOperationException("The listener is off.");
        var host = endpoint.Address.Equals(IPAddress.Any) ? LanAddress() : endpoint.Address;
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        // Behind a VPN (Tailscale) the LAN address is of no use to a guest on another network: offer the VPN one as well.
        var others = endpoint.Address.Equals(IPAddress.Any) ? VpnAddresses(host) : Array.Empty<IPAddress>();
        var invite = new PairingInvite(host, endpoint.Port, _identity.PublicKeyHash, token, _clock.GetUtcNow() + InviteLifetime)
        {
            OtherHosts = others
        };
        lock (_gate) (_invite, _invited) = (invite, _clock.GetTimestamp());
        return invite;
    }

    private static IEnumerable<IPInterfaceProperties> UpInterfaces() =>
        NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .Select(n => n.GetIPProperties());

    // shortcut: first private IPv4 of an up interface (gateway first), add a picker if multi-homed users get the wrong one.
    private static IPAddress LanAddress() =>
        UpInterfaces()
            .OrderByDescending(p => p.GatewayAddresses.Count)
            .SelectMany(p => p.UnicastAddresses.Select(a => a.Address))
            .FirstOrDefault(PairingInvite.IsLocalAddress)
        ?? throw new InvalidOperationException(LocalizationService.Instance["Settings_Devices_NoNetwork"]);

    private static IPAddress[] VpnAddresses(IPAddress primary)
    {
        try
        {
            return UpInterfaces()
                .SelectMany(p => p.UnicastAddresses.Select(a => a.Address))
                .Where(a => PairingInvite.IsVpnAddress(a) && !a.Equals(primary))
                .Distinct().Take(2).ToArray();
        }
        catch (Exception ex) when (ex is NetworkInformationException or PlatformNotSupportedException or InvalidOperationException)
        {
            Log.Debug(ex, "[P2P] Could not list VPN addresses"); // the LAN address still works
            return [];
        }
    }

    // Over by the clock (it also runs while the computer sleeps) or by the time that passed, whichever comes first.
    private bool Over((DateTimeOffset At, long Stamp) since, TimeSpan after) =>
        _clock.GetUtcNow() - since.At > after || _clock.GetElapsedTime(since.Stamp) > after;

    private bool InviteActive
    {
        get { lock (_gate) return _invite != null && !Over((_invite.Expires - InviteLifetime, _invited), InviteLifetime); }
    }

    private bool TryConsumeToken(string? token)
    {
        lock (_gate)
        {
            if (token == null || !InviteActive) return false;
            if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(token), Encoding.UTF8.GetBytes(_invite!.Token)))
                return false;
            _invite = null;
            return true;
        }
    }

    private bool IsThrottled(IPAddress ip)
    {
        lock (_gate)
        {
            if (!_failures.TryGetValue(ip, out var times)) return false;
            times.RemoveAll(t => Over(t, FailureWindow));
            if (times.Count == 0) _failures.Remove(ip);
            return times.Count >= MaxFailures;
        }
    }

    private void RecordFailure(IPAddress ip)
    {
        lock (_gate)
        {
            if (!_failures.TryGetValue(ip, out var times)) _failures[ip] = times = new();
            times.Add((_clock.GetUtcNow(), _clock.GetTimestamp()));
        }
    }

    private async Task AcceptAsync(TcpListener listener, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await listener.AcceptTcpClientAsync(stop); }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException) { return; }
            catch (SocketException ex)
            {
                if (stop.IsCancellationRequested) return;
                Log.Debug("[P2P] Accept failed: {Error}", ex.SocketErrorCode);
                continue;
            }

            var ip = (client.Client.RemoteEndPoint as IPEndPoint)?.Address;
            if (ip == null || !PairingInvite.IsLocalAddress(ip) || IsThrottled(ip) || !_slots.Wait(0))
            {
                client.Dispose();
                continue;
            }
            _ = ServeAsync(client, ip, stop);
        }
    }

    private static string? KeyHashOf(X509Certificate? certificate) =>
        certificate is X509Certificate2 c ? IdentityService.ComputePublicKeyHash(c.PublicKey.ExportSubjectPublicKeyInfo()) : null;

    private async Task ServeAsync(TcpClient client, IPAddress ip, CancellationToken stop)
    {
        using var owned = client;
        var slotFree = false; // a lasting connection does not use up one of the few places for new ones
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(stop);
        cts.CancelAfter(Timeout);
        try
        {
            string? peer = null;
            await using var ssl = new SslStream(client.GetStream());
            await ssl.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
            {
                ServerCertificate = Certificate,
                ClientCertificateRequired = true,
                EnabledSslProtocols = SslProtocols.Tls13,
                CertificateRevocationCheckMode = X509RevocationMode.NoCheck,
                AllowTlsResume = false,
                // Chain errors are ignored on purpose: only the key hash counts. Unknown keys get in only while an invite is open.
                RemoteCertificateValidationCallback = (_, cert, _, _) =>
                {
                    if ((peer = KeyHashOf(cert)) == null) return false; // no certificate: not a NullWave
                    if (IsPaired(peer) || InviteActive) return true;
                    Log.Information("[P2P] Connection refused: no pairing invite is open");
                    return false;
                },
            }, cts.Token);
            if (peer == null || ssl.SslProtocol != SslProtocols.Tls13) throw new AuthenticationException("Peer not accepted.");

            Task<PeerMessage?>? pending = null; // a read already started while the pairing prompt was open
            for (var i = 0; i < MaxMessagesPerConnection; i++)
            {
                var request = await (pending ?? PeerProtocol.ReadAsync(ssl, cts.Token));
                pending = null;
                if (request == null) return;

                PeerMessage reply;
                if (request.Type == PeerProtocol.Pair && TryConsumeToken(request.Token))
                {
                    // The token is used up either way: a declined guest needs a new invite.
                    var code = PeerProtocol.PairingCode(_identity.PublicKeyHash, peer, request.Token!);
                    // The guest sends nothing until it gets an answer, so this read ending early means it has gone.
                    pending = PeerProtocol.ReadAsync(ssl, cts.Token);
                    if (!await ConfirmAsync(PeerProtocol.CleanName(request.Name), code, cts, pending))
                    {
                        Log.Information("[P2P] Pairing request was declined or not answered");
                        await PeerProtocol.WriteAsync(ssl, new(PeerProtocol.Declined), cts.Token);
                        return;
                    }
                    var device = Remember(request.Name, peer, request.Port is >= 1 and <= 65535 ? [new IPEndPoint(ip, request.Port.Value)] : []);
                    DevicePaired?.Invoke(device);
                    reply = new(PeerProtocol.Paired, Name: _name);
                }
                else if (request.Type == PeerProtocol.Link && IsPaired(peer) && KeepsLinks)
                {
                    await PeerProtocol.WriteAsync(ssl, new(PeerProtocol.Ok), cts.Token);
                    cts.CancelAfter(System.Threading.Timeout.InfiniteTimeSpan);
                    _slots.Release();
                    slotFree = true;
                    await RunLinkAsync(ssl, peer, openedHere: false, stop);
                    return;
                }
                else if (IsPaired(peer) && await AnswerAsync(peer, request, cts) is { } answer)
                {
                    if (request.Type == PeerProtocol.Hello)
                        Seen(peer, request, request.Port is >= 1 and <= 65535 ? new IPEndPoint(ip, request.Port.Value) : null);
                    reply = answer;
                }
                else
                {
                    RecordFailure(ip);
                    if (request.Type == PeerProtocol.Pair) Log.Information("[P2P] Pairing refused: the invite is used, expired or wrong");
                    await PeerProtocol.WriteAsync(ssl, new(PeerProtocol.Error), cts.Token);
                    return;
                }
                await PeerProtocol.WriteAsync(ssl, reply, cts.Token);
            }
        }
        catch (Exception ex)
        {
            if (!stop.IsCancellationRequested) RecordFailure(ip);
            Log.Debug("[P2P] Connection dropped: {Error}", ex.GetType().Name);
        }
        finally { if (!slotFree) _slots.Release(); }
    }

    // What any paired device may ask, on a short or a lasting connection. Null: not a known request.
    private async Task<PeerMessage?> AnswerAsync(string peer, PeerMessage request, CancellationTokenSource connection) => request.Type switch
    {
        PeerProtocol.Hello => Hello(),
        PeerProtocol.Control => new(await HandleControlAsync(peer, request, connection)),
        PeerProtocol.GetProfile => new(PeerProtocol.Profile, Profile: await _profile()),
        PeerProtocol.ListOffer when IsOnline(peer) => TakeOffer(peer, request),
        PeerProtocol.ListGet => GivePart(peer, request),
        PeerProtocol.ListCover => await GiveCoverAsync(peer, request),
        PeerProtocol.GetNow => await TellNowAsync(peer),
        PeerProtocol.SyncGet => await GiveSyncAsync(peer, request),
        PeerProtocol.SyncGo => HearSync(peer),
        _ => null,
    };

    private async Task<string> HandleControlAsync(string peer, PeerMessage request, CancellationTokenSource connection)
    {
        var (device, command) = (Find(peer), request.Command);
        if (device == null || command == null || !PeerProtocol.Commands.Contains(command) || RunCommand == null) return PeerProtocol.Denied;
        var allowed = device.Access switch
        {
            DeviceAccess.Full => true,
            DeviceAccess.Ask when command != PeerProtocol.Volume => await AskCommandAsync(device.Name, command, connection),
            _ => false,
        };
        Log.Information("[P2P] Remote command {Command}: {Result}", command, allowed ? "allowed" : "denied");
        if (command == PeerProtocol.Volume)
            return allowed && SetVolume != null && request.Count is >= 0 and <= 100 && await SetVolume(request.Count.Value) ? PeerProtocol.Ok : PeerProtocol.Denied;
        return allowed && await RunCommand(command) ? PeerProtocol.Ok : PeerProtocol.Denied;
    }

    private async Task<bool> AskCommandAsync(string name, string command, CancellationTokenSource connection)
    {
        if (ConfirmCommand == null) return false;
        connection.CancelAfter(ConfirmTimeout + Timeout);
        using var expiry = CancellationTokenSource.CreateLinkedTokenSource(connection.Token);
        expiry.CancelAfter(ConfirmTimeout);
        try { return await ConfirmCommand(name, command, expiry.Token).WaitAsync(expiry.Token); }
        catch (OperationCanceledException) when (!connection.IsCancellationRequested) { return false; }
        finally { expiry.Cancel(); connection.CancelAfter(Timeout); }
    }

    private async Task<bool> ConfirmAsync(string name, string code, CancellationTokenSource connection, Task gone)
    {
        if (ConfirmPair == null) return false;
        connection.CancelAfter(ConfirmTimeout + Timeout); // a person answers slower than a message
        using var expiry = CancellationTokenSource.CreateLinkedTokenSource(connection.Token);
        expiry.CancelAfter(ConfirmTimeout);
        try
        {
            var answer = ConfirmPair(new PairRequest(name, code, expiry.Token));
            await Task.WhenAny(answer, gone).WaitAsync(expiry.Token);
            return !gone.IsCompleted && await answer;
        }
        catch (OperationCanceledException) when (!connection.IsCancellationRequested) { return false; } // timed out
        finally
        {
            expiry.Cancel(); // closes the prompt
            connection.CancelAfter(Timeout);
        }
    }

    // ---- Client ----

    /// <summary>Connects, accepting only a server whose public key hashes to <paramref name="expectedKeyHash"/>.</summary>
    public async Task<PeerSession> ConnectAsync(IPAddress host, int port, string expectedKeyHash, CancellationToken ct = default,
        TimeSpan? timeout = null)
    {
        EnsureTls13Supported();
        var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout ?? Timeout);
        var client = new TcpClient(host.AddressFamily);
        SslStream? ssl = null;
        try
        {
            await client.ConnectAsync(host, port, cts.Token);
            ssl = new SslStream(client.GetStream());
            await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
            {
                TargetHost = "NullWave",
                ClientCertificates = [Certificate],
                LocalCertificateSelectionCallback = (_, _, _, _, _) => Certificate,
                EnabledSslProtocols = SslProtocols.Tls13,
                CertificateRevocationCheckMode = X509RevocationMode.NoCheck,
                AllowTlsResume = false,
                RemoteCertificateValidationCallback = (_, cert, _, _) => KeyHashOf(cert) == expectedKeyHash,
            }, cts.Token);
            if (ssl.SslProtocol != SslProtocols.Tls13) throw new AuthenticationException("TLS 1.3 was not negotiated.");
            return new PeerSession(client, ssl, cts, expectedKeyHash);
        }
        catch
        {
            ssl?.Dispose();
            client.Dispose();
            cts.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Tries each address of the invite in turn, the last one with the full timeout. An address that does not answer, or
    /// answers with another key (someone else's device at the same LAN number), is skipped; the token is only sent after
    /// the pinned handshake, so a wrong device never sees it.
    /// </summary>
    private async Task<PeerSession> ConnectToInviteAsync(PairingInvite invite, CancellationToken ct)
    {
        var hosts = invite.AllHosts.ToList();
        for (var i = 0; i < hosts.Count - 1; i++)
        {
            try { return await ConnectAsync(hosts[i], invite.Port, invite.KeyHash, ct, FirstAddressTimeout); }
            catch (Exception ex) when (!ct.IsCancellationRequested
                && ex is SocketException or IOException or AuthenticationException or OperationCanceledException)
            {
                Log.Debug("[P2P] Invite address {Index} did not work: {Error}", i, ex.GetType().Name);
            }
        }
        return await ConnectAsync(hosts[^1], invite.Port, invite.KeyHash, ct);
    }

    private static readonly TimeSpan FirstAddressTimeout = TimeSpan.FromSeconds(4);

    /// <summary>
    /// Joins from an invite: pinned connect, <paramref name="showCode"/> gets the pairing code, token, wait for the host user
    /// to allow it, remember the host, then fetch its signed profile.
    /// </summary>
    public async Task<(PairedDevice Device, ProfileSharePayload? Profile)> JoinAsync(PairingInvite invite,
        Action<string>? showCode = null, CancellationToken ct = default)
    {
        if (invite.KeyHash == _identity.PublicKeyHash) throw new PeerException(LocalizationService.Instance["Settings_Devices_OwnInvite"]);

        await using var session = await ConnectToInviteAsync(invite, ct);
        showCode?.Invoke(PeerProtocol.PairingCode(invite.KeyHash, _identity.PublicKeyHash, invite.Token));
        session.ExtendTimeout(ConfirmTimeout + Timeout + Timeout); // outlasts the host's wait, so its answer arrives
        PeerMessage paired;
        try { paired = await session.RequestAsync(new(PeerProtocol.Pair, Name: _name, Token: invite.Token) { Port = LocalEndpoint?.Port }, PeerProtocol.Paired); }
        catch (IOException) // the device is there but hangs up: that is how it treats strangers once the invite is used or expired
        {
            // Our clock may be wrong, so it only picks the explanation; whether the invite is still valid is up to the host.
            throw new PeerException(LocalizationService.Instance[_clock.GetUtcNow() >= invite.Expires ? "Settings_Devices_Expired" : "Settings_Devices_Refused"]);
        }
        session.ExtendTimeout(Timeout);
        var device = Remember(paired.Name, invite.KeyHash, invite.AllHosts.Select(h => new IPEndPoint(h, invite.Port)));
        try { return (device, await session.GetProfileAsync()); }
        catch (Exception ex) when (ex is IOException or PeerException or OperationCanceledException or FormatException or InvalidDataException)
        {
            return (device, null); // paired either way
        }
    }

    public void Dispose()
    {
        StopLinks();
        Stop();
        _certificate?.Dispose(); // also removes the temporary Windows key container
        _certificate = null;
    }
}

/// <summary>An authenticated outgoing connection. The whole session shares one timeout.</summary>
public sealed class PeerSession(TcpClient client, SslStream ssl, CancellationTokenSource cts, string keyHash) : IAsyncDisposable
{
    /// <summary>Sends one message and waits for the reply of the expected type. A decline or any other reply throws <see cref="PeerException"/>.</summary>
    public async Task<PeerMessage> RequestAsync(PeerMessage request, string expectedType)
    {
        await PeerProtocol.WriteAsync(ssl, request, cts.Token);
        // A device that hangs up shows as an error on Windows but as a normal end on Linux: one kind of error for both.
        var reply = await PeerProtocol.ReadAsync(ssl, cts.Token) ?? throw new EndOfStreamException();
        if (reply.Type == PeerProtocol.Declined) throw new PeerException(LocalizationService.Instance["Settings_Devices_Declined"]);
        if (reply.Type != expectedType) throw new PeerException(LocalizationService.Instance["Settings_Devices_Refused"]);
        return reply;
    }

    /// <summary>True if the other device ran the command. Denied is a normal answer, not an error.</summary>
    public async Task<bool> SendCommandAsync(string command)
    {
        await PeerProtocol.WriteAsync(ssl, new(PeerProtocol.Control, Command: command), cts.Token);
        var reply = await PeerProtocol.ReadAsync(ssl, cts.Token);
        return reply?.Type == PeerProtocol.Ok;
    }

    /// <summary>Gives the session more time, for a step where a person must answer.</summary>
    public void ExtendTimeout(TimeSpan fromNow) => cts.CancelAfter(fromNow);

    /// <summary>No time limit from now on: the connection becomes a <see cref="PeerLink"/> on <see cref="Stream"/>.</summary>
    internal void KeepOpen() => cts.CancelAfter(System.Threading.Timeout.InfiniteTimeSpan);
    internal Stream Stream => ssl;

    /// <summary>Null unless the profile is signed by the same key this session is pinned to.</summary>
    public async Task<ProfileSharePayload?> GetProfileAsync()
    {
        var reply = await RequestAsync(new(PeerProtocol.GetProfile), PeerProtocol.Profile);
        var payload = ProfileShareService.Decode(reply.Profile ?? "");
        return payload is { IsVerified: true }
            && IdentityService.ComputePublicKeyHash(Convert.FromBase64String(payload.PubKey)) == keyHash ? payload : null;
    }

    public async ValueTask DisposeAsync()
    {
        await ssl.DisposeAsync();
        client.Dispose();
        cts.Dispose();
    }
}
