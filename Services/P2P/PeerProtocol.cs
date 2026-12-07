using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace NullWave.Services.P2P;

/// <summary>One protocol message. Wire form: 4-byte big-endian length, then UTF-8 JSON.</summary>
public sealed record PeerMessage(string Type, string? Name = null, string? Token = null, string? Profile = null)
{
    public int V { get; init; } = PeerProtocol.Version;
}

public static class PeerProtocol
{
    public const int Version = 1;
    public const int MaxMessageBytes = 64 * 1024;

    public const string Pair = "pair", Paired = "paired", Hello = "hello",
        GetProfile = "get_profile", Profile = "profile", Error = "error";

    public static async Task WriteAsync(Stream stream, PeerMessage message, CancellationToken ct)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(message);
        if (body.Length > MaxMessageBytes) throw new InvalidDataException("Message too large to send.");
        var frame = new byte[4 + body.Length];
        BinaryPrimitives.WriteInt32BigEndian(frame, body.Length);
        body.CopyTo(frame, 4);
        await stream.WriteAsync(frame, ct);
        await stream.FlushAsync(ct);
    }

    /// <summary>Null on a clean end of stream. Throws InvalidDataException for anything oversized or malformed.</summary>
    public static async Task<PeerMessage?> ReadAsync(Stream stream, CancellationToken ct)
    {
        var header = new byte[4];
        var got = await stream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, ct);
        if (got == 0) return null;
        if (got < header.Length) throw new InvalidDataException("Truncated header.");

        var length = BinaryPrimitives.ReadInt32BigEndian(header);
        // Checked before allocating: the length comes from the peer.
        if (length <= 0 || length > MaxMessageBytes) throw new InvalidDataException("Bad message length.");
        var body = new byte[length];
        await stream.ReadExactlyAsync(body, ct);

        PeerMessage? message;
        try { message = JsonSerializer.Deserialize<PeerMessage>(body); }
        catch (JsonException) { throw new InvalidDataException("Malformed message."); }
        if (message is null || message.V != Version || string.IsNullOrEmpty(message.Type))
            throw new InvalidDataException("Unsupported message.");
        return message;
    }

    /// <summary>Peer-supplied names are shown in the UI and saved: no control or format characters, bounded length.</summary>
    public static string CleanName(string? name)
    {
        var clean = new string((name ?? "").Where(c => !char.IsControl(c)
            && char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format).ToArray()).Trim();
        if (clean.Length > 40) clean = clean[..40];
        return clean.Length == 0 ? "NullWave" : clean;
    }
}
