using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

/// <summary>
/// Signs a v3 badge bound to the recipient's full public-key hash (P7).
/// The private key comes from --key-file or the NULLWAVE_BADGE_KEY env var, never from argv,
/// because the command line is visible to other users in the process list (P5).
/// Also linked into NullWave.Tests.
/// </summary>
internal static class BadgeIssue
{
    public const string KeyEnvVar = "NULLWAVE_BADGE_KEY";

    public const string Usage =
        "Usage: dotnet run -- --key-file <path> --keyid <id> --badge <type> --key-hash <64 hex> --issuer <name>\n" +
        "                     [--fingerprint <NW-xxxx-xxxx-xxxx>] [--days <n>]\n" +
        "The private key (base64 PKCS#8 or PEM) is read from --key-file, or from the " + KeyEnvVar + " environment\n" +
        "variable when --key-file is omitted. --key-hash is the recipient's public key hash (Profile > Account > copy).";

    public static int Run(string[] args, Func<string, string?> getEnv, TextWriter stdout, TextWriter stderr)
    {
        string? keyFile = null, keyId = null, badgeType = null, keyHash = null, fingerprint = null, issuer = null;
        int? days = null;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--key":
                    stderr.WriteLine("Refused: --key would put the private key on the command line, where other users can read it. " +
                                     $"Use --key-file <path> or the {KeyEnvVar} environment variable.");
                    return 2;
                case "--key-file" when i + 1 < args.Length: keyFile = args[++i]; break;
                case "--keyid" when i + 1 < args.Length: keyId = args[++i]; break;
                case "--badge" when i + 1 < args.Length: badgeType = args[++i]; break;
                case "--key-hash" when i + 1 < args.Length: keyHash = args[++i].Trim().ToLowerInvariant(); break;
                case "--fingerprint" when i + 1 < args.Length: fingerprint = args[++i]; break;
                case "--issuer" when i + 1 < args.Length: issuer = args[++i]; break;
                case "--days" when i + 1 < args.Length:
                    if (!int.TryParse(args[++i], out var d) || d < 1)
                    {
                        stderr.WriteLine("--days must be a whole number of 1 or more.");
                        return 1;
                    }
                    days = d;
                    break;
                default: // a skipped "--days" would sign a badge that never expires; the text is not shown, it could be a key
                    stderr.WriteLine($"Argument {i + 1} is unknown or has no value.");
                    stderr.WriteLine(Usage);
                    return 1;
            }
        }

        if (keyId == null || badgeType == null || keyHash == null || issuer == null)
        {
            stderr.WriteLine(Usage);
            return 1;
        }
        if (keyHash.Length != 64 || !IsHex(keyHash))
        {
            stderr.WriteLine("--key-hash must be the 64-character SHA-256 hex of the recipient's public key.");
            return 1;
        }
        fingerprint ??= string.Empty;
        if ($"{keyId}{badgeType}{fingerprint}{issuer}".Contains('|'))
        {
            stderr.WriteLine("Fields must not contain '|'.");
            return 1;
        }

        string? keyText;
        try { keyText = keyFile != null ? File.ReadAllText(keyFile) : getEnv(KeyEnvVar); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            stderr.WriteLine($"Cannot read the key file: {ex.Message}");
            return 1;
        }
        if (string.IsNullOrWhiteSpace(keyText))
        {
            stderr.WriteLine($"No private key: pass --key-file <path> or set {KeyEnvVar}.");
            return 1;
        }

        try
        {
            using var privateKey = ECDsa.Create();
            keyText = keyText.Trim();
            if (keyText.StartsWith("-----BEGIN", StringComparison.Ordinal)) privateKey.ImportFromPem(keyText);
            else privateKey.ImportPkcs8PrivateKey(Convert.FromBase64String(keyText), out _);

            var issuedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var expiresUnix = days.HasValue
                ? DateTimeOffset.UtcNow.AddDays(days.Value).ToUnixTimeSeconds()
                : (long?)null;

            // Must match SignedBadge.CanonicalPayload (v3 form).
            var canonical = $"v3|{keyId}|{badgeType}|{keyHash}|{fingerprint}|{issuedUnix}|{expiresUnix ?? 0}|{issuer}";
            var signature = Convert.ToBase64String(privateKey.SignData(
                Encoding.UTF8.GetBytes(canonical),
                HashAlgorithmName.SHA256));

            var badge = new
            {
                KeyId = keyId,
                Payload = new
                {
                    RecipientFingerprint = fingerprint,
                    BadgeType = badgeType,
                    IssuedUnix = issuedUnix,
                    IssuerName = issuer,
                    ExpiresUnix = expiresUnix,
                    RecipientKeyHash = keyHash
                },
                Signature = signature
            };

            stdout.WriteLine(JsonSerializer.Serialize(badge, new JsonSerializerOptions { WriteIndented = true }));
            return 0;
        }
        catch (Exception ex)
        {
            stderr.WriteLine($"Error: {ex.Message}");
            return 1;
        }
    }

    private static bool IsHex(string s)
    {
        foreach (var c in s)
            if (!Uri.IsHexDigit(c)) return false;
        return true;
    }
}
