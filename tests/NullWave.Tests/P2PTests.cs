using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Helpers.Diagnostics;
using NullWave.Helpers.Logging;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.P2P;
using NullWave.Services.Security;
using NullWave.ViewModels.Settings;
using Xunit;

namespace NullWave.Tests;

/// <summary>Phase 3 (D5). Every socket here is bound to 127.0.0.1: nothing may reach the network.</summary>
public sealed class P2PTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "nw-p2p-" + Guid.NewGuid().ToString("N"));
    private readonly FakeClock _clock = new();
    private readonly System.Collections.Generic.List<IDisposable> _owned = new();

    public P2PTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        foreach (var d in Enumerable.Reverse(_owned)) d.Dispose();
        try { Directory.Delete(_dir, true); } catch { }
    }

    private sealed class FakeClock : TimeProvider
    {
        public TimeSpan Offset;
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow + Offset;
    }

    private sealed record Peer(IdentityService Id, PreferencesService Prefs, PeerNode Node);

    private IdentityService Identity() =>
        new(new KeyStoreService(Path.Combine(_dir, Guid.NewGuid().ToString("N") + ".enc"), RandomNumberGenerator.GetBytes(32)));

    private Peer NewPeer(string name, bool listen = false)
    {
        var id = Identity();
        var prefs = new PreferencesService(Path.Combine(_dir, name + Guid.NewGuid().ToString("N") + ".json"));
        var node = new PeerNode(id, prefs,
            () => Task.FromResult(ProfileShareService.Encode(new ProfileSharePayload { Name = name }, id)), _clock, name)
        { Timeout = TimeSpan.FromSeconds(5) };
        _owned.Add(prefs);
        _owned.Add(node);
        if (listen) node.Start(IPAddress.Loopback, 0);
        return new Peer(id, prefs, node);
    }

    // ---- Handshake and pairing ----

    [Fact]
    public async Task Pairing_over_a_pinned_handshake_stores_both_sides_and_serves_hello_and_profile()
    {
        var host = NewPeer("host", listen: true);
        var guest = NewPeer("guest");

        var (device, profile) = await guest.Node.JoinAsync(host.Node.CreateInvite());

        Assert.Equal(("host", host.Id.PublicKeyHash), (device.Name, device.KeyHash));
        Assert.Equal("host", profile!.Name);
        Assert.True(profile.IsVerified);
        Assert.Equal(guest.Id.PublicKeyHash, Assert.Single(host.Prefs.Current.PairedDevices).KeyHash);

        // A later connection needs no invite, only the pinned key.
        await using (var session = await guest.Node.ConnectAsync(IPAddress.Loopback, host.Node.LocalEndpoint!.Port, host.Id.PublicKeyHash))
            Assert.Equal("host", (await session.RequestAsync(new(PeerProtocol.Hello), PeerProtocol.Hello)).Name);

        host.Node.Unpair(guest.Id.PublicKeyHash);
        Assert.Empty(host.Prefs.Current.PairedDevices);
        await Assert.ThrowsAnyAsync<Exception>(async () =>
        {
            await using var session = await guest.Node.ConnectAsync(IPAddress.Loopback, host.Node.LocalEndpoint!.Port, host.Id.PublicKeyHash);
            await session.RequestAsync(new(PeerProtocol.Hello), PeerProtocol.Hello);
        });
    }

    [Fact]
    public async Task Wrong_pin_is_rejected()
    {
        var host = NewPeer("host", listen: true);
        var guest = NewPeer("guest");
        host.Node.CreateInvite();

        await Assert.ThrowsAsync<AuthenticationException>(() =>
            guest.Node.ConnectAsync(IPAddress.Loopback, host.Node.LocalEndpoint!.Port, Identity().PublicKeyHash));
    }

    [Fact]
    public async Task Client_without_a_certificate_is_rejected()
    {
        var host = NewPeer("host", listen: true);
        var invite = host.Node.CreateInvite();

        await Assert.ThrowsAnyAsync<Exception>(async () =>
        {
            using var client = new TcpClient();
            await client.ConnectAsync(IPAddress.Loopback, invite.Port);
            await using var ssl = new SslStream(client.GetStream(), false, (_, _, _, _) => true);
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = "NullWave", EnabledSslProtocols = SslProtocols.Tls13 }, cts.Token);
            // TLS 1.3 reports a refused client certificate only on the next read.
            await PeerProtocol.WriteAsync(ssl, new(PeerProtocol.Pair, Token: invite.Token), cts.Token);
            if (await PeerProtocol.ReadAsync(ssl, cts.Token) == null) throw new IOException("closed");
        });
        Assert.Empty(host.Prefs.Current.PairedDevices);
    }

    [Fact]
    public async Task Unknown_key_gets_nothing_without_an_open_invite()
    {
        var host = NewPeer("host", listen: true);
        var guest = NewPeer("guest");

        await Assert.ThrowsAnyAsync<Exception>(async () =>
        {
            await using var session = await guest.Node.ConnectAsync(IPAddress.Loopback, host.Node.LocalEndpoint!.Port, host.Id.PublicKeyHash);
            await session.GetProfileAsync();
        });
    }

    [Fact]
    public async Task Invite_token_works_once_and_a_wrong_token_pairs_nobody()
    {
        var host = NewPeer("host", listen: true);
        var invite = host.Node.CreateInvite();

        await Assert.ThrowsAnyAsync<Exception>(() => NewPeer("guess").Node.JoinAsync(invite with { Token = new string('a', 22) }));
        await NewPeer("first").Node.JoinAsync(invite);
        await Assert.ThrowsAnyAsync<Exception>(() => NewPeer("second").Node.JoinAsync(invite));

        Assert.Equal("first", Assert.Single(host.Prefs.Current.PairedDevices).Name);
    }

    [Fact]
    public async Task Invite_expires_on_the_host_even_if_the_guest_edits_the_expiry()
    {
        var host = NewPeer("host", listen: true);
        var guest = NewPeer("guest");
        var invite = host.Node.CreateInvite();
        _clock.Offset = PeerNode.InviteLifetime + TimeSpan.FromSeconds(1);

        await Assert.ThrowsAsync<PeerException>(() => guest.Node.JoinAsync(invite));
        await Assert.ThrowsAnyAsync<Exception>(() => guest.Node.JoinAsync(invite with { Expires = invite.Expires.AddHours(1) }));
        Assert.Empty(host.Prefs.Current.PairedDevices);
    }

    [Fact]
    public async Task Repeated_failures_throttle_the_address()
    {
        var host = NewPeer("host", listen: true);
        var guest = NewPeer("guest");
        var invite = host.Node.CreateInvite();
        for (var i = 0; i < 5; i++)
            await Assert.ThrowsAnyAsync<Exception>(() => guest.Node.JoinAsync(invite with { Token = new string('a', 22) }));

        // Even the right token is refused until the window passes.
        await Assert.ThrowsAnyAsync<Exception>(() => guest.Node.JoinAsync(invite));
        _clock.Offset = TimeSpan.FromMinutes(2);
        await guest.Node.JoinAsync(invite);
    }

    // ---- Framing ----

    private static MemoryStream Frame(int length, byte[] body)
    {
        var header = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(header, length);
        return new MemoryStream([.. header, .. body]);
    }

    [Theory]
    [InlineData(PeerProtocol.MaxMessageBytes + 1)]
    [InlineData(int.MaxValue)]
    [InlineData(-1)]
    [InlineData(0)]
    public async Task Oversized_or_impossible_length_is_rejected(int length) =>
        await Assert.ThrowsAsync<InvalidDataException>(() => PeerProtocol.ReadAsync(Frame(length, []), default));

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"V\":2,\"Type\":\"hello\"}")]
    [InlineData("{\"V\":1,\"Type\":\"\"}")]
    public async Task Malformed_message_is_rejected(string json)
    {
        var body = Encoding.UTF8.GetBytes(json);
        await Assert.ThrowsAsync<InvalidDataException>(() => PeerProtocol.ReadAsync(Frame(body.Length, body), default));
    }

    [Fact]
    public void Peer_names_are_cleaned() =>
        Assert.Equal(40, PeerProtocol.CleanName("a\n\u202Eb" + new string('x', 100)).Length);

    // ---- Off by default, invites, addresses ----

    [Fact]
    public void Listener_is_off_by_default()
    {
        var peer = NewPeer("idle");
        Assert.False(peer.Node.IsListening);
        Assert.Empty(new Preferences().PairedDevices);
        using var vm = new DevicesViewModel(peer.Prefs, () => throw new InvalidOperationException("identity not needed while off"));
        Assert.False(vm.IsPairingAllowed);
        Assert.Empty(vm.InviteText);
    }

    [Fact]
    public void Loopback_override_works_only_in_dev_mode()
    {
        Assert.Equal(IPAddress.Loopback, PeerNode.BindAddress(devMode: true, "1"));
        Assert.Equal(IPAddress.Any, PeerNode.BindAddress(devMode: false, "1"));
        Assert.Equal(IPAddress.Any, PeerNode.BindAddress(devMode: true, null));
    }

    [Fact]
    public void Invite_round_trips_and_rejects_bad_input()
    {
        var invite = new PairingInvite(IPAddress.Parse("192.168.1.20"), 53318, new string('a', 64), new string('t', 22),
            DateTimeOffset.FromUnixTimeSeconds(1_800_000_000));
        var text = invite.ToString();

        Assert.True(PairingInvite.TryParse("  " + text + "\n", out var parsed));
        Assert.Equal(invite, parsed);
        foreach (var bad in new[]
        {
            text.Replace("v=1", "v=2"), text.Replace("192.168.1.20", "8.8.8.8"), text.Replace("192.168.1.20", "example.com"),
            text.Replace("p=53318", "p=0"), text.Replace(new string('a', 64), "abc"), text.Replace("&t=", "&x="),
            text + "&p=1", "nullwave://p/NW1.abc", "",
        })
            Assert.False(PairingInvite.TryParse(bad, out _), bad);
    }

    [Fact]
    public void Share_links_and_paired_devices_are_redacted()
    {
        Assert.Equal("opened nullwave://[REDACTED] now", ApiKeyRedactionEnricher.Redact("opened nullwave://pair?v=1&t=secretsecretsecret now"));
        var json = "{\"PairedDevices\":[{\"Name\":\"Friends-PC\",\"KeyHash\":\"abc\"}]}";
        Assert.DoesNotContain("Friends-PC", DiagnosticsRedactor.RedactPreferencesJson(json));
    }

    // ---- URI scheme (values only: the tests never write the registry or a .desktop file) ----

    [Fact]
    public void Scheme_registration_values_and_argument_filter()
    {
        Assert.Equal("\"C:\\App\\NullWave.exe\" \"%1\"", UriSchemeRegistrar.WindowsCommand(@"C:\App\NullWave.exe"));
        var entry = UriSchemeRegistrar.DesktopEntry("/home/u/Null Wave.AppImage");
        Assert.Contains("Exec=\"/home/u/Null Wave.AppImage\" %u\n", entry);
        Assert.Contains("MimeType=x-scheme-handler/nullwave;\n", entry);
        Assert.Equal(["nullwave://p/x"], UriSchemeRegistrar.SanitizeArgs(["nullwave://p/x", "--dev", "--home", "C:\\evil"]));
        Assert.Equal(["--dev"], UriSchemeRegistrar.SanitizeArgs(["--dev"]));
    }

    // ---- Signed profiles ----

    private static byte[] Inflate(string part)
    {
        var b64 = part.Replace('-', '+').Replace('_', '/');
        var raw = Convert.FromBase64String(b64 + new string('=', (4 - b64.Length % 4) % 4));
        using var output = new MemoryStream();
        using (var deflate = new DeflateStream(new MemoryStream(raw), CompressionMode.Decompress)) deflate.CopyTo(output);
        return output.ToArray();
    }

    private static string Pack(string json)
    {
        using var ms = new MemoryStream();
        using (var deflate = new DeflateStream(ms, CompressionLevel.Optimal, leaveOpen: true))
            deflate.Write(Encoding.UTF8.GetBytes(json));
        return Convert.ToBase64String(ms.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    [Fact]
    public void Signed_profile_verifies_and_keeps_badges()
    {
        var id = Identity();
        var text = ProfileShareService.Encode(new ProfileSharePayload { Name = "Ann", Code = "NW-FAKE-CODE", Badges = ["founder"] }, id);

        Assert.StartsWith("NW2.", text);
        var decoded = ProfileShareService.Decode("nullwave://p/" + text)!;
        Assert.True(decoded.IsVerified);
        Assert.Equal(["founder"], decoded.Badges);
        Assert.Equal(ProfileShareService.GetPublicCode(id), decoded.Code); // a claimed code is replaced
        Assert.True(ShareLink.TryParseProfile(text, out _));
    }

    [Fact]
    public void Tampered_signed_profile_fails()
    {
        var id = Identity();
        var parts = ProfileShareService.Encode(new ProfileSharePayload { Name = "Ann" }, id).Split('.');
        var json = Encoding.UTF8.GetString(Inflate(parts[1]));

        Assert.Null(ProfileShareService.Decode($"NW2.{Pack(json.Replace("Ann", "Eve"))}.{parts[2]}"));
        var swapped = System.Text.Json.Nodes.JsonNode.Parse(json)!;
        swapped["PubKey"] = Identity().PublicKeyBase64; // someone else's key, same signature
        Assert.Null(ProfileShareService.Decode($"NW2.{Pack(swapped.ToJsonString())}.{parts[2]}"));
        Assert.Null(ProfileShareService.Decode($"NW2.{parts[1]}.AAAA"));
        Assert.Null(ProfileShareService.Decode($"NW2.{parts[1]}"));
        Assert.Null(ProfileShareService.Decode($"NW1.{parts[1]}")); // downgrade: V=2 is not a legacy payload
    }

    [Fact]
    public void Legacy_NW1_decodes_as_unverified_without_badges()
    {
        var json = JsonSerializer.Serialize(new { V = 1, Name = "Old", Badges = new[] { "founder" }, PubKey = "abc", IsVerified = true });

        var decoded = ProfileShareService.Decode("NW1." + Pack(json))!;

        Assert.Equal("Old", decoded.Name);
        Assert.False(decoded.IsVerified);
        Assert.Empty(decoded.Badges);
        Assert.Empty(decoded.PubKey);
    }
}
