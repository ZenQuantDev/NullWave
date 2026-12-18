using System;
using System.Collections.Concurrent;
using NullWave.Plugins.Contracts;
using NullWave.Services.Security;

namespace NullWave.Services.Plugins;

/// <summary>
/// One <see cref="PluginHost"/> per plugin id, shared by discovery, the plugin manager and the Settings row, so the
/// plugin, its settings UI and its re-initializations all see the same host (settings events, HTTP client).
/// </summary>
public sealed class PluginHostFactory
{
    private readonly ConcurrentDictionary<string, PluginHost> _hosts = new(StringComparer.OrdinalIgnoreCase);
    private readonly PreferencesService _prefs;
    private readonly KeyStoreService _keyStore;
    private readonly LibraryService _library;

    public PluginHostFactory(PreferencesService prefs, KeyStoreService keyStore, LibraryService library)
    {
        _prefs = prefs;
        _keyStore = keyStore;
        _library = library;
    }

    /// <summary>The next load gets a fresh host: its manifest may have changed.</summary>
    public void Forget(string id) => _hosts.TryRemove(id, out _);

    /// <summary>Gets the plugin's host, creating it on the first request and reusing it afterwards.</summary>
    public PluginHost For(PluginManifest manifest) =>
        _hosts.GetOrAdd(manifest.Id, _ => new PluginHost(_prefs, _keyStore, manifest, _library));
}
