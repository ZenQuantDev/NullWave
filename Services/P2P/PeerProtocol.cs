using System;
using System.Buffers.Binary;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace NullWave.Services.P2P;

/// <summary>One protocol message. Wire form: 4-byte big-endian length, then UTF-8 JSON.</summary>
public sealed record PeerMessage(string Type, string? Name = null, string? Token = null, string? Profile = null, string? Command = null)
{
    public int V { get; init; } = PeerProtocol.Version;

    /// <summary>What the sender is able to do (<see cref="PeerProtocol.CanLink"/>). Missing: 0.7.0, which only pairs and shows the profile.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string[]? Can { get; init; }

    /// <summary>Where the sender listens. Missing when it does not.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Port { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string[]? Hosts { get; init; }

    /// <summary>On a lasting connection: the number of a request, and in the answer the number it belongs to.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Id { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Re { get; init; }

    /// <summary>Sync uses the same fields for its parts. Lists: the offer's id, how many songs (for the volume command: 0 to 100), which part or song (in an offer: how many parts), and its bytes as base64.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? List { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Count { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Part { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Data { get; init; }

    /// <summary>What is playing, in the answer to <see cref="PeerProtocol.GetNow"/>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public PeerNow? Now { get; init; }
}

public static class PeerProtocol
{
    // 2: the host confirms each pairing (Declined, PairingCode). Version 1 peers are refused, never paired unconfirmed.
    // Do not raise it for new features: 0.7.0 refuses every other number. Add fields and name the feature in PeerMessage.Can.
    public const int Version = 2;
    public const int MaxMessageBytes = 64 * 1024;

    public const string Pair = "pair", Paired = "paired", Declined = "declined", Hello = "hello",
        GetProfile = "get_profile", Profile = "profile", Error = "error",
        Control = "control", Ok = "ok", Denied = "denied",
        Link = "link", Ping = "ping", Bye = "bye",
        ListOffer = "list_offer", ListGet = "list_get", ListCover = "list_cover", ListData = "list_data",
        GetNow = "get_now", Now = "now",
        SyncGet = "sync_get", SyncData = "sync_data", SyncGo = "sync_go";

    /// <summary>In <see cref="PeerMessage.Can"/>: keeps a lasting connection (<see cref="PeerLink"/>).</summary>
    public const string CanLink = "link";

    /// <summary>Takes lists of songs, and tells and takes what a remote needs. Both only over a lasting connection.</summary>
    public const string CanList = "list", CanRemote = "remote";

    /// <summary>Syncs the library with an own device (docs/guides/14-library-sync.md).</summary>
    public const string CanSync = "sync1";

    /// <summary>The only commands a remote device can send. Anything else is refused.</summary>
    public static readonly string[] Commands = ["play", "pause", "next", "previous", Volume];

    /// <summary>Carries its value in <see cref="PeerMessage.Count"/>. Needs full control: asking at every step of a slider makes no sense.</summary>
    public const string Volume = "volume";

    /// <summary>
    /// Short authentication string both screens show: SHA-256 of UTF-8 "NullWave-pair-v{Version}\n{host key hash}\n{guest key hash}\n{token}",
    /// first 4 bytes big-endian mod 1,000,000, as "123 456". Both key hashes are pinned by the TLS handshake and the token is the host's
    /// random secret, so neither a third party nor one side alone picks the code.
    /// </summary>
    public static string PairingCode(string hostKeyHash, string guestKeyHash, string token)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"NullWave-pair-v{Version}\n{hostKeyHash}\n{guestKeyHash}\n{token}"));
        return (BinaryPrimitives.ReadUInt32BigEndian(hash) % 1_000_000).ToString("000 000", CultureInfo.InvariantCulture);
    }

    public static string OtherVersionMessage => LocalizationService.Instance["Settings_Devices_OtherVersion"];

    /// <summary>Sends one message as a 4-byte big-endian length followed by the JSON; a message over the size limit is refused.</summary>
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
        if (message is null || string.IsNullOrEmpty(message.Type)) throw new InvalidDataException("Unsupported message.");
        if (message.V != Version) throw new PeerException(OtherVersionMessage);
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
