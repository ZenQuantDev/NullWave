using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Models;
using Serilog;

namespace NullWave.Services.P2P;

/// <summary>A device wants to give this one a list of songs. Nothing is fetched until the user says so.</summary>
public sealed record ListOffer(string KeyHash, string DeviceName, string Id, string Name, int Count, int Parts);

/// <summary>What the other device is playing. <see cref="Control"/>: what we may do there.</summary>
public sealed record PeerNow(string? Title, string? Artist, int Seconds, int Position, bool Playing, int Volume, string[]? Next)
{
    public DeviceAccess Control { get; init; }
}

// What two devices do over a lasting connection: send a list of songs (step 5a) and remote control (step 4). See docs/PAIRING.md.
public sealed partial class PeerNode
{
    private const int PartBytes = 40 * 1024; // as base64 inside one 64 KB message
    private const int MaxOffersPerDevice = 4;
    private static readonly TimeSpan OfferLifetime = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan Pace = TimeSpan.FromMilliseconds(15); // stays under PeerLink's limit of messages per second

    private sealed record SentOffer(string KeyHash, string Id, byte[] Data, IReadOnlyList<string?> Covers, DateTimeOffset Made);

    private readonly List<SentOffer> _sent = new();                            // guarded by _gate
    private readonly ConcurrentDictionary<string, string> _received = new();   // key hash → id of the offer the user has not answered yet
    private readonly ConcurrentDictionary<string, string[]> _can = new();      // what each device said it can do

    /// <summary>A paired device offers a list. Answer with <see cref="FetchListAsync"/> or <see cref="DeclineList"/>; until then its next offer is refused.</summary>
    public event Action<ListOffer>? ListOffered;

    /// <summary>What is playing here, for devices that may see it.</summary>
    public Func<Task<PeerNow?>>? NowPlaying { get; init; }

    /// <summary>Sets the volume (0 to 100) for a device with full control.</summary>
    public Func<int, Task<bool>>? SetVolume { get; init; }

    /// <summary>True when the device is online and named this feature (<see cref="PeerProtocol.CanList"/>, <see cref="PeerProtocol.CanRemote"/>).</summary>
    public bool Can(string keyHash, string feature) => IsOnline(keyHash) && _can.TryGetValue(keyHash, out var can) && can.Contains(feature);

    // ---- Send a list ----

    /// <summary>Tells a device about a list. The device fetches it when its user accepts. False when it is offline or an earlier offer is still open there.</summary>
    /// <param name="covers">Cover file per song, or null; read only when the other side asks for one.</param>
    public async Task<bool> OfferListAsync(string keyHash, SharedList list, IReadOnlyList<string?> covers)
    {
        if (LinkOf(keyHash) is not { } link) return false;
        var data = list.Encode();
        var offer = new SentOffer(keyHash, Guid.NewGuid().ToString("N"), data, covers, _clock.GetUtcNow());
        lock (_gate)
        {
            _sent.RemoveAll(o => offer.Made - o.Made > OfferLifetime);
            while (_sent.Count(o => o.KeyHash == keyHash) >= MaxOffersPerDevice) _sent.Remove(_sent.First(o => o.KeyHash == keyHash));
            _sent.Add(offer);
        }
        var parts = (data.Length + PartBytes - 1) / PartBytes;
        var reply = await link.RequestAsync(new(PeerProtocol.ListOffer, Name: list.Name) { List = offer.Id, Count = list.Songs.Count, Part = parts }, RequestTimeout);
        if (reply.Type == PeerProtocol.Ok) return true;
        lock (_gate) _sent.Remove(offer);
        return false;
    }

    /// <summary>Fetches a list the user accepted. Throws IOException when the other side is gone, InvalidDataException when the list is not one.</summary>
    public async Task<SharedList> FetchListAsync(ListOffer offer, CancellationToken ct = default)
    {
        try
        {
            using var all = new MemoryStream();
            for (var i = 0; i < offer.Parts; i++)
            {
                if (i > 0) await Task.Delay(Pace, ct);
                all.Write(await FetchAsync(offer, new(PeerProtocol.ListGet) { List = offer.Id, Part = i }, ct));
                if (all.Length > SharedList.MaxBytes) throw new InvalidDataException("The list is too large.");
            }
            return SharedList.Decode(all.ToArray());
        }
        finally { DeclineList(offer); } // answered, one way or the other
    }

    /// <summary>The cover of one song of the list, decoded and saved again; null when there is none.</summary>
    public async Task<byte[]?> FetchCoverAsync(ListOffer offer, int song, CancellationToken ct = default)
    {
        await Task.Delay(Pace, ct);
        var picture = await FetchAsync(offer, new(PeerProtocol.ListCover) { List = offer.Id, Part = song }, ct);
        return picture.Length == 0 ? null : SharedList.CleanCover(picture);
    }

    /// <summary>The user answered: the device may offer another list.</summary>
    public void DeclineList(ListOffer offer) => _received.TryRemove(new KeyValuePair<string, string>(offer.KeyHash, offer.Id));

    private async Task<byte[]> FetchAsync(ListOffer offer, PeerMessage request, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (LinkOf(offer.KeyHash) is not { } link) throw new IOException("The device is offline.");
        var reply = await link.RequestAsync(request, RequestTimeout);
        if (reply.Type != PeerProtocol.ListData) throw new IOException("The list is no longer offered.");
        try { return Convert.FromBase64String(reply.Data ?? ""); }
        catch (FormatException) { throw new InvalidDataException("Malformed list."); }
    }

    private PeerMessage TakeOffer(string peer, PeerMessage request)
    {
        if (Find(peer) is not { } device || request.List is not { Length: 32 } id || request.Count is not (> 0 and <= SharedList.MaxSongs)
            || request.Part is not (> 0 and <= SharedList.MaxBytes / PartBytes + 1) || ListOffered is not { } offered
            || !_received.TryAdd(peer, id)) return new(PeerProtocol.Denied);
        Log.Information("[P2P] Device {Key} offers a list of {Count} songs", peer[..8], request.Count);
        offered(new ListOffer(peer, device.Name, id, SharedList.Clean(request.Name, 100) ?? "NullWave", request.Count.Value, request.Part.Value));
        return new(PeerProtocol.Ok);
    }

    // Only the device that a list was offered to gets it.
    private SentOffer? Sent(string peer, string? id)
    {
        lock (_gate) return _sent.FirstOrDefault(o => o.KeyHash == peer && o.Id == id && _clock.GetUtcNow() - o.Made <= OfferLifetime);
    }

    private PeerMessage GivePart(string peer, PeerMessage request)
    {
        if (Sent(peer, request.List) is not { } offer || request.Part is not >= 0 || (long)request.Part * PartBytes >= offer.Data.Length) return new(PeerProtocol.Denied);
        var start = request.Part.Value * PartBytes;
        return new(PeerProtocol.ListData) { Data = Convert.ToBase64String(offer.Data, start, Math.Min(PartBytes, offer.Data.Length - start)) };
    }

    private async Task<PeerMessage> GiveCoverAsync(string peer, PeerMessage request)
    {
        if (Sent(peer, request.List) is not { } offer || request.Part is not { } song || song < 0 || song >= offer.Covers.Count) return new(PeerProtocol.Denied);
        return new(PeerProtocol.ListData) { Data = Convert.ToBase64String(await Task.Run(() => SharedList.SmallCover(offer.Covers[song])) ?? []) };
    }

    // ---- Remote ----

    /// <summary>A friend sees what is playing only after the user allowed more than "read only"; an own device always does.</summary>
    private static bool MaySeePlaying(PairedDevice device) => device.IsMine || device.Access != DeviceAccess.ReadOnly;

    /// <summary>What the other device plays, or null when it does not say.</summary>
    public async Task<PeerNow?> GetNowAsync(string keyHash)
    {
        if (LinkOf(keyHash) is not { } link) throw new IOException("The device is offline.");
        var now = (await link.RequestAsync(new(PeerProtocol.GetNow), RequestTimeout)).Now;
        return now == null ? null : now with
        {
            Title = SharedList.Clean(now.Title, 300),
            Artist = SharedList.Clean(now.Artist, 300),
            Next = now.Next?.Take(5).Select(n => SharedList.Clean(n, 300)).OfType<string>().ToArray(),
            Volume = Math.Clamp(now.Volume, 0, 100),
            Seconds = Math.Max(0, now.Seconds),
            Position = Math.Clamp(now.Position, 0, Math.Max(0, now.Seconds)),
        };
    }

    /// <summary>Sends a command (<see cref="PeerProtocol.Commands"/>), or the volume when <paramref name="volume"/> is given.</summary>
    public Task<RemoteResult> SendCommandAsync(string keyHash, string command, int? volume = null) => RemoteControl.SendAsync(async _ =>
    {
        if (LinkOf(keyHash) is not { } link) throw new IOException("The device is offline.");
        // The other user may be asked first; that takes as long as a person needs.
        var reply = await link.RequestAsync(new(PeerProtocol.Control, Command: command) { Count = volume }, ConfirmTimeout + RequestTimeout);
        return reply.Type == PeerProtocol.Ok;
    }, command);

    private async Task<PeerMessage> TellNowAsync(string peer)
    {
        if (Find(peer) is not { } device || !MaySeePlaying(device) || NowPlaying == null || await NowPlaying() is not { } now) return new(PeerProtocol.Denied);
        return new(PeerProtocol.Now) { Now = now with { Control = device.Access } };
    }
}
