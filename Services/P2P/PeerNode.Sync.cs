using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Models;
using NullWave.Services.Sync;

namespace NullWave.Services.P2P;

// Library sync between own devices (docs/guides/14-library-sync.md): each side asks the other for its whole table and changes only itself.
public sealed partial class PeerNode
{
    private static readonly TimeSpan SyncPace = 2 * Pace; // both sides ask at the same time, and answers count too
    private readonly Dictionary<string, (string Id, byte[] Data)> _syncData = new(); // by key hash: the answer that is being fetched; guarded by _gate

    /// <summary>What a device may have of this library; null when sync with it is off. Not set: this NullWave does not sync.</summary>
    public Func<string, Task<byte[]?>>? GiveSync { get; init; }

    /// <summary>An own device says that something changed there.</summary>
    public event Action<string>? SyncWanted;

    /// <summary>Everything the other device has for sync; null when it is switched off there. Throws IOException when the connection ends.</summary>
    /// <param name="onPart">Called after every part.</param>
    public async Task<byte[]?> FetchSyncAsync(string keyHash, CancellationToken ct = default, Action? onPart = null)
    {
        if (!Can(keyHash, PeerProtocol.CanSync)) throw new IOException("The device is offline or does not sync.");
        using var all = new MemoryStream();
        string? id = null;
        for (int part = 0, parts = 1; part < parts; part++)
        {
            ct.ThrowIfCancellationRequested();
            if (part > 0) await Task.Delay(SyncPace, ct);
            if (LinkOf(keyHash) is not { } link) throw new IOException("The device is offline.");
            // The first answer takes longer: the library is read for it.
            var reply = await link.RequestAsync(new(PeerProtocol.SyncGet) { List = id, Part = part }, part == 0 ? ConfirmTimeout + RequestTimeout : RequestTimeout);
            if (reply.Type != PeerProtocol.SyncData) return part == 0 ? null : throw new IOException("The other device started again.");
            if (part == 0) (id, parts) = (reply.List, reply.Count ?? 0);
            if (parts is < 1 or > SyncSnapshot.MaxBytes / PartBytes + 1) throw new InvalidDataException("Malformed sync data.");
            try { all.Write(Convert.FromBase64String(reply.Data ?? "")); }
            catch (FormatException) { throw new InvalidDataException("Malformed sync data."); }
            if (all.Length > SyncSnapshot.MaxBytes) throw new InvalidDataException("Too much sync data.");
            onPart?.Invoke();
        }
        return all.ToArray();
    }

    /// <summary>Tells a device that something changed here. It asks for it when it wants to.</summary>
    public async Task TellSyncAsync(string keyHash)
    {
        if (LinkOf(keyHash) is { } link) await link.RequestAsync(new(PeerProtocol.SyncGo), RequestTimeout);
    }

    private PeerMessage HearSync(string peer)
    {
        if (Find(peer) is not { IsMine: true }) return new(PeerProtocol.Denied);
        SyncWanted?.Invoke(peer);
        return new(PeerProtocol.Ok);
    }

    private async Task<PeerMessage> GiveSyncAsync(string peer, PeerMessage request)
    {
        if (Find(peer) is not { IsMine: true } || !IsOnline(peer) || GiveSync == null || request.Part is not >= 0) return new(PeerProtocol.Denied);
        if (request.Part == 0)
        {
            var data = await GiveSync(peer);
            lock (_gate)
                if (data == null || !_links.ContainsKey(peer)) _syncData.Remove(peer); else _syncData[peer] = (Guid.NewGuid().ToString("N"), data);
        }
        (string Id, byte[] Data) now;
        lock (_gate)
            if (!_syncData.TryGetValue(peer, out now)) return new(PeerProtocol.Denied);
        var start = (long)request.Part.Value * PartBytes;
        if ((request.Part > 0 && request.List != now.Id) || start >= now.Data.Length) return new(PeerProtocol.Denied);
        var length = (int)Math.Min(PartBytes, now.Data.Length - start);
        if (start + length == now.Data.Length)
            lock (_gate) _syncData.Remove(peer); // the last part: nobody needs it any more
        return new(PeerProtocol.SyncData) { List = now.Id, Count = (now.Data.Length + PartBytes - 1) / PartBytes, Data = Convert.ToBase64String(now.Data, (int)start, length) };
    }
}
