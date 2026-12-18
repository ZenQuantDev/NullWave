using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Serilog;
using NullWave.Plugins.Contracts;

namespace NullWave.Services.Plugins;

/// <summary>
/// Nuclear-style provider registry. Tracks which providers are registered
/// and which is active per kind. Thread-safe. Persists user choices via
/// the PreferencesService (injected).
/// </summary>
public sealed class ProviderRegistry
{
    private readonly ConcurrentDictionary<string, IProvider> _providers = new();
    private readonly ConcurrentDictionary<ProviderKind, string> _activeByKind = new();
    private readonly PreferencesService _prefs;
    private readonly ILogger _logger;

    public event Action? ProvidersChanged;

    public ProviderRegistry(PreferencesService prefs, ILogger? logger = null)
    {
        _prefs = prefs;
        _logger = logger ?? Log.ForContext<ProviderRegistry>();
        LoadPersistedChoices();
    }

    /// <summary>Adds a provider (a repeated id is ignored). For each kind it serves, it becomes active if the user's saved choice points to it or nothing is active yet. A provider that forces a paired one also activates that one.</summary>
    public string Register(IProvider provider)
    {
        var id = provider.Descriptor.Id;
        if (!_providers.TryAdd(id, provider))
        {
            _logger.Warning("Provider {Id} already registered, skipping", id);
            return id;
        }
        var kinds = KindsOf(provider);
        foreach (var kind in kinds)
        {
            // Check persisted choice NOW that provider is registered
            var persisted = GetPersistedChoice(kind);
            if (persisted == id || (persisted != null && _providers.ContainsKey(persisted)))
            {
                _activeByKind[kind] = persisted ?? id;
            }
            else if (!_activeByKind.ContainsKey(kind))
            {
                _activeByKind[kind] = id;
            }
        }
        _logger.Debug("Registered provider: {Id} (kinds={Kinds}, name={Name})",
            id, string.Join(",", kinds), provider.Descriptor.DisplayName);

        // Handle pairing locks: if this provider forces a paired provider, activate it.
        if (provider.Descriptor.PairedWithProviderId is { } pairedId
            && _providers.TryGetValue(pairedId, out _))
        {
            // Find the kind of the paired provider and activate it
            var paired = _providers[pairedId];
            _activeByKind[paired.Descriptor.Kind] = pairedId;
        }

        ProvidersChanged?.Invoke();
        return id;
    }

    /// <summary>Removes a provider. If it was the active one for a kind, the first other provider of that kind takes over. Returns false if the id was unknown.</summary>
    public bool Unregister(string id)
    {
        if (!_providers.TryRemove(id, out var provider))
            return false;

        // If this was the active provider for a kind, fall back to another registered provider of that kind
        foreach (var kind in KindsOf(provider))
        {
            if (!_activeByKind.TryGetValue(kind, out var activeId) || activeId != id) continue;
            _activeByKind.TryRemove(kind, out _);
            var fallback = _providers.Values.FirstOrDefault(p => KindsOf(p).Contains(kind));
            if (fallback != null)
                _activeByKind[kind] = fallback.Descriptor.Id;
        }

        ProvidersChanged?.Invoke();
        return true;
    }

    /// <summary>Lists registered providers, optionally only those serving one kind.</summary>
    public IReadOnlyList<IProvider> List(ProviderKind? kind = null)
    {
        var all = _providers.Values.AsEnumerable();
        if (kind.HasValue)
            all = all.Where(p => KindsOf(p).Contains(kind.Value));
        return all.ToList();
    }

    /// <summary>Finds a provider by id, or null.</summary>
    public IProvider? Get(string id) =>
        _providers.TryGetValue(id, out var p) ? p : null;

    /// <summary>The provider the user chose for this kind, whether or not it is usable right now.</summary>
    public IProvider? GetActive(ProviderKind kind) =>
        _activeByKind.TryGetValue(kind, out var id) && _providers.TryGetValue(id, out var p)
            ? p
            : null;

    /// <summary>The provider callers should route a <paramref name="kind"/> request to: the user's active
    /// choice while it is enabled and available, else the first provider of that kind that is.
    /// Null means "this feature is off".</summary>
    public T? GetActive<T>(ProviderKind kind) where T : class, IProvider =>
        GetActive(kind) is T p && IsUsable(p) ? p : List(kind).OfType<T>().FirstOrDefault(IsUsable);

    private static bool IsUsable(IProvider p) => p.IsEnabled && p.State == PluginState.Available;

    /// <summary>For single-active kinds, just the chosen provider; for the others, every enabled and available provider of that kind.</summary>
    public IEnumerable<IProvider> GetAllActive(ProviderKind kind) =>
        kind.IsSingleActive()
            ? (GetActive(kind) is { } single ? new[] { single } : Array.Empty<IProvider>())
            : _providers.Values.Where(p => KindsOf(p).Contains(kind) && IsUsable(p));

    /// <summary>Makes a provider the active one for a kind and saves the choice. Unknown ids and kinds the provider doesn't serve are refused with a warning.</summary>
    public void SetActive(ProviderKind kind, string id)
    {
        if (!_providers.TryGetValue(id, out var provider))
        {
            _logger.Warning("Cannot activate unknown provider {Id}", id);
            return;
        }
        if (!KindsOf(provider).Contains(kind))
        {
            _logger.Warning("Provider {Id} does not provide {Requested}", id, kind);
            return;
        }

        _activeByKind[kind] = id;
        PersistChoice(kind, id);
        ProvidersChanged?.Invoke();
    }

    /// <summary>Every kind a provider serves: its primary <see cref="ProviderDescriptor.Kind"/> plus each kind
    /// interface it implements (a Last.fm plugin is both Metadata and Scrobble).</summary>
    public static IReadOnlyList<ProviderKind> KindsOf(IProvider provider)
    {
        var kinds = new List<ProviderKind> { provider.Descriptor.Kind };
        void Add(bool implements, ProviderKind kind) { if (implements && !kinds.Contains(kind)) kinds.Add(kind); }
        Add(provider is IDownloadProvider, ProviderKind.Download);
        Add(provider is IMetadataProvider, ProviderKind.Metadata);
        Add(provider is IRadioProvider, ProviderKind.Radio);
        Add(provider is IMoodProvider, ProviderKind.Mood);
        Add(provider is IWeatherProvider, ProviderKind.Weather);
        Add(provider is IScrobbleProvider, ProviderKind.Scrobble);
        Add(provider is ILyricsProvider, ProviderKind.Lyrics);
        Add(provider is IPlaylistImportProvider, ProviderKind.PlaylistImport);
        Add(provider is IDiscoveryProvider, ProviderKind.Discovery);
        return kinds;
    }

    // --- Persistence ---

    private string PrefsKey(ProviderKind kind) => $"ActiveProvider:{kind}";

    private string? GetPersistedChoice(ProviderKind kind)
    {
        // We store these as regular string preferences.
        // Using reflection-free access via the plugin configs bag is simpler.
        var cfg = _prefs.Current.PluginConfigs.FirstOrDefault(c => c.Name == "ProviderRegistry");
        return cfg?.Settings.TryGetValue(PrefsKey(kind), out var v) == true ? v : null;
    }

    private void PersistChoice(ProviderKind kind, string id)
    {
        _prefs.Update(p =>
        {
            var cfg = p.PluginConfigs.FirstOrDefault(c => c.Name == "ProviderRegistry");
            if (cfg == null)
            {
                cfg = new Models.PluginConfig { Name = "ProviderRegistry" };
                p.PluginConfigs.Add(cfg);
            }
            cfg.Settings[PrefsKey(kind)] = id;
        });
    }

    private void LoadPersistedChoices()
    {
        var cfg = _prefs.Current.PluginConfigs.FirstOrDefault(c => c.Name == "ProviderRegistry");
        if (cfg == null) return;
        foreach (var kind in Enum.GetValues<ProviderKind>())
        {
            if (cfg.Settings.TryGetValue(PrefsKey(kind), out var id))
                _activeByKind[kind] = id;
        }
    }
}