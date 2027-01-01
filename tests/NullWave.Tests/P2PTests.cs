using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Reflection;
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
        public TimeSpan Offset, Passed; // the computer's clock can be set; the time that passes cannot
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow + Offset;
        public override long GetTimestamp() => base.GetTimestamp() + (long)(Passed.TotalSeconds * TimestampFrequency);
    }

    private sealed record Peer(IdentityService Id, PreferencesService Prefs, PeerNode Node);

    private IdentityService Identity() =>
        new(new KeyStoreService(Path.Combine(_dir, Guid.NewGuid().ToString("N") + ".enc"), RandomNumberGenerator.GetBytes(32)));

    // The host user's answer to a pairing request; allow unless a test says otherwise.
    private Func<PairRequest, Task<bool>> _confirm = _ => Task.FromResult(true);

    private readonly System.Collections.Generic.List<string> _ran = new();
    private Func<string, CancellationToken, Task<bool>> _askCommand = (_, _) => Task.FromResult(true);

    private async Task<bool> SendAsync(Peer host, Peer guest, string command)
    {
        await using var session = await guest.Node.ConnectAsync(IPAddress.Loopback, host.Node.LocalEndpoint!.Port, host.Id.PublicKeyHash);
        return await session.SendCommandAsync(command);
    }

    private Peer NewPeer(string name, bool listen = false, TimeSpan? confirmTimeout = null, TimeProvider? clock = null)
    {
        var id = Identity();
        var prefs = new PreferencesService(Path.Combine(_dir, name + Guid.NewGuid().ToString("N") + ".json"));
        var node = new PeerNode(id, prefs,
            () => Task.FromResult(ProfileShareService.Encode(new ProfileSharePayload { Name = name }, id)), clock ?? _clock, name)
        { Timeout = TimeSpan.FromSeconds(5), RetryWaits = [TimeSpan.FromMilliseconds(100)], ConfirmTimeout = confirmTimeout ?? TimeSpan.FromSeconds(5), ConfirmPair = r => _confirm(r),
            RunCommand = c => { _ran.Add(c); return Task.FromResult(true); }, ConfirmCommand = (_, c, ct) => _askCommand(c, ct),
            NowPlaying = () => Task.FromResult<PeerNow?>(new PeerNow("Song", "Band", 200, 20, true, 70, ["A - B"])), SetVolume = v => { _ran.Add($"volume {v}"); return Task.FromResult(true); },
            GiveSync = _giveSync == null ? null : key => _giveSync(name, key) };
        _owned.Add(prefs);
        _owned.Add(node);
        if (listen) node.Start(IPAddress.Loopback, 0);
        return new Peer(id, prefs, node);
    }

    // ---- Handshake and pairing ----

    // Later versions keep the version number and add fields ("Can": what they are able to do). This one must still read them.
    [Fact]
    public async Task A_message_with_fields_from_a_later_version_is_still_read()
    {
        var body = Encoding.UTF8.GetBytes("{\"Type\":\"hello\",\"Name\":\"New PC\",\"V\":2,\"Can\":[\"link\",\"list\"],\"Id\":7,\"Port\":53318}");
        var frame = new byte[4 + body.Length];
        BinaryPrimitives.WriteInt32BigEndian(frame, body.Length);
        body.CopyTo(frame, 4);

        var message = await PeerProtocol.ReadAsync(new MemoryStream(frame), CancellationToken.None);

        Assert.Equal(("hello", "New PC"), (message!.Type, message.Name));
    }

    [Fact]
    public void A_pairing_that_times_out_says_so_in_plain_words()
    {
        var text = LocalizationService.Instance["Settings_Devices_NoAnswer"];
        Assert.Equal(text, NullWave.ViewModels.Settings.DevicesViewModel.Explain(new TaskCanceledException()));
        Assert.Equal(text, NullWave.ViewModels.Settings.DevicesViewModel.Explain(new System.Net.Sockets.SocketException(10061)));
        Assert.Equal("fixed", NullWave.ViewModels.Settings.DevicesViewModel.Explain(new PeerException("fixed")));
    }

    [Fact]
    public async Task Pairing_over_a_pinned_handshake_stores_both_sides_and_serves_hello_and_profile()
    {
        var host = NewPeer("host", listen: true);
        var guest = NewPeer("guest");
        PairRequest? asked = null;
        _confirm = r => { asked = r; return Task.FromResult(true); };
        string? guestCode = null;

        var (device, profile) = await guest.Node.JoinAsync(host.Node.CreateInvite(), c => guestCode = c);

        Assert.Equal("guest", asked!.Name);
        Assert.Matches("^[0-9]{3} [0-9]{3}$", guestCode!);
        Assert.Equal(guestCode, asked.Code); // both screens show the same code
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
    public async Task Remote_commands_follow_the_access_level_of_the_paired_device()
    {
        var host = NewPeer("host", listen: true);
        var guest = NewPeer("guest");
        await guest.Node.JoinAsync(host.Node.CreateInvite(), _ => { });
        var key = guest.Id.PublicKeyHash;

        Assert.Equal(DeviceAccess.ReadOnly, host.Prefs.Current.PairedDevices.Single().Access);
        Assert.False(await SendAsync(host, guest, "pause")); // read-only: refused
        Assert.Empty(_ran);

        host.Node.SetAccess(key, DeviceAccess.Full);
        Assert.True(await SendAsync(host, guest, "pause"));
        Assert.False(await SendAsync(host, guest, "format-disk")); // not on the list
        Assert.Equal(["pause"], _ran);

        host.Node.SetAccess(key, DeviceAccess.Ask);
        _askCommand = (_, _) => Task.FromResult(false);
        Assert.False(await SendAsync(host, guest, "next"));
        _askCommand = (_, _) => Task.FromResult(true);
        Assert.True(await SendAsync(host, guest, "next"));
        Assert.Equal(["pause", "next"], _ran);
    }

    [Fact]
    public async Task An_unanswered_ask_is_a_denial_and_re_pairing_keeps_the_access_level()
    {
        var host = NewPeer("host", listen: true, confirmTimeout: TimeSpan.FromMilliseconds(300));
        var guest = NewPeer("guest");
        await guest.Node.JoinAsync(host.Node.CreateInvite(), _ => { });
        host.Node.SetAccess(guest.Id.PublicKeyHash, DeviceAccess.Ask);
        _askCommand = async (_, ct) => { await Task.Delay(Timeout.Infinite, ct); return true; };

        Assert.False(await SendAsync(host, guest, "play"));
        Assert.Empty(_ran);

        await guest.Node.JoinAsync(host.Node.CreateInvite(), _ => { });
        Assert.Equal(DeviceAccess.Ask, host.Prefs.Current.PairedDevices.Single().Access);
    }

    [Fact]
    public void Pairing_code_changes_with_either_key_or_the_token()
    {
        string host = new('a', 64), guest = new('b', 64), token = new('t', 22);
        var code = PeerProtocol.PairingCode(host, guest, token);

        Assert.Equal(code, PeerProtocol.PairingCode(host, guest, token));
        Assert.NotEqual(code, PeerProtocol.PairingCode(new string('c', 64), guest, token));
        Assert.NotEqual(code, PeerProtocol.PairingCode(host, new string('c', 64), token));
        Assert.NotEqual(code, PeerProtocol.PairingCode(host, guest, new string('u', 22)));
        Assert.NotEqual(code, PeerProtocol.PairingCode(guest, host, token)); // roles are part of it
    }

    [Theory]
    [InlineData(false)] // Deny
    [InlineData(true)]  // no answer within the timeout
    public async Task Declined_or_unanswered_pairing_stores_nothing_and_uses_up_the_token(bool timeout)
    {
        var host = NewPeer("host", listen: true, confirmTimeout: TimeSpan.FromMilliseconds(300));
        var guest = NewPeer("guest");
        var invite = host.Node.CreateInvite();
        var expired = false;
        _confirm = r =>
        {
            r.Expired.Register(() => expired = true);
            return timeout ? new TaskCompletionSource<bool>().Task : Task.FromResult(false);
        };

        var ex = await Assert.ThrowsAsync<PeerException>(() => guest.Node.JoinAsync(invite));

        Assert.Equal(LocalizationService.Instance["Settings_Devices_Declined"], ex.Message);
        Assert.True(expired); // the prompt is told to close
        Assert.Empty(host.Prefs.Current.PairedDevices);
        Assert.Empty(guest.Prefs.Current.PairedDevices);

        _confirm = _ => Task.FromResult(true);
        await Assert.ThrowsAnyAsync<Exception>(() => guest.Node.JoinAsync(invite));
        Assert.Empty(host.Prefs.Current.PairedDevices);
        Assert.Empty(guest.Prefs.Current.PairedDevices);
    }

    [Fact]
    public async Task Guest_leaving_during_the_prompt_closes_it_and_a_late_allow_stores_nothing()
    {
        var host = NewPeer("host", listen: true);
        var guest = NewPeer("guest");
        var asked = new TaskCompletionSource<PairRequest>(TaskCreationOptions.RunContinuationsAsynchronously);
        var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _confirm = r => { r.Expired.Register(() => closed.TrySetResult()); asked.TrySetResult(r); return answer.Task; };

        using var leave = new CancellationTokenSource();
        var join = guest.Node.JoinAsync(host.Node.CreateInvite(), ct: leave.Token);
        await asked.Task.WaitAsync(TimeSpan.FromSeconds(5));
        leave.Cancel();
        await Assert.ThrowsAnyAsync<Exception>(() => join);

        await closed.Task.WaitAsync(TimeSpan.FromSeconds(3)); // well before the 5 s prompt timeout
        answer.TrySetResult(true);
        Assert.Empty(host.Prefs.Current.PairedDevices);
    }

    [Fact]
    public async Task Host_without_a_confirmation_handler_declines()
    {
        var id = Identity();
        using var prefs = new PreferencesService(Path.Combine(_dir, "bare.json"));
        using var host = new PeerNode(id, prefs, () => Task.FromResult(""), _clock, "bare") { Timeout = TimeSpan.FromSeconds(5) };
        host.Start(IPAddress.Loopback, 0);

        await Assert.ThrowsAsync<PeerException>(() => NewPeer("guest").Node.JoinAsync(host.CreateInvite()));
        Assert.Empty(prefs.Current.PairedDevices);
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

    // The end time in the invite comes from the host's clock. Only the host decides: a PC with a wrong clock must still be able to join.
    [Fact]
    public async Task A_guest_whose_clock_is_fast_can_still_use_a_new_invite()
    {
        var host = NewPeer("host", listen: true);
        var guest = NewPeer("guest", clock: new FakeClock { Offset = TimeSpan.FromMinutes(10) });

        await guest.Node.JoinAsync(host.Node.CreateInvite());
        Assert.Single(host.Prefs.Current.PairedDevices);

        var late = host.Node.CreateInvite();
        _clock.Offset = PeerNode.InviteLifetime + TimeSpan.FromSeconds(1);
        var ex = await Assert.ThrowsAsync<PeerException>(() => NewPeer("other").Node.JoinAsync(late));
        Assert.Equal(LocalizationService.Instance["Settings_Devices_Expired"], ex.Message); // really too old: still says so
    }

    [Fact]
    public async Task A_clock_set_back_does_not_make_an_invite_live_longer()
    {
        var host = NewPeer("host", listen: true);
        var guest = NewPeer("guest");
        var invite = host.Node.CreateInvite();
        _clock.Offset = -TimeSpan.FromHours(2);
        _clock.Passed = PeerNode.InviteLifetime + TimeSpan.FromSeconds(1);

        await Assert.ThrowsAnyAsync<Exception>(() => guest.Node.JoinAsync(invite));
        Assert.Empty(host.Prefs.Current.PairedDevices);
    }

    [Fact]
    public async Task A_clock_set_back_does_not_keep_an_address_throttled()
    {
        var host = NewPeer("host", listen: true);
        var invite = host.Node.CreateInvite();
        for (var i = 0; i < 5; i++)
            await Assert.ThrowsAnyAsync<Exception>(() => NewPeer($"guess{i}").Node.JoinAsync(invite with { Token = new string('a', 22) }));
        await Assert.ThrowsAnyAsync<Exception>(() => NewPeer("held").Node.JoinAsync(invite));
        _clock.Offset = -TimeSpan.FromHours(2);
        _clock.Passed = TimeSpan.FromMinutes(2);

        await NewPeer("later").Node.JoinAsync(host.Node.CreateInvite());
        Assert.Equal("later", Assert.Single(host.Prefs.Current.PairedDevices).Name);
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

    // ---- Lists and remote (docs/PAIRING.md, steps 4 and 5a) ----

    private static SharedList BigList(int songs) => new("Winter", Enumerable.Range(0, songs)
        .Select(i => new SharedSong($"Song {i}", "Band") { Url = $"https://youtu.be/{i:00000000000}", Note = Convert.ToBase64String(RandomNumberGenerator.GetBytes(300)) }).ToList());

    [Fact]
    public async Task A_friend_can_send_a_list_and_it_arrives_whole_after_the_user_accepts()
    {
        var (host, guest) = await LinkedPair();
        ListOffer? offer = null;
        host.Node.ListOffered += o => offer = o;
        var cover = Path.Combine(_dir, "cover.png");
        using (var bmp = new SkiaSharp.SKBitmap(900, 600))
        {
            bmp.Erase(SkiaSharp.SKColors.Teal);
            using var png = bmp.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
            File.WriteAllBytes(cover, png.ToArray());
        }
        var list = BigList(700); // several parts of 40 KB
        Assert.True(guest.Node.Can(host.Id.PublicKeyHash, PeerProtocol.CanList));

        Assert.True(await guest.Node.OfferListAsync(host.Id.PublicKeyHash, list, [cover, null]));
        Assert.Equal(("guest", "Winter", 700), (offer!.DeviceName, offer.Name, offer.Count));
        Assert.True(offer.Parts > 3);
        Assert.False(await guest.Node.OfferListAsync(host.Id.PublicKeyHash, list, [])); // one unanswered offer at a time

        var got = await host.Node.FetchListAsync(offer);
        Assert.Equal(list.Songs.Select(s => (s.Title, s.Url, s.Note)), got.Songs.Select(s => (s.Title, s.Url, s.Note)));
        using (var picture = SkiaSharp.SKBitmap.Decode(await host.Node.FetchCoverAsync(offer, 0))) Assert.Equal((256, 170), (picture.Width, picture.Height));
        Assert.Null(await host.Node.FetchCoverAsync(offer, 1));
        await Assert.ThrowsAsync<IOException>(() => host.Node.FetchCoverAsync(offer, 2)); // not in the list

        Assert.True(await guest.Node.OfferListAsync(host.Id.PublicKeyHash, list, [])); // answered: the next one may come
        host.Node.DeclineList(offer!);
        Assert.True(await guest.Node.OfferListAsync(host.Id.PublicKeyHash, list, []));
    }

    [Fact]
    public async Task A_list_is_only_given_to_the_device_it_was_offered_to_and_only_for_half_an_hour()
    {
        var (host, guest) = await LinkedPair();
        ListOffer? offer = null;
        host.Node.ListOffered += o => offer = o;
        var third = NewPeer("third");
        await third.Node.JoinAsync(host.Node.CreateInvite());
        third.Node.StartLinks();
        await Until(() => Online(third, host), "third online");

        await host.Node.OfferListAsync(guest.Id.PublicKeyHash, BigList(1), []); // nobody listens for lists there
        await guest.Node.OfferListAsync(host.Id.PublicKeyHash, BigList(1), []);
        var link = third.Node.LinkOf(host.Id.PublicKeyHash)!;
        Assert.Equal(PeerProtocol.Denied, (await link.RequestAsync(new(PeerProtocol.ListGet) { List = offer!.Id, Part = 0 }, TimeSpan.FromSeconds(5))).Type);

        _clock.Offset = TimeSpan.FromMinutes(31);
        await Assert.ThrowsAsync<IOException>(() => host.Node.FetchListAsync(offer));
    }

    [Fact]
    public void A_list_carries_no_paths_and_what_arrives_is_cleaned()
    {
        var file = new Track { Title = "T", Artist = "A", FilePath = @"C:\Users\me\song.mp3", Url = @"C:\Users\me\song.mp3", Notes = "private", IsFavorite = true, PlayCount = 9 };
        var plain = SharedList.From("L", null, [new Track { Title = " " }, file, new Track { Title = "R", MediaType = MediaType.Radio }], notes: false, favorites: false, covers: true).Songs.Single();
        Assert.Equal((null, null, false, false), (plain.Url, plain.Note, plain.Favorite, plain.HasCover));
        Assert.DoesNotContain("Users", JsonSerializer.Serialize(plain));
        Assert.Equal("private", SharedList.From("L", null, [file], notes: true, favorites: true, covers: false).Songs.Single().Note);

        var evil = new SharedList("a\u202Eb\n", [new("x\0y", new string('z', 5000)) { Url = "http://127.0.0.1/", Seconds = -5, RecordingId = "../..", Tags = ["ok", " "] }, new(" ", "A"), new("t", "a") { Url = "file:///c:/x" }]);
        var clean = SharedList.Decode(evil.Encode());
        Assert.Equal(("ab", 2), (clean.Name, clean.Songs.Count));
        var song = clean.Songs[0];
        Assert.Equal(("x y", 300, null, 0, null, "ok"), (song.Title, song.Artist.Length, song.Url, song.Seconds, song.RecordingId, song.Tags!.Single()));
        Assert.Null(clean.Songs[1].Url);

        Assert.Throws<InvalidDataException>(() => SharedList.Decode([1, 2, 3]));
        Assert.Throws<InvalidDataException>(() => SharedList.Decode(new SharedList("L", []).Encode()));
        Assert.Throws<InvalidDataException>(() => SharedList.Decode(new SharedList("L", [new("t", new string('a', 17 * 1024 * 1024))]).Encode())); // tiny when packed
        Assert.Null(SharedList.CleanCover([1, 2, 3]));
    }

    // ---- Library sync ----

    private Func<string, string, Task<byte[]?>>? _giveSync = (_, _) => Task.FromResult<byte[]?>(null);

    [Fact]
    public async Task Sync_data_arrives_whole_and_only_at_an_own_device()
    {
        var data = RandomNumberGenerator.GetBytes(300_000);
        _giveSync = (_, _) => Task.FromResult<byte[]?>(data);
        var (host, guest) = await LinkedPair();
        Assert.True(guest.Node.Can(host.Id.PublicKeyHash, PeerProtocol.CanSync));
        Assert.Null(await guest.Node.FetchSyncAsync(host.Id.PublicKeyHash)); // a friend's device

        host.Node.SetMine(guest.Id.PublicKeyHash, true);
        Assert.Equal(data, await guest.Node.FetchSyncAsync(host.Id.PublicKeyHash));

        _giveSync = (_, _) => Task.FromResult<byte[]?>(null); // switched off there
        Assert.Null(await guest.Node.FetchSyncAsync(host.Id.PublicKeyHash));
    }

    [Fact]
    public async Task A_part_of_an_older_answer_is_refused_and_a_cut_connection_only_means_try_again()
    {
        var data = RandomNumberGenerator.GetBytes(200_000);
        var (cut, asked) = (0, 0);
        _giveSync = (_, _) => { asked++; return Task.FromResult<byte[]?>(data); };
        var (host, guest) = await LinkedPair();
        host.Node.SetMine(guest.Id.PublicKeyHash, true);
        var link = guest.Node.LinkOf(host.Id.PublicKeyHash)!;
        var first = await link.RequestAsync(new(PeerProtocol.SyncGet) { Part = 0 }, TimeSpan.FromSeconds(5));
        Assert.Equal(5, first.Count);
        await link.RequestAsync(new(PeerProtocol.SyncGet) { Part = 0 }, TimeSpan.FromSeconds(5));
        Assert.Equal(PeerProtocol.Denied, (await link.RequestAsync(new(PeerProtocol.SyncGet) { Part = 1, List = first.List }, TimeSpan.FromSeconds(5))).Type);
        Assert.Equal(PeerProtocol.Denied, (await link.RequestAsync(new(PeerProtocol.SyncGet) { Part = 99, List = "x" }, TimeSpan.FromSeconds(5))).Type);

        for (var parts = 0; parts < 4; parts++) // after the first, second, third and fourth of five
        {
            await Until(() => Online(guest, host), "online again");
            var before = guest.Node.LinkOf(host.Id.PublicKeyHash)!;
            var left = parts;
            await Assert.ThrowsAnyAsync<IOException>(() => guest.Node.FetchSyncAsync(host.Id.PublicKeyHash, onPart: () => { if (left-- == 0) { before.Close(); cut++; } }));
        }
        Assert.Equal(4, cut);
        await Until(() => Online(guest, host), "online again");
        Assert.Empty((System.Collections.IDictionary)typeof(PeerNode).GetField("_syncData", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(host.Node)!); // up to 16 MB for each device
        Assert.Equal(data, await guest.Node.FetchSyncAsync(host.Id.PublicKeyHash));
        Assert.Equal(7, asked);
    }

    [Fact]
    public async Task A_device_says_that_something_changed_but_a_friend_is_not_heard()
    {
        var (host, guest) = await LinkedPair();
        var heard = new System.Collections.Generic.List<string>();
        host.Node.SyncWanted += heard.Add;
        await guest.Node.TellSyncAsync(host.Id.PublicKeyHash);
        Assert.Empty(heard);
        host.Node.SetMine(guest.Id.PublicKeyHash, true);
        await guest.Node.TellSyncAsync(host.Id.PublicKeyHash);
        Assert.Equal([guest.Id.PublicKeyHash], heard);
    }

    [Fact]
    public async Task A_version_without_sync_is_never_asked()
    {
        _giveSync = null;
        var (host, guest) = await LinkedPair();
        host.Node.SetMine(guest.Id.PublicKeyHash, true);
        Assert.False(guest.Node.Can(host.Id.PublicKeyHash, PeerProtocol.CanSync));
        await Assert.ThrowsAsync<IOException>(() => guest.Node.FetchSyncAsync(host.Id.PublicKeyHash));
    }

    [Fact]
    public async Task Pairing_again_keeps_what_is_synced()
    {
        var (host, guest) = await LinkedPair();
        host.Prefs.Update(p => p.PairedDevices = [.. p.PairedDevices.Select(d => d with { IsMine = true, Sync = NullWave.Services.Sync.SyncKinds.Favorites, SyncAccepted = "me", EndedByPeer = true })]);
        await guest.Node.JoinAsync(host.Node.CreateInvite());
        Assert.Equal((true, NullWave.Services.Sync.SyncKinds.Favorites, "me", false), (Saved(host).IsMine, Saved(host).Sync, Saved(host).SyncAccepted, Saved(host).EndedByPeer));
    }

    [Fact]
    public async Task The_remote_sees_and_does_only_what_the_owner_allows()
    {
        var (host, guest) = await LinkedPair();
        var (toHost, key) = (host.Id.PublicKeyHash, guest.Id.PublicKeyHash);
        Assert.Null(await guest.Node.GetNowAsync(toHost)); // a friend sees nothing at first
        Assert.Equal(RemoteResult.Denied, await guest.Node.SendCommandAsync(toHost, "pause"));

        host.Node.SetAccess(key, DeviceAccess.Ask);
        var now = await guest.Node.GetNowAsync(toHost);
        Assert.Equal(("Song", 70, DeviceAccess.Ask), (now!.Title, now.Volume, now.Control));
        Assert.Equal(RemoteResult.Done, await guest.Node.SendCommandAsync(toHost, "next"));
        Assert.Equal(RemoteResult.Denied, await guest.Node.SendCommandAsync(toHost, PeerProtocol.Volume, 10)); // not asked for every step of a slider

        host.Node.SetMine(key, true);
        Assert.Equal(RemoteResult.Done, await guest.Node.SendCommandAsync(toHost, PeerProtocol.Volume, 10));
        Assert.Equal(RemoteResult.Denied, await guest.Node.SendCommandAsync(toHost, PeerProtocol.Volume, 101));
        Assert.Equal(["next", "volume 10"], _ran);

        guest.Node.StopLinks();
        await Until(() => !Online(guest, host), "offline");
        Assert.Equal(RemoteResult.Unreachable, await guest.Node.SendCommandAsync(toHost, "next"));
    }

    // ---- Lasting connections ----

    private static async Task Until(Func<bool> condition, string what)
    {
        for (var i = 0; i < 200; i++)
        {
            if (condition()) return;
            await Task.Delay(50);
        }
        Assert.Fail("Did not happen within 10 seconds: " + what);
    }

    private async Task<(Peer Host, Peer Guest)> LinkedPair(bool guestListens = false)
    {
        var host = NewPeer("host", listen: true);
        var guest = NewPeer("guest", listen: guestListens);
        await guest.Node.JoinAsync(host.Node.CreateInvite());
        host.Node.StartLinks();
        guest.Node.StartLinks();
        await Until(() => Online(host, guest) && Online(guest, host), "both online");
        return (host, guest);
    }

    private static bool Online(Peer here, Peer other) => here.Node.IsOnline(other.Id.PublicKeyHash);
    private static PairedDevice Saved(Peer here) => here.Prefs.Current.PairedDevices.Single();

    [Fact]
    public async Task A_lasting_connection_works_in_both_directions_when_only_one_side_can_connect()
    {
        var (host, guest) = await LinkedPair(); // the guest does not listen, like a PC behind a firewall
        var ask = new PeerMessage(PeerProtocol.GetProfile);

        var fromHost = guest.Node.LinkOf(host.Id.PublicKeyHash)!.RequestAsync(ask, TimeSpan.FromSeconds(5));
        var fromGuest = host.Node.LinkOf(guest.Id.PublicKeyHash)!.RequestAsync(ask, TimeSpan.FromSeconds(5));

        Assert.Equal("host", ProfileShareService.Decode((await fromHost).Profile!)!.Name);
        Assert.Equal("guest", ProfileShareService.Decode((await fromGuest).Profile!)!.Name);
    }

    [Fact]
    public async Task When_both_sides_connect_one_connection_stays()
    {
        var (host, guest) = await LinkedPair(guestListens: true);
        await Until(() => Saved(host).Addresses.Length > 0, "the host knows where the guest listens");
        await Task.Delay(500); // time for a second connection to appear and settle

        var a = host.Node.LinkOf(guest.Id.PublicKeyHash);
        var b = guest.Node.LinkOf(host.Id.PublicKeyHash);
        Assert.NotEqual(a!.OpenedHere, b!.OpenedHere); // two ends of the same connection
        await Task.Delay(500);
        Assert.Same(a, host.Node.LinkOf(guest.Id.PublicKeyHash)); // and it does not flap
    }

    [Fact]
    public async Task A_device_comes_back_by_itself_after_the_other_one_restarted()
    {
        var (host, guest) = await LinkedPair();
        var port = host.Node.LocalEndpoint!.Port;

        host.Node.Stop();
        await Until(() => !Online(guest, host), "guest notices");
        Assert.NotNull(Saved(guest).LastSeenUtc);
        host.Node.Start(IPAddress.Loopback, port);
        await Until(() => Online(guest, host), "online again");

        guest.Node.StopLinks(); // off and on at once must not leave the device without a search
        guest.Node.StartLinks();
        await Until(() => Online(guest, host) && Online(host, guest), "online after switching off and on");
    }

    [Fact]
    public async Task Removing_a_device_disconnects_it_and_tells_it()
    {
        var (host, guest) = await LinkedPair();

        host.Node.Unpair(guest.Id.PublicKeyHash);

        await Until(() => Saved(guest).EndedByPeer, "guest is told");
        Assert.False(Online(guest, host));
        await Task.Delay(400);
        Assert.False(Online(host, guest)); // and it does not come back

        await guest.Node.JoinAsync(host.Node.CreateInvite());
        await Until(() => Online(guest, host), "online after pairing again");
        Assert.False(Saved(guest).EndedByPeer);
    }

    [Fact]
    public async Task A_device_that_cannot_keep_a_connection_is_only_marked_as_seen()
    {
        var host = NewPeer("old", listen: true); // links off: its hello has no "Can", like 0.7.0
        var guest = NewPeer("guest");
        await guest.Node.JoinAsync(host.Node.CreateInvite());
        _clock.Offset = TimeSpan.FromHours(1);
        guest.Node.StartLinks();

        await Until(() => Saved(guest).LastSeenUtc > DateTime.UtcNow.AddMinutes(30), "seen");
        Assert.False(Online(guest, host));
        await Assert.ThrowsAsync<PeerException>(async () => // asking for it anyway is refused
        {
            await using var session = await guest.Node.ConnectAsync(IPAddress.Loopback, host.Node.LocalEndpoint!.Port, host.Id.PublicKeyHash);
            await session.RequestAsync(new(PeerProtocol.Link), PeerProtocol.Ok);
        });
    }

    [Fact]
    public async Task A_new_device_is_a_friends_and_marking_it_as_mine_sets_what_it_may_do()
    {
        var host = NewPeer("host", listen: true);
        var guest = NewPeer("guest");
        await guest.Node.JoinAsync(host.Node.CreateInvite());
        var key = guest.Id.PublicKeyHash;
        Assert.Equal((false, DeviceAccess.ReadOnly), (Saved(host).IsMine, Saved(host).Access));

        host.Node.SetMine(key, true);
        Assert.Equal((true, DeviceAccess.Full), (Saved(host).IsMine, Saved(host).Access));
        await guest.Node.JoinAsync(host.Node.CreateInvite());
        Assert.True(Saved(host).IsMine); // pairing again keeps it

        host.Node.SetMine(key, false);
        Assert.Equal((false, DeviceAccess.ReadOnly), (Saved(host).IsMine, Saved(host).Access));
    }

    [Fact]
    public async Task A_used_invite_is_named_as_the_reason()
    {
        var host = NewPeer("host", listen: true);
        var invite = host.Node.CreateInvite();
        await NewPeer("first").Node.JoinAsync(invite);

        var ex = await Assert.ThrowsAsync<PeerException>(() => NewPeer("second").Node.JoinAsync(invite));

        Assert.Equal(LocalizationService.Instance["Settings_Devices_Refused"], ex.Message);
    }

    // Two ends of a plain local connection, to test PeerLink without a handshake.
    private async Task<(Stream A, Stream B)> StreamPair()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var a = new TcpClient();
        await a.ConnectAsync((IPEndPoint)listener.LocalEndpoint);
        var b = await listener.AcceptTcpClientAsync();
        _owned.Add(a);
        _owned.Add(b);
        return (a.GetStream(), b.GetStream());
    }

    private static Task<PeerMessage> Echo(PeerMessage m, CancellationToken _) => Task.FromResult(new PeerMessage(PeerProtocol.Ok, Name: m.Name));

    [Fact]
    public async Task A_silent_connection_ends_and_a_sign_of_life_keeps_it()
    {
        var (a, b) = await StreamPair();
        var link = new PeerLink(a, true, Echo) { SilenceLimit = TimeSpan.FromMilliseconds(600), PingInterval = TimeSpan.FromMilliseconds(100) };
        var run = link.RunAsync(default);
        for (var i = 0; i < 6; i++)
        {
            await PeerProtocol.WriteAsync(b, new(PeerProtocol.Ping), default);
            await Task.Delay(200);
        }
        Assert.False(run.IsCompleted); // twice the limit has passed, but it was not silent

        var waiting = link.RequestAsync(new(PeerProtocol.Hello), TimeSpan.FromSeconds(10));
        await run.WaitAsync(TimeSpan.FromSeconds(5)); // the other end stays connected but says nothing
        Assert.True(DateTime.UtcNow - link.LastHeardUtc > TimeSpan.FromMilliseconds(500)); // the silence does not count as "seen"
        await Assert.ThrowsAsync<IOException>(() => waiting);
    }

    [Fact]
    public async Task A_link_survives_unknown_requests_and_ends_a_flood()
    {
        var (a, b) = await StreamPair();
        var run = new PeerLink(a, true, Echo).RunAsync(default);

        await PeerProtocol.WriteAsync(b, new("from-the-future"), default); // no number: ignored
        await PeerProtocol.WriteAsync(b, new(PeerProtocol.Hello, Name: "x") { Id = 7 }, default);
        var reply = await PeerProtocol.ReadAsync(b, default);
        Assert.Equal((7, "x"), (reply!.Re, reply.Name));

        try { for (var i = 0; i < 1000; i++) await PeerProtocol.WriteAsync(b, new(PeerProtocol.Ping), default); }
        catch (IOException) { }
        await run.WaitAsync(TimeSpan.FromSeconds(5));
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
    [InlineData("{\"V\":2,\"Type\":\"\"}")]
    public async Task Malformed_message_is_rejected(string json)
    {
        var body = Encoding.UTF8.GetBytes(json);
        await Assert.ThrowsAsync<InvalidDataException>(() => PeerProtocol.ReadAsync(Frame(body.Length, body), default));
    }

    [Theory]
    [InlineData("{\"V\":1,\"Type\":\"pair\",\"Token\":\"x\"}")] // v1 paired without confirmation
    [InlineData("{\"V\":3,\"Type\":\"hello\"}")]
    public async Task Other_protocol_version_is_refused_with_a_clear_message(string json)
    {
        var body = Encoding.UTF8.GetBytes(json);
        var ex = await Assert.ThrowsAsync<PeerException>(() => PeerProtocol.ReadAsync(Frame(body.Length, body), default));
        Assert.Equal(PeerProtocol.OtherVersionMessage, ex.Message);

        var v1 = "nullwave://pair?v=1&h=192.168.1.20&p=53318&k=" + new string('a', 64) + "&t=" + new string('t', 22) + "&e=1800000000";
        Assert.False(PairingInvite.TryParse(v1, out _));
        Assert.True(PairingInvite.IsOtherVersion(v1));
        Assert.False(PairingInvite.IsOtherVersion(v1.Replace("v=1", "v=2")));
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

    [Theory]
    [InlineData("100.63.255.255", false)]
    [InlineData("100.64.0.0", true)]
    [InlineData("100.101.102.103", true)]
    [InlineData("100.127.255.255", true)]
    [InlineData("100.128.0.0", false)]
    [InlineData("8.8.8.8", false)]
    public void Vpn_addresses_are_100_64_slash_10_only(string ip, bool expected) =>
        Assert.Equal(expected, PairingInvite.IsLocalAddress(IPAddress.Parse(ip)));

    [Fact]
    public void An_invite_can_carry_a_second_address_but_never_a_public_one()
    {
        var invite = new PairingInvite(IPAddress.Parse("192.168.1.20"), 53318, new string('a', 64), new string('t', 22),
            DateTimeOffset.FromUnixTimeSeconds(1_800_000_000)) { OtherHosts = [IPAddress.Parse("100.101.102.103")] };
        var text = invite.ToString();

        Assert.Contains("h=192.168.1.20,100.101.102.103&", text);
        Assert.True(PairingInvite.TryParse(text, out var parsed));
        Assert.Equal(IPAddress.Parse("192.168.1.20"), parsed!.Host);
        Assert.Equal([IPAddress.Parse("100.101.102.103")], parsed.OtherHosts);
        Assert.False(PairingInvite.TryParse(text.Replace("100.101.102.103", "8.8.8.8"), out _));
    }

    [Fact]
    public async Task Join_moves_on_to_the_next_address_when_the_first_does_not_answer()
    {
        var host = NewPeer("host", listen: true);
        var guest = NewPeer("guest");
        _confirm = _ => Task.FromResult(true);
        var invite = host.Node.CreateInvite();
        // 127.0.0.2 has nothing listening: refused at once, then the real address is tried.
        var twoAddresses = invite with { Host = IPAddress.Parse("127.0.0.2"), OtherHosts = [invite.Host] };

        var (device, _) = await guest.Node.JoinAsync(twoAddresses);

        Assert.Equal("host", device.Name);
    }

    [Fact]
    public async Task Join_skips_an_address_that_answers_with_another_key_and_never_sends_it_the_token()
    {
        var stranger = NewPeer("stranger", listen: true); // someone else's device on the same address as the invite's first host
        var port = stranger.Node.LocalEndpoint!.Port;
        var host = NewPeer("host");
        host.Node.Start(IPAddress.Parse("127.0.0.2"), port);
        var asked = new List<string>();
        _confirm = r => { asked.Add(r.Name); return Task.FromResult(true); };
        var real = host.Node.CreateInvite();
        var invite = real with { Host = IPAddress.Loopback, OtherHosts = [real.Host] };

        var (device, _) = await guest().Node.JoinAsync(invite);

        Assert.Equal("host", device.Name);
        Assert.Empty(stranger.Prefs.Current.PairedDevices);
        Assert.Single(asked); // only the real host was ever asked
        Peer guest() => NewPeer("guest");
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
            text.Replace("v=2", "v=1"), text.Replace("192.168.1.20", "8.8.8.8"), text.Replace("192.168.1.20", "example.com"),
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
        Assert.DoesNotContain("NoDisplay", entry);
        Assert.DoesNotContain("Icon=", entry);
        Assert.Contains("\nStartupWMClass=NullWave\n", entry); // GNOME shows a gear instead of the logo without it
        Assert.Contains("Icon=/home/u/.local/share/icons/nullwave.png\n", UriSchemeRegistrar.DesktopEntry("/a.AppImage", "/home/u/.local/share/icons/nullwave.png"));
        Assert.Equal(["nullwave://p/x"], UriSchemeRegistrar.SanitizeArgs(["nullwave://p/x", "--dev", "--home", "C:\\evil"]));
        Assert.Equal(["--dev"], UriSchemeRegistrar.SanitizeArgs(["--dev"]));
    }

    [Theory]
    [InlineData("/home/u/NullWave.AppImage", "/tmp/.mount_x/usr/bin/NullWave", false, "/home/u/NullWave.AppImage")]
    [InlineData(null, "/home/u/Apps/NullWave/NullWave", false, "/home/u/Apps/NullWave/NullWave")] // the tar.gz
    [InlineData(null, "/opt/nullwave/NullWave", true, null)]                                      // a package brought its own entry
    [InlineData(null, "/home/u/src/NullWave/bin/Debug/net10.0/NullWave", false, null)]            // dotnet run
    [InlineData(null, "/usr/lib/dotnet/dotnet", false, null)]
    [InlineData(null, null, false, null)]
    public void The_menu_entry_is_for_the_program_the_user_starts(string? appImage, string? process, bool packaged, string? expected) =>
        Assert.Equal(expected, UriSchemeRegistrar.ProgramForMenu(appImage, process, packaged));

    [Fact]
    public void The_logo_for_the_desktop_entry_is_inside_the_app()
    {
        using var s = typeof(UriSchemeRegistrar).Assembly.GetManifestResourceStream("NullWave.Assets.Logo.nullwave-256.png");
        Assert.NotNull(s);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, new[] { (byte)s!.ReadByte(), (byte)s.ReadByte(), (byte)s.ReadByte(), (byte)s.ReadByte() });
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
