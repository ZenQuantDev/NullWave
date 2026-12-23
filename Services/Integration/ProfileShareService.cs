using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Avalonia.Media.Imaging;
using NullWave.Models;
using NullWave.Services.Security;
using QRCoder;
using Serilog;

namespace NullWave.Services;

public static class ProfileShareService
{
    private const string Prefix = "NW1.";       // legacy, unsigned
    private const string SignedPrefix = "NW2."; // NW2.{deflated json}.{ECDSA signature}
    private const int MaxInputLength = 16 * 1024; // 16 KB base64 limit
    private const int MaxDecompressedSize = 128 * 1024; // 128 KB decompressed limit
    internal const int MaxDecompressedSizeForTests = MaxDecompressedSize;
    
    private static readonly JsonSerializerOptions JsonOpts = new();

    /// <summary>A short public code "NW-XXXX-XXXX" derived by hashing the identity fingerprint.</summary>
    public static string GetPublicCode(IdentityService identity) => PublicCodeFor(identity.Fingerprint);

    private static string PublicCodeFor(string? fingerprint)
    {
        const string alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(fingerprint ?? "unknown"));
        
        var sb = new StringBuilder(8);
        for (int i = 0; i < 8; i++)
            sb.Append(alphabet[hash[i] % 32]);
        
        return $"NW-{sb.ToString(0, 4)}-{sb.ToString(4, 4)}";
    }

    /// <summary>Packs a profile card into a short text that can be copied or shown as a QR code.</summary>
    public static string Encode(ProfileSharePayload payload) => Prefix + Deflate(JsonSerializer.Serialize(payload, JsonOpts));

    /// <summary>Signed form. Falls back to the unsigned one if there is no identity key.</summary>
    public static string Encode(ProfileSharePayload payload, IdentityService identity)
    {
        if (string.IsNullOrEmpty(identity.PublicKeyBase64)) return Encode(payload);
        var json = JsonSerializer.Serialize(payload with { V = 2, PubKey = identity.PublicKeyBase64 }, JsonOpts);
        return SignedPrefix + Deflate(json) + "." + ToBase64Url(identity.Sign(SignedBytes(Encoding.UTF8.GetBytes(json))));
    }

    // The signature covers the exact JSON bytes sent (no re-serialisation), under a domain tag.
    private static byte[] SignedBytes(byte[] json) => [.. "nullwave-profile-v2:"u8, .. json];

    private static string ToBase64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] FromBase64Url(string text)
    {
        var b64 = text.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(b64 + new string('=', (4 - b64.Length % 4) % 4));
    }

    private static string Deflate(string json)
    {
        using var outMs = new MemoryStream();
        
        // FIX: Use UTF8Encoding(false) to prevent the Byte Order Mark (BOM) from being written.
        // The BOM breaks System.Text.Json deserialization on the receiving end.
        using (var deflate = new DeflateStream(outMs, CompressionLevel.Optimal, leaveOpen: true))
        using (var writer = new StreamWriter(deflate, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)))
        {
            writer.Write(json);
        }
        
        return ToBase64Url(outMs.ToArray());
    }

    /// <summary>Turns a share string (with or without the nullwave://p/ prefix) back into a profile; null if it is not valid.</summary>
    public static ProfileSharePayload? Decode(string input)
    {
        try
        {
            var body = input.Trim();
            if (body.StartsWith("nullwave://p/", StringComparison.OrdinalIgnoreCase))
                body = body["nullwave://p/".Length..];
            var signed = body.StartsWith(SignedPrefix, StringComparison.OrdinalIgnoreCase);
            if (!signed && !body.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) return null;

            if (body.Length > MaxInputLength)
            {
                Log.Warning("[ProfileShare] Share string exceeds maximum length.");
                return null;
            }

            var parts = body[Prefix.Length..].Split('.');
            if (parts.Length != (signed ? 2 : 1)) return null;
            var raw = FromBase64Url(parts[0]);
            
            using var inMs = new MemoryStream(raw);
            using var deflate = new DeflateStream(inMs, CompressionMode.Decompress);
            
            using var outMs = new MemoryStream();
            var buffer = new byte[8192];
            int bytesRead;
            while ((bytesRead = deflate.Read(buffer, 0, buffer.Length)) > 0)
            {
                if (outMs.Length + bytesRead > MaxDecompressedSize)
                {
                    Log.Warning("[ProfileShare] Decompressed payload exceeded size limit.");
                    return null;
                }
                outMs.Write(buffer, 0, bytesRead);
            }

            var bytes = outMs.ToArray();
            
            // FIX: Strip UTF-8 BOM if it exists (for backward compatibility with older generated codes)
            int start = 0;
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
                start = 3;
            
            var json = Encoding.UTF8.GetString(bytes, start, bytes.Length - start);
            var payload = JsonSerializer.Deserialize<ProfileSharePayload>(json);
            
            if (payload == null) return null;
            if (!signed)
            {
                if (payload.V != 1 && payload.V != 0) return null;
                // Anyone can write an unsigned string: no badges, no key.
                return payload with { PubKey = "", Badges = new() };
            }

            if (payload.V != 2 || string.IsNullOrEmpty(payload.PubKey)) return null;
            var publicKey = Convert.FromBase64String(payload.PubKey);
            if (!IdentityService.Verify(SignedBytes(bytes[start..]), FromBase64Url(parts[1]), publicKey))
            {
                Log.Warning("[ProfileShare] Signature does not match; profile rejected.");
                return null;
            }
            // The short code follows from the key, so a signer cannot claim someone else's.
            return payload with { IsVerified = true, Code = PublicCodeFor(IdentityService.ComputeFingerprint(publicKey)) };
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[ProfileShare] Failed to decode share string");
            return null;
        }
    }

    /// <summary>Draws the share string as a QR code in the theme colours, or null if drawing fails.</summary>
    public static Bitmap? GenerateQrBitmap(string shareString, int pixelsPerModule = 6)
    {
        try
        {
            using var generator = new QRCodeGenerator();
            using var data = generator.CreateQrCode(shareString, NullWave.Helpers.Imaging.QrArt.Level);
            var png = NullWave.Helpers.Imaging.QrArt.RenderPng(data, pixelsPerModule, ThemeColor("ColorAccent", 0x4E9BFF), ThemeColor("ColorAccent2", 0x2F6FD0));
            return new Bitmap(new MemoryStream(png));
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[ProfileShare] QR generation failed");
            return null;
        }
    }

    // The theme's accent colours draw the logo badge, like the app's own logo tile; fallback when no theme is loaded (tests).
    private static SkiaSharp.SKColor ThemeColor(string key, uint fallbackRgb) =>
        Avalonia.Application.Current is { } app && Avalonia.Controls.ResourceNodeExtensions.TryFindResource(app, key, out var value) && value is Avalonia.Media.Color c
            ? new SkiaSharp.SKColor(c.R, c.G, c.B)
            : new SkiaSharp.SKColor(0xFF000000 | fallbackRgb);

    /// <summary>Share of the other profile's top tracks and tags found in this library, from 0 to 1 (0 when it has none).</summary>
    public static double ComputeTasteOverlap(ProfileSharePayload other, IReadOnlyList<Track> library)
    {
        if (other.TopTracks.Count == 0 && other.TopTags.Count == 0) return 0;
        string Norm(string s) => new string(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        var myTracks = library.Select(t => (Norm(t.Title), Norm(t.Artist))).ToHashSet();
        var myTags = library.SelectMany(t => t.Tags ?? new List<string>()).Select(Norm).ToHashSet();

        int hit = 0, total = 0;
        foreach (var t in other.TopTracks) { total++; if (myTracks.Contains((Norm(t.Title), Norm(t.Artist)))) hit++; }
        foreach (var g in other.TopTags) { total++; if (myTags.Contains(Norm(g))) hit++; }
        return total == 0 ? 0 : (double)hit / total;
    }
}