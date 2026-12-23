using System;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using NullWave.Helpers;
using Serilog;

namespace NullWave.Services.Security;

public class IdentityService
{
    private readonly KeyStoreService _keyStore;
    private ECDsa? _key;

    /// <summary>Short NW-XXXX-XXXX-XXXX (48 bits). Display only: never use it for a trust decision.</summary>
    public string Fingerprint { get; private set; } = string.Empty;
    /// <summary>Full SHA-256 of the public key (SubjectPublicKeyInfo DER), lowercase hex. The trust value (P7).</summary>
    public string PublicKeyHash { get; private set; } = string.Empty;
    public string PublicKeyBase64 => _key == null ? string.Empty : Convert.ToBase64String(_key.ExportSubjectPublicKeyInfo());
    
    /// <summary>True if the keystore was unreadable and a new identity had to be generated.</summary>
    public bool IdentityWasRegenerated { get; private set; }

    public IdentityService(KeyStoreService keyStore)
    {
        _keyStore = keyStore;
        LoadOrCreate();
    }

    private void LoadOrCreate()
    {
        try
        {
            var privateKeyBase64 = _keyStore.GetKey("Identity:PrivateKey");
            
            if (!string.IsNullOrEmpty(privateKeyBase64))
            {
                _key = ECDsa.Create();
                _key.ImportPkcs8PrivateKey(Convert.FromBase64String(privateKeyBase64), out _);
                Log.Information("[IdentityService] Loaded cryptographic identity.");
            }
            else
            {
                // FIX: Detect if the keystore was recovered (quarantined) so we can warn the user
                IdentityWasRegenerated = _keyStore.WasRecovered;
                if (IdentityWasRegenerated)
                    Log.Warning("[IdentityService] Keystore was recovered - generating a NEW identity. The old data is in the keys.enc.bad-* file.");

                _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
                var pkcs8 = _key.ExportPkcs8PrivateKey();
                _keyStore.SaveKey("Identity:PrivateKey", Convert.ToBase64String(pkcs8));
                Log.Information("[IdentityService] Generated new local cryptographic identity.");
                if (!_keyStore.PersistsSecurely)
                    Log.Warning("[IdentityService] No OS secret store: this identity lasts only until NullWave closes.");
            }

            var spki = _key.ExportSubjectPublicKeyInfo();
            Fingerprint = ComputeFingerprint(spki);
            PublicKeyHash = ComputePublicKeyHash(spki);
        }
        catch (Exception ex) 
        { 
            Log.Error(ex, "[IdentityService] Failed to initialize IdentityService"); 
        }
    }

    /// <summary>SHA-256 of a public key as lower-case hex. This is what trust decisions use.</summary>
    public static string ComputePublicKeyHash(byte[] publicKeyBytes) =>
        Convert.ToHexString(SHA256.HashData(publicKeyBytes)).ToLowerInvariant();

    // Display only: 48 bits can be brute-forced, so trust uses ComputePublicKeyHash.
    /// <summary>Short display code "NW-xxxx-xxxx-xxxx" from the first 48 bits of the key hash. Only for showing to people.</summary>
    public static string ComputeFingerprint(byte[] publicKeyBytes)
    {
        return ShortForm(ComputePublicKeyHash(publicKeyBytes));
    }

    /// <summary>The short display code of a full key hash.</summary>
    public static string ShortForm(string keyHash)
    {
        var hex = keyHash.ToUpperInvariant();
        return $"NW-{hex[..4]}-{hex[4..8]}-{hex[8..12]}";
    }

    /// <summary>Signs data with the identity key (ECDSA, SHA-256).</summary>
    public byte[] Sign(byte[] data) => _key!.SignData(data, HashAlgorithmName.SHA256);
    /// <summary>Returns the public half of the identity key.</summary>
    public byte[] ExportPublicKey() => _key!.ExportSubjectPublicKeyInfo();

    /// <summary>
    /// Self-signed TLS certificate over the identity key, for pinned P2P connections. Nothing is written by us.
    /// SChannel cannot use an ephemeral key, hence the PFX round trip: Windows holds the key in a DPAPI-protected
    /// container until the certificate is disposed.
    /// </summary>
    public X509Certificate2 CreateTlsCertificate()
    {
        if (_key == null) throw new InvalidOperationException("No identity key is available.");
        var request = new CertificateRequest("CN=NullWave", _key, HashAlgorithmName.SHA256);
        using var ephemeral = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(10));
        return X509CertificateLoader.LoadPkcs12(ephemeral.Export(X509ContentType.Pfx), null);
    }

    /// <summary>Checks a signature against a public key; a bad key or signature gives false.</summary>
    public static bool Verify(byte[] data, byte[] signature, byte[] publicKeyBytes)
    {
        try
        {
            using var verifier = ECDsa.Create();
            verifier.ImportSubjectPublicKeyInfo(publicKeyBytes, out _);
            return verifier.VerifyData(data, signature, HashAlgorithmName.SHA256);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[IdentityService] Signature verification failed.");
            return false;
        }
    }
}
