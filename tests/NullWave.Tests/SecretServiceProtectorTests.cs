using System;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using NullWave.Helpers;
using NullWave.Services.Security;
using Xunit;

namespace NullWave.Tests;

[SupportedOSPlatform("linux")]
public sealed class SecretServiceProtectorTests
{
    [Theory]
    [InlineData(0, "", false, true)]            // found
    [InlineData(1, "", false, true)]            // keyring reached, nothing stored: the normal answer to the probe
    [InlineData(1, "Cannot autolaunch D-Bus", false, false)]
    [InlineData(2, "usage: secret-tool", false, false)]
    [InlineData(-1, "", true, false)]           // timed out
    [InlineData(-1, "No such file", false, false)] // secret-tool not installed
    public void Availability_is_judged_by_a_lookup_that_finds_nothing_not_by_a_version_flag(int exit, string error, bool timedOut, bool available)
    {
        string[]? sent = null;
        var protector = new SecretServiceProtector((args, _, _) =>
        {
            sent = args.ToArray();
            return new ProcessResult(exit, string.Empty, error, timedOut, false);
        });

        if (!OperatingSystem.IsLinux()) return; // the check only runs on Linux
        Assert.Equal(available, protector.IsAvailable);
        Assert.Equal("lookup", sent![0]);
        Assert.DoesNotContain("--version", sent);
    }

    [Fact]
    public void Lookup_timeout_is_reported_as_locked_or_unavailable()
    {
        var protector = new SecretServiceProtector((_, _, _) =>
            new ProcessResult(-1, string.Empty, string.Empty, TimedOut: true, Canceled: false));

        var error = Assert.Throws<InvalidOperationException>(() => protector.Unprotect(Array.Empty<byte>()));

        Assert.Contains("timed out", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Missing_secret_is_distinguished_from_a_lookup_error()
    {
        var protector = new SecretServiceProtector((_, _, _) =>
            new ProcessResult(1, string.Empty, string.Empty, TimedOut: false, Canceled: false));

        var error = Assert.Throws<InvalidOperationException>(() => protector.Unprotect(Array.Empty<byte>()));

        Assert.Contains("Master key missing", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Locked_secret_service_is_not_mistaken_for_a_missing_secret()
    {
        var protector = new SecretServiceProtector((_, _, _) =>
            new ProcessResult(1, string.Empty, "The keyring is locked", TimedOut: false, Canceled: false));

        var error = Assert.Throws<InvalidOperationException>(() => protector.Unprotect(Array.Empty<byte>()));

        Assert.Contains("lookup failed", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("locked", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Delete_all_keys_clears_the_secret_service_master_key_attributes()
    {
        var directory = Path.Combine(Path.GetTempPath(), "nw-secret-clear-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var key = new byte[32];
        string[]? clearArguments = null;
        var secretService = new SecretServiceProtector((args, _, _) =>
        {
            clearArguments = args.ToArray();
            return new ProcessResult(0, string.Empty, string.Empty, false, false);
        });

        try
        {
            var store = new KeyStoreService(
                Path.Combine(directory, "keys.enc"),
                key,
                new AesGcmProtector(1, "test", key),
                secretService);
            store.SaveKey("A", "secret");

            store.DeleteAllKeys();

            Assert.Equal(
                new[] { "clear", "application", "dev.nullwave.keystore", "purpose", "keystore-master" },
                clearArguments);
        }
        finally
        {
            try { Directory.Delete(directory, recursive: true); } catch { }
        }
    }
}
