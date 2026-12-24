using System;
using System.IO;
using System.Threading.Tasks;
using NullWave.Services;
using NullWave.Services.Plugins;
using NullWave.Services.Security;
using NullWave.Services.SmartSorting;
using NullWave.ViewModels;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public class EmptiedKeyTests
{
    private sealed class Ring : ISecretProtector
    {
        public bool Locked;
        private readonly AesGcmProtector _inner = new(3, "x", new byte[32]);
        public byte Id => 3;
        public string Name => "lockable";
        public bool IsAvailable => true;
        public byte[] Protect(byte[] data) => Locked ? throw new InvalidOperationException("locked") : _inner.Protect(data);
        public byte[] Unprotect(byte[] data) => Locked ? throw new InvalidOperationException("locked") : _inner.Unprotect(data);
    }

    [Fact]
    public Task A_key_emptied_while_the_keyring_was_locked_is_deleted_at_the_next_try() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var dir = Directory.CreateTempSubdirectory("nw-emptied-key-").FullName;
        try
        {
            var path = Path.Combine(dir, "keys.enc");
            var ring = new Ring();
            var keys = new KeyStoreService(path, new byte[32], ring);
            keys.SaveKey("YouTube", "yt");
            using var prefs = new PreferencesService(Path.Combine(dir, "prefs.json"));
            using var db = new DatabaseService(prefs);
            using var library = new LibraryService(db, null, prefs, startBackgroundWork: false);
            using var ai = new LocalAIService();
            using var settings = new SettingsViewModel(keys, new SecureDeleteService(keys), prefs, ai, new PluginManager(),
                new ProviderRegistry(prefs), new PluginHostFactory(prefs, keys, library));
            ring.Locked = true;
            settings.YouTubeApiKey = "";
            settings.SaveKeysCommand.Execute(null); // "could not be saved"
            ring.Locked = false;
            settings.SaveKeysCommand.Execute(null);
            Assert.Null(new KeyStoreService(path, new byte[32], ring).GetKey("YouTube"));
        }
        finally { Directory.Delete(dir, true); }
        return true;
    }, default);
}
