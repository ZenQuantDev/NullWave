using System;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;
using NullWave.Services.Plugins.Store;

namespace NullWave.Services.Plugins;

/// <summary>Loads and unloads one user plugin while the app runs. Call it on the window thread.</summary>
public sealed class PluginRuntime(PluginManager manager, ProviderRegistry registry, PluginDiscovery discovery,
    PluginHostFactory hosts, Func<PluginManifest, bool> enabledState, Func<PluginManifest, string, bool> isTrusted)
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public PluginDiscovery Discovery => discovery;

    /// <summary>False when the folder did not load; the reason is then in <see cref="PluginDiscovery.Failures"/>.</summary>
    public async Task<bool> LoadAsync(string dir)
    {
        await _gate.WaitAsync();
        try { return await LoadCoreAsync(dir); }
        finally { _gate.Release(); }
    }

    /// <summary>Swaps a running copy for the one in this folder, with nothing else loading in between.</summary>
    public async Task<bool> ReplaceAsync(string id, string dir)
    {
        await _gate.WaitAsync();
        try
        {
            await UnloadCoreAsync(id);
            return await LoadCoreAsync(dir);
        }
        finally { _gate.Release(); }
    }

    private async Task<bool> LoadCoreAsync(string dir)
    {
        // Discovery runs plugin code: keep it off the window thread.
        var loaded = await Task.Run(() => discovery.LoadOneAsync(dir, hosts.For, enabledState, isTrusted));
        if (loaded is not { } result) return false;
        manager.Register(result.Plugin, result.Manifest);
        if (result.Plugin is IProvider provider) registry.Register(provider);
        return true;
    }

    /// <summary>True when a plugin's running copy is the one inside NullWave: another copy takes over at the next start.</summary>
    public bool RunsInApp(string id) =>
        PluginTrust.BuiltInIds.Contains(id) && manager.GetById(id) is { } plugin and not OutOfProcessProvider;

    /// <summary>Shuts a user plugin down and lets go of its code. The plugins inside NullWave are left alone.</summary>
    public async Task UnloadAsync(string id)
    {
        await _gate.WaitAsync();
        try { await UnloadCoreAsync(id); }
        finally { _gate.Release(); }
    }

    private async Task UnloadCoreAsync(string id)
    {
        if (RunsInApp(id)) return;
        if (manager.GetById(id) is { } plugin)
        {
            if (plugin is IProvider provider) registry.Unregister(provider.Descriptor.Id);
            await manager.RemoveAsync(plugin);
            // A store plugin's object is the app's own proxy class: only plugin assemblies are dropped.
            var assembly = plugin.GetType().Assembly;
            if (assembly != typeof(PluginRuntime).Assembly) PlaybackEventHub.Shared.Drop(assembly);
        }
        hosts.Forget(id);
        discovery.Unload(id);
    }
}
