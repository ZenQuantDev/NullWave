using System;
using System.Text;
using System.Text.Json;
using NullWave.Helpers;
using NullWave.Services.Security;

namespace NullWave.Models;

/// <summary>
/// RecipientKeyHash (full SHA-256 of the recipient's public key, hex) binds new badges ("v3" canonical form).
/// Badges without it are legacy: bound only to the 48-bit RecipientFingerprint ("v2"), still honoured so
/// nobody loses an issued badge, but no new badge should be issued that way.
/// </summary>
public record BadgePayload(
    string RecipientFingerprint,
    string BadgeType,
    long IssuedUnix,
    string? IssuerName,
    long? ExpiresUnix = null,
    string? RecipientKeyHash = null
);

public class SignedBadge
{
    public string KeyId { get; set; } = string.Empty;
    public BadgePayload Payload { get; set; } = null!;
    public string Signature { get; set; } = string.Empty;

    private static bool ContainsPipe(string? s) => s != null && s.Contains('|');

    /// <summary>The exact text that is signed (version prefix plus fields joined with "|"). A "|" inside a field is refused so fields can't be forged.</summary>
    public string CanonicalPayload()
    {
        var p = Payload ?? throw new InvalidOperationException("Badge has no payload");
        if (ContainsPipe(KeyId) || ContainsPipe(p.BadgeType) ||
            ContainsPipe(p.RecipientFingerprint) || ContainsPipe(p.IssuerName) || ContainsPipe(p.RecipientKeyHash))
            throw new InvalidOperationException("Badge fields must not contain '|'");

        // A distinct prefix, so a v2 signature can never be read as a v3 one or the other way round.
        return p.RecipientKeyHash != null
            ? $"v3|{KeyId}|{p.BadgeType}|{p.RecipientKeyHash}|{p.RecipientFingerprint}|{p.IssuedUnix}|{p.ExpiresUnix ?? 0}|{p.IssuerName ?? ""}"
            : $"v2|{KeyId}|{p.BadgeType}|{p.RecipientFingerprint}|{p.IssuedUnix}|{p.ExpiresUnix ?? 0}|{p.IssuerName ?? ""}";
    }

    public bool IsExpired => Payload?.ExpiresUnix is long exp && 
                             DateTimeOffset.UtcNow.ToUnixTimeSeconds() > exp;

    /// <summary>Checks the signature against the trusted public key for this key id; any error or unknown key means false.</summary>
    public bool VerifySignature()
    {
        try
        {
            if (!TrustedKeys.TryGetPublicKey(KeyId, out var publicKey)) return false;
            
            var signatureBytes = Convert.FromBase64String(Signature);
            return IdentityService.Verify(
                Encoding.UTF8.GetBytes(CanonicalPayload()),
                signatureBytes,
                publicKey);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>True when the signature is valid (the badge really comes from a trusted issuer).</summary>
    public bool IsOfficial() => VerifySignature();

    /// <summary>
    /// The one check for "this badge counts on this install": signed by a trusted key, not expired,
    /// and issued to this fingerprint. Used both when importing and when showing badges, so a
    /// badges.json copied from someone else shows nothing.
    /// </summary>
    public bool IsValidFor(string fingerprint, string? publicKeyHash = null) =>
        Payload != null && !IsExpired && IsBoundTo(fingerprint, publicKeyHash) && IsOfficial();

    /// <summary>v3 badges bind to the full public-key hash; legacy v2 badges to the short fingerprint.</summary>
    public bool IsBoundTo(string fingerprint, string? publicKeyHash = null)
    {
        if (Payload == null) return false;
        if (Payload.RecipientKeyHash != null)
            return !string.IsNullOrWhiteSpace(publicKeyHash) &&
                   string.Equals(Payload.RecipientKeyHash, publicKeyHash, StringComparison.OrdinalIgnoreCase);

        // Legacy: 48-bit binding, kept so already-issued badges stay valid.
        return !string.IsNullOrWhiteSpace(fingerprint) &&
               string.Equals(Payload.RecipientFingerprint, fingerprint, StringComparison.OrdinalIgnoreCase);
    }
}
