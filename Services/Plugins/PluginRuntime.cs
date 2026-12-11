using System;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;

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
        try
        {
            // Discovery runs plugin code: keep it off the window thread.
            var loaded = await Task.Run(() => discovery.LoadOneAsync(dir, hosts.For, enabledState, isTrusted));
            if (loaded is not { } result) return false;
            manager.Register(result.Plugin, result.Manifest);
            if (result.Plugin is IProvider provider) registry.Register(provider);
            return true;
        }
        finally { _gate.Release(); }
    }

    /// <summary>Shuts a user plugin down and lets go of its code. Built-in plugins are left alone.</summary>
    public async Task UnloadAsync(string id)
    {
        if (PluginTrust.BuiltInIds.Contains(id)) return;
        await _gate.WaitAsync();
        try
        {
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
        finally { _gate.Release(); }
    }
}
