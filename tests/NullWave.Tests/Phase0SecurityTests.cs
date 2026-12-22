using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NullWave.Helpers;
using NullWave.Helpers.Diagnostics;
using NullWave.Helpers.Logging;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.Security;
using NullWave.ViewModels;
using Xunit;

namespace NullWave.Tests;

/// <summary>Phase 0 priority fixes P1-P7 (docs/PROJECT.md).</summary>
[Collection("ProxyCredentials")] // ProxyCredentials.SetLookup is static
public class Phase0SecurityTests : IDisposable
{
    private const string FakePass = "fakepass";
    private const string ProxyWithPass = "http://user:" + FakePass + "@127.0.0.1:9";
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "nw-p0-" + Guid.NewGuid().ToString("N"));
    private readonly byte[] _legacy = RandomNumberGenerator.GetBytes(32);
    private readonly byte[] _active = RandomNumberGenerator.GetBytes(32);

    public Phase0SecurityTests() => Directory.CreateDirectory(_dir);
    public void Dispose()
    {
        ProxyCredentials.SetLookup(null);
        try { Directory.Delete(_dir, true); } catch { }
    }

    private string StorePath => Path.Combine(_dir, "keys.enc");
    // Id 2 stands in for an OS store (DPAPI / Secret Service); id 1 is the machine-derived fallback.
    private KeyStoreService SecureStore() => new(StorePath, _legacy, new AesGcmProtector(2, "os", _active));
    private KeyStoreService WeakStore() => new(StorePath, _legacy, new AesGcmProtector(1, "fallback", _legacy));

    private void WriteLegacyStore(Dictionary<string, string> keys)
    {
        var payload = new AesGcmProtector(1, "legacy", _legacy).Protect(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(keys)));
        File.WriteAllBytes(StorePath, "NWKS"u8.ToArray().Concat(new byte[] { 2, 1 }).Concat(payload).ToArray());
    }

    // ---- P1: proxy password ----

    [Theory]
    [InlineData("yt-dlp: Unable to connect to proxy " + ProxyWithPass + " (timeout)")]
    [InlineData("socks5://bob:" + FakePass + "@10.0.0.1:1080")]
    [InlineData("{\"proxy\":\"https://u:" + FakePass + "@proxy.example.com/\"}")]
    public void Redactor_masks_userinfo_in_urls_and_log_text(string text)
    {
        Assert.DoesNotContain(FakePass, ApiKeyRedactionEnricher.Redact(text));
        Assert.DoesNotContain(FakePass, DiagnosticsRedactor.RedactText(text));
    }

    [Fact]
    public void Redactor_treats_proxy_settings_as_secret()
    {
        Assert.True(DiagnosticsRedactor.IsSecretName("YtDlpProxy"));
        Assert.True(DiagnosticsRedactor.IsSecretName("YtDlpGeoProxy"));
        var json = DiagnosticsRedactor.RedactPreferencesJson("{\"YtDlpProxy\":\"" + ProxyWithPass + "\"}");
        Assert.DoesNotContain(FakePass, json);
        Assert.Equal("http://example.com/a@b", ApiKeyRedactionEnricher.Redact("http://example.com/a@b")); // no userinfo
    }

    [Fact]
    public void Migration_moves_the_proxy_password_into_the_keystore()
    {
        var prefsPath = Path.Combine(_dir, "prefs.json");
        File.WriteAllText(prefsPath, JsonSerializer.Serialize(new Preferences { Version = 2, YtDlpProxy = ProxyWithPass }));
        using var prefs = new PreferencesService(prefsPath);
        var keys = SecureStore();

        ProxyCredentials.Initialize(keys, prefs);

        Assert.Equal("http://user@127.0.0.1:9", prefs.Current.ProxyUrl);
        Assert.DoesNotContain(FakePass, File.ReadAllText(prefsPath));
        Assert.Equal(FakePass, SecureStore().GetKey("Proxy:ProxyUrl"));
        Assert.Equal(ProxyWithPass, ProxyCredentials.Resolve(nameof(Preferences.ProxyUrl), prefs.Current.ProxyUrl));
    }

    [Fact]
    public void Migration_leaves_the_password_in_prefs_when_no_os_store_can_keep_it()
    {
        var prefsPath = Path.Combine(_dir, "prefs.json");
        File.WriteAllText(prefsPath, JsonSerializer.Serialize(new Preferences { Version = 2, YtDlpProxy = ProxyWithPass }));
        using var prefs = new PreferencesService(prefsPath);

        ProxyCredentials.Initialize(WeakStore(), prefs);

        Assert.Equal(ProxyWithPass, prefs.Current.ProxyUrl); // not lost at exit
        Assert.Equal(ProxyWithPass, ProxyCredentials.Resolve(nameof(Preferences.ProxyUrl), prefs.Current.ProxyUrl));
    }

    [Fact]
    public void Ytdlp_gets_the_password_only_at_use_time_and_never_on_the_command_line()
    {
        ProxyCredentials.SetLookup(name => name == "Proxy:ProxyUrl" ? FakePass : null);
        var args = new List<string>();
        var env = YtDlpArgs.AppendNetworkArgs(args, new Preferences { ProxyMode = "Custom", ProxyUrl = "http://user@127.0.0.1:9" });

        Assert.DoesNotContain(args, a => a.Contains(FakePass));
        Assert.DoesNotContain("--proxy", args);
        Assert.NotNull(env);
        Assert.Equal(ProxyWithPass, env!["HTTPS_PROXY"]);
        Assert.Equal(ProxyWithPass, env["HTTP_PROXY"]);

        ProxyCredentials.SetLookup(null);
        args.Clear();
        Assert.Null(YtDlpArgs.AppendNetworkArgs(args, new Preferences { ProxyMode = "Custom", ProxyUrl = "http://127.0.0.1:9" }));
        Assert.Equal("http://127.0.0.1:9", args[args.IndexOf("--proxy") + 1]);
    }

    [Fact]
    public void Settings_show_the_password_masked_and_keep_it_when_the_mask_is_left()
    {
        var keys = SecureStore();
        var stored = ProxyCredentials.Store(keys, "YtDlpProxy", ProxyWithPass, current: "");
        Assert.Equal("http://user@127.0.0.1:9", stored);
        var shown = ProxyCredentials.Display(keys, "YtDlpProxy", stored);
        Assert.DoesNotContain(FakePass, shown);
        Assert.Contains(ProxyCredentials.Mask, shown);

        Assert.Equal(stored, ProxyCredentials.Store(keys, "YtDlpProxy", shown, stored));
        Assert.Equal(FakePass, keys.GetKey("Proxy:YtDlpProxy"));

        ProxyCredentials.Store(keys, "YtDlpProxy", "http://127.0.0.1:9", stored); // password removed
        Assert.Null(keys.GetKey("Proxy:YtDlpProxy"));
    }

    // ---- P4: share link switch ----

    [Fact]
    public void Share_link_command_follows_the_track_sharing_setting()
    {
        var prefsPath = Path.Combine(_dir, "prefs.json");
        using var prefs = new PreferencesService(prefsPath);
        var vm = new TrackDetailViewModel(null!, null!, new IdentityService(SecureStore()), prefs);

        prefs.Update(p => p.EnableTrackSharing = false);
        Assert.False(vm.CopyShareLinkCommand.CanExecute(null));
        Assert.False(vm.IsTrackSharingEnabled);

        prefs.Update(p => p.EnableTrackSharing = true);
        Assert.True(vm.CopyShareLinkCommand.CanExecute(null));
    }

    // ---- P5: badge issuer key handling ----

    [Fact]
    public void Badge_issuer_refuses_a_raw_key_argument()
    {
        var err = new StringWriter();
        var code = BadgeIssue.Run(new[] { "--key", "AAAA", "--keyid", "k" }, _ => null, new StringWriter(), err);
        Assert.Equal(2, code);
        Assert.Contains("--key-file", err.ToString());
    }

    [Theory]
    [InlineData("--days")]          // no number after it: would sign a badge that never expires
    [InlineData("--dayz", "30")]
    public void Badge_issuer_refuses_an_unknown_or_unfinished_argument(params string[] tail)
    {
        var err = new StringWriter();
        string[] args = ["--keyid", "k", "--badge", "founder", "--key-hash", new string('a', 64), "--issuer", "Test", .. tail];
        Assert.Equal(1, BadgeIssue.Run(args, _ => null, new StringWriter(), err));
        Assert.Contains("Argument 9", err.ToString());
    }

#if DEBUG // TrustedKeys.RegisterForTest exists only in Debug builds
    // ---- P5 + P7: issuer output, full-hash binding ----

    [Theory]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-5")]
    public void Badge_issuer_rejects_a_bad_days_value_without_crashing(string days)
    {
        var err = new StringWriter();
        var code = BadgeIssue.Run(new[] { "--days", days }, _ => null, new StringWriter(), err);
        Assert.Equal(1, code);
        Assert.Contains("--days", err.ToString());
    }

    [Fact]
    public void Issued_v3_badge_verifies_and_binds_to_the_full_key_hash()
    {
        using var issuerKey = ECDsa.Create(ECCurve.NamedCurves.nistP256); // throwaway, never written to disk
        var keyId = "test-" + Guid.NewGuid().ToString("N")[..8];
        var recipient = new IdentityService(SecureStore());
        var env = Convert.ToBase64String(issuerKey.ExportPkcs8PrivateKey());
        var stdout = new StringWriter();
        TrustedKeys.RegisterForTest(keyId, issuerKey.ExportSubjectPublicKeyInfo());
        try
        {
            var code = BadgeIssue.Run(
                new[] { "--keyid", keyId, "--badge", "founder", "--key-hash", recipient.PublicKeyHash,
                        "--fingerprint", recipient.Fingerprint, "--issuer", "Test" },
                name => name == BadgeIssue.KeyEnvVar ? env : null, stdout, new StringWriter());
            Assert.Equal(0, code);

            var badge = JsonSerializer.Deserialize<SignedBadge>(stdout.ToString())!;
            Assert.StartsWith("v3|", badge.CanonicalPayload());
            Assert.True(badge.IsValidFor(recipient.Fingerprint, recipient.PublicKeyHash));
            Assert.False(badge.IsValidFor(recipient.Fingerprint)); // the short fingerprint alone is not enough

            var tampered = new SignedBadge
            {
                KeyId = badge.KeyId, Signature = badge.Signature,
                Payload = badge.Payload with { RecipientKeyHash = new string('a', 64) },
            };
            Assert.False(tampered.IsValidFor(recipient.Fingerprint, new string('a', 64)));
        }
        finally { TrustedKeys.UnregisterForTest(keyId); }
    }

    [Fact]
    public void Legacy_v2_badge_bound_to_the_short_fingerprint_still_verifies()
    {
        using var issuerKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var keyId = "test-" + Guid.NewGuid().ToString("N")[..8];
        var badge = new SignedBadge { KeyId = keyId, Payload = new BadgePayload("NW-AAAA-BBBB-CCCC", "founder", 1_700_000_000, "Test") };
        badge.Signature = Convert.ToBase64String(issuerKey.SignData(Encoding.UTF8.GetBytes(badge.CanonicalPayload()), HashAlgorithmName.SHA256));
        TrustedKeys.RegisterForTest(keyId, issuerKey.ExportSubjectPublicKeyInfo());
        try
        {
            Assert.StartsWith("v2|", badge.CanonicalPayload());
            Assert.True(badge.IsValidFor("NW-AAAA-BBBB-CCCC", new string('b', 64)));
            // Adding a key hash to a v2 badge changes the signed form, so the signature no longer matches.
            var upgraded = new SignedBadge { KeyId = keyId, Signature = badge.Signature, Payload = badge.Payload with { RecipientKeyHash = new string('b', 64) } };
            Assert.False(upgraded.IsValidFor("NW-AAAA-BBBB-CCCC", new string('b', 64)));
        }
        finally { TrustedKeys.UnregisterForTest(keyId); }
    }
#endif

    [Fact]
    public void Public_key_hash_is_the_full_sha256_of_the_spki()
    {
        var identity = new IdentityService(SecureStore());
        var spki = identity.ExportPublicKey();
        Assert.Equal(Convert.ToHexString(SHA256.HashData(spki)).ToLowerInvariant(), identity.PublicKeyHash);
        Assert.Equal(64, identity.PublicKeyHash.Length);
        Assert.StartsWith("NW-", identity.Fingerprint);
    }

    // ---- P6: keystore fails closed without an OS store ----

    [Fact]
    public void Without_an_os_store_new_keys_stay_in_memory_only()
    {
        var store = WeakStore();
        Assert.False(store.PersistsSecurely);
        store.SaveKey("A", "1");

        Assert.Equal("1", store.GetKey("A"));
        Assert.True(store.IsSessionOnly);
        Assert.False(File.Exists(StorePath));
        Assert.Null(WeakStore().GetKey("A"));
    }

    [Fact]
    public void Legacy_fallback_keys_stay_readable_and_deletes_still_reach_disk()
    {
        WriteLegacyStore(new() { ["A"] = "1", ["B"] = "2" });
        var store = WeakStore();
        Assert.Equal("1", store.GetKey("A"));
        Assert.True(store.UsesWeakerFallback);

        store.SaveKey("C", "3");   // memory only
        store.DeleteKey("A");      // removed on disk too
        var next = WeakStore();
        Assert.Null(next.GetKey("A"));
        Assert.Equal("2", next.GetKey("B"));
        Assert.Null(next.GetKey("C"));
    }

    [Fact]
    public void Legacy_fallback_keys_move_into_the_os_store_when_one_is_available()
    {
        WriteLegacyStore(new() { ["A"] = "1" });
        var store = SecureStore();
        Assert.Equal("1", store.GetKey("A"));
        Assert.Equal(2, File.ReadAllBytes(StorePath)[5]); // protector id now the OS store
        Assert.False(store.UsesWeakerFallback);
        Assert.Equal("1", SecureStore().GetKey("A"));
    }

    [Fact]
    public void Existing_identity_still_loads_from_a_legacy_store_without_an_os_store()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        WriteLegacyStore(new() { ["Identity:PrivateKey"] = Convert.ToBase64String(key.ExportPkcs8PrivateKey()) });

        var identity = new IdentityService(WeakStore());

        Assert.False(identity.IdentityWasRegenerated);
        Assert.Equal(IdentityService.ComputeFingerprint(key.ExportSubjectPublicKeyInfo()), identity.Fingerprint);
        Assert.NotNull(WeakStore().GetKey("Identity:PrivateKey")); // still on disk
    }
}
