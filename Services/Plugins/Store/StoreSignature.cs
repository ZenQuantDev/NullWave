using System;
using System.Security.Cryptography;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;

namespace NullWave.Services.Plugins.Store;

/// <summary>
/// Ed25519 for the plugin store (D2). .NET 10 has no standalone Ed25519 type (only inside CompositeMLDsa), hence
/// BouncyCastle. Also linked into tools/NullWave.StoreSign, so it depends on nothing else in the app.
/// </summary>
public static class StoreSignature
{
    // !!! PLACEHOLDER: no store key exists yet. Replace with the base64 public key printed by
    // `NullWave.StoreSign keygen` (docs/PLUGIN-STORE.md). Never put a private key in this repository.
    public const string PublicKey = "PLACEHOLDER-NO-STORE-KEY-YET";

    /// <summary>True only for a base64 value of exactly 32 bytes, so the placeholder refuses everything.</summary>
    public static bool IsPublicKey(string? publicKey) => Decode(publicKey, Ed25519PublicKeyParameters.KeySize) != null;

    public static bool Verify(byte[] data, string? signature, string? publicKey)
    {
        var key = Decode(publicKey, Ed25519PublicKeyParameters.KeySize);
        var sig = Decode(signature, Ed25519PrivateKeyParameters.SignatureSize);
        if (key == null || sig == null) return false;
        var verifier = new Ed25519Signer();
        verifier.Init(false, new Ed25519PublicKeyParameters(key));
        verifier.BlockUpdate(data, 0, data.Length);
        return verifier.VerifySignature(sig);
    }

    /// <summary>For the maintainer tool and tests; the app itself never holds a private key.</summary>
    public static string Sign(byte[] data, string privateKey)
    {
        var seed = Decode(privateKey, Ed25519PrivateKeyParameters.KeySize)
                   ?? throw new FormatException("The private key must be 32 bytes in base64.");
        var signer = new Ed25519Signer();
        signer.Init(true, new Ed25519PrivateKeyParameters(seed));
        signer.BlockUpdate(data, 0, data.Length);
        return Convert.ToBase64String(signer.GenerateSignature());
    }

    public static (string PrivateKey, string PublicKey) GenerateKeyPair()
    {
        var key = new Ed25519PrivateKeyParameters(RandomNumberGenerator.GetBytes(Ed25519PrivateKeyParameters.KeySize));
        return (Convert.ToBase64String(key.GetEncoded()), Convert.ToBase64String(key.GeneratePublicKey().GetEncoded()));
    }

    private static byte[]? Decode(string? base64, int length)
    {
        if (string.IsNullOrWhiteSpace(base64)) return null;
        var buffer = new byte[base64.Length];
        return Convert.TryFromBase64String(base64.Trim(), buffer, out var written) && written == length
            ? buffer[..length]
            : null;
    }
}
