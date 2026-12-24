using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Threading;
using System.Threading.Tasks;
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

    // A keyring in memory that answers like secret-tool.
    private sealed class Keyring
    {
        public Dictionary<string, string> Items { get; } = new();
        public ManualResetEventSlim StoreMayFinish { get; } = new(true);
        public bool IsLocked { get; set; }

        public ProcessResult Run(IReadOnlyList<string> args, string? input, TimeSpan timeout)
        {
            var purpose = args[^1];
            if (IsLocked) return new(-1, string.Empty, string.Empty, TimedOut: true, Canceled: false);
            switch (args[0])
            {
                case "store": StoreMayFinish.Wait(); Items[purpose] = input!; return Result(0);
                case "clear": return Result(Items.Remove(purpose) ? 0 : 1);
                default: return Items.TryGetValue(purpose, out var v) ? Result(0, v) : Result(1);
            }
        }

        private static ProcessResult Result(int exit, string output = "") => new(exit, output, string.Empty, false, false);
    }

    private static readonly string NormalFolder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nullwave");

    private static KeyStoreService Open(Keyring keyring, string folder, string? keyringFolder = null)
    {
        var protector = new SecretServiceProtector(keyring.Run, Path.Combine(keyringFolder ?? folder, "keys.enc"));
        return new KeyStoreService(Path.Combine(folder, "keys.enc"), new byte[32], protector, protector);
    }

    [Fact]
    public void Deleting_all_keys_in_a_test_folder_leaves_the_normal_folder_readable()
    {
        var root = Directory.CreateTempSubdirectory("nw-keyring-").FullName;
        try
        {
            var keyring = new Keyring();
            string normal = Path.Combine(root, "normal"), test = Path.Combine(root, "test");
            Open(keyring, normal, NormalFolder).SaveKey("A", "real");
            var testStore = Open(keyring, test);
            testStore.SaveKey("A", "test");
            Assert.Equal(2, keyring.Items.Count);
            Assert.Contains("keystore-master", keyring.Items.Keys); // the normal folder keeps its key: older versions can read it

            testStore.DeleteAllKeys();

            Assert.False(testStore.SecretServiceClearFailed);
            Assert.Equal("real", Open(keyring, normal, NormalFolder).GetKey("A"));
            Assert.Single(keyring.Items);
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void A_test_folder_written_with_the_shared_key_gets_its_own_and_can_be_moved()
    {
        var root = Directory.CreateTempSubdirectory("nw-keyring-").FullName;
        try
        {
            var keyring = new Keyring();
            string old = Path.Combine(root, "old"), moved = Path.Combine(root, "moved");
            Open(keyring, old, NormalFolder).SaveKey("A", "secret"); // as an older version wrote it

            Assert.Equal("secret", Open(keyring, old).GetKey("A"));
            keyring.Items.Remove("keystore-master");
            Directory.Move(old, moved);

            Assert.Equal("secret", Open(keyring, moved).GetKey("A"));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void Deleting_when_the_keyring_holds_nothing_is_not_a_failure()
    {
        var root = Directory.CreateTempSubdirectory("nw-keyring-").FullName;
        try
        {
            var store = Open(new Keyring(), root, NormalFolder);
            store.DeleteAllKeys();
            Assert.False(store.SecretServiceClearFailed);
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task A_locked_keyring_is_reported_and_nothing_is_paired_with_a_passing_identity()
    {
        var root = Directory.CreateTempSubdirectory("nw-keyring-").FullName;
        try
        {
            var keyring = new Keyring();
            var identity = new IdentityService(Open(keyring, root));
            var hash = identity.PublicKeyHash;
            await identity.Saving;

            keyring.IsLocked = true;
            var locked = Open(keyring, root);
            Assert.True(locked.IsProtectorMissing); // the start-up warning
            Assert.Throws<InvalidOperationException>(() => new IdentityService(locked).CreateTlsCertificate());

            keyring.IsLocked = false;
            var back = new IdentityService(Open(keyring, root));
            Assert.Equal(hash, back.PublicKeyHash);
            back.CreateTlsCertificate().Dispose();
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task After_the_keys_are_deleted_nothing_is_paired_with_the_old_identity()
    {
        var root = Directory.CreateTempSubdirectory("nw-keyring-").FullName;
        try
        {
            var store = Open(new Keyring(), root);
            var identity = new IdentityService(store);
            identity.CreateTlsCertificate().Dispose();
            await identity.Saving;

            store.DeleteAllKeys();
            Assert.Throws<InvalidOperationException>(() => identity.CreateTlsCertificate());
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task A_slow_keyring_does_not_hold_up_a_new_identity()
    {
        var root = Directory.CreateTempSubdirectory("nw-keyring-").FullName;
        try
        {
            var keyring = new Keyring();
            var store = Open(keyring, root);
            var identity = new IdentityService(store);
            Assert.Empty(keyring.Items); // nothing is made at start
            Assert.Null(store.GetKey("Identity:PrivateKey"));

            keyring.StoreMayFinish.Reset();
            var saving = store.SaveKeyWithoutWaiting("A", "secret");
            Assert.False(saving.IsCompleted);
            Assert.Equal("secret", await Task.Run(() => store.GetKey("A")).WaitAsync(TimeSpan.FromSeconds(5))); // reading does not wait either
            keyring.StoreMayFinish.Set();
            await saving;

            var hash = identity.PublicKeyHash;
            await identity.Saving; // or the folder goes while the key is still being written
            Assert.Equal(64, hash.Length);
            Assert.Equal(hash, new IdentityService(store).PublicKeyHash); // a second reader gets the same key at once
            var reopened = Open(keyring, root);
            Assert.Equal("secret", reopened.GetKey("A"));
            Assert.NotNull(reopened.GetKey("Identity:PrivateKey"));
        }
        finally { Directory.Delete(root, recursive: true); }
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
