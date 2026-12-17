using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Serilog;
using NullWave.Plugins.Contracts;

namespace NullWave.Services.Plugins;

/// <summary>
/// Central registry for all plugins. Handles registration, lookup, and lifecycle.
/// </summary>
public class PluginManager
{
    /// <summary>How long one plugin may take to initialize before the app carries on without it.</summary>
    public static readonly TimeSpan DefaultInitTimeout = TimeSpan.FromSeconds(8);

    private readonly List<IPlugin> _plugins = new();
    private readonly Dictionary<string, PluginManifest> _manifests = new(StringComparer.OrdinalIgnoreCase);
    private readonly ILogger _logger;
    private readonly object _shutdownLock = new();
    private Task? _shutdownTask;

    public IReadOnlyList<IPlugin> Plugins => Snapshot();

    // A plugin can finish loading while the app exits, so the list is only touched under _shutdownLock.
    private List<IPlugin> Snapshot() { lock (_shutdownLock) return _plugins.ToList(); }
    public event Action<IPlugin, PluginManifest?>? PluginRegistered;

    public PluginManager(ILogger? logger = null)
    {
        _logger = logger ?? Log.ForContext<PluginManager>();
    }

    /// <summary>Register a plugin. A second plugin with the same Id is ignored with a warning; names may repeat.</summary>
    public void Register<T>(T plugin, PluginManifest? manifest = null) where T : IPlugin
    {
        bool late;
        lock (_shutdownLock)
        {
            if (GetById(plugin.Id) != null)
            {
                _logger.Warning("Plugin {PluginId} ({PluginName}) already registered, skipping", plugin.Id, plugin.Name);
                return;
            }
            late = _shutdownTask != null;
            if (!late)
            {
                _plugins.Add(plugin);
                if (manifest != null) _manifests[plugin.Id] = manifest;
            }
        }
        if (late)
        {
            _ = ShutdownOneAsync(plugin, CancellationToken.None); // it loaded after shutdown began
            return;
        }
        _logger.Debug("Registered plugin: {PluginName} ({PluginType})",
            plugin.Name, typeof(T).Name);

        PluginRegistered?.Invoke(plugin, manifest);
    }

    public event Action<IPlugin>? PluginRemoved;

    /// <summary>Shuts one plugin down and forgets it.</summary>
    public async Task RemoveAsync(IPlugin plugin)
    {
        try
        {
            await Task.Run(() => plugin.ShutdownAsync(CancellationToken.None)).WaitAsync(DefaultInitTimeout);
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Error shutting down plugin: {PluginName}", plugin.Name);
        }
        lock (_shutdownLock)
        {
            _plugins.Remove(plugin);
            _manifests.Remove(plugin.Id);
        }
        PluginRemoved?.Invoke(plugin);
    }

    /// <summary>The discovery manifest for an external plugin, or null for built-ins.</summary>
    public PluginManifest? GetManifest(IPlugin plugin)
    {
        lock (_shutdownLock) return _manifests.GetValueOrDefault(plugin.Id);
    }

    /// <summary>Lookup a plugin by its <see cref="IPlugin.Id"/> (case-insensitive).</summary>
    public IPlugin? GetById(string id) =>
        Snapshot().FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Get the first enabled, non-error plugin of type <typeparamref name="T"/>.
    /// </summary>
    public T? Get<T>() where T : class, IPlugin
    {
        return Snapshot()
            .OfType<T>()
            .FirstOrDefault(p => p.IsEnabled && p.State == PluginState.Available);
    }

    /// <summary>
    /// Get all enabled, non-error plugins of type <typeparamref name="T"/>.
    /// </summary>
    public IEnumerable<T> GetAll<T>() where T : class, IPlugin
    {
        return Snapshot()
            .OfType<T>()
            .Where(p => p.IsEnabled && p.State != PluginState.Error);
    }

    /// <summary>Lookup a plugin by its <see cref="IPlugin.Name"/>.</summary>
    public IPlugin? GetByName(string name)
    {
        return Snapshot().FirstOrDefault(p =>
            p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Initialize every enabled plugin at the same time. Total start-up time is the slowest plugin,
    /// not the sum. A plugin that does not finish within <paramref name="perPluginTimeout"/> is marked
    /// Error and the app carries on without it. Failures are logged, not thrown.
    /// Each plugin's own start-up code runs on a pool thread, so a plugin that blocks (for example
    /// while waiting for a process) cannot freeze the window.
    /// </summary>
    public async Task InitializeAllAsync(
        Func<IPlugin, IPluginHost> hostFactory, CancellationToken ct = default, TimeSpan? perPluginTimeout = null)
    {
        var timeout = perPluginTimeout ?? DefaultInitTimeout;
        // Plugins with a discovery manifest were already initialized by PluginDiscovery.
        var pending = Snapshot().Where(p => p.IsEnabled && p.State != PluginState.Available && GetManifest(p) == null).ToList();
        await Task.WhenAll(pending.Select(p => InitializeOneAsync(p, hostFactory(p), timeout, ct)));
    }

    private async Task InitializeOneAsync(IPlugin plugin, IPluginHost host, TimeSpan timeout, CancellationToken ct)
    {
        try
        {
            _logger.Information("Initializing plugin: {PluginName}", plugin.Name);
            plugin.State = PluginState.Loading;

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(timeout);

            var init = Task.Run(() => plugin.InitializeAsync(host, cts.Token));
            var finished = await Task.WhenAny(init, Task.Delay(timeout, cts.Token));

            if (!ReferenceEquals(finished, init))
            {
                // The plugin ignored its cancellation token (or app shutdown cancelled us).
                // Observe any late failure so it does not surface as an unobserved task exception.
                _ = init.ContinueWith(t => { _ = t.Exception; },
                    CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);

                if (ct.IsCancellationRequested)
                {
                    plugin.State = PluginState.Unavailable;
                    return;
                }

                plugin.State = PluginState.Error;
                _logger.Warning("Plugin {PluginName} did not finish initializing within {Seconds:F1}s; continuing without it",
                    plugin.Name, timeout.TotalSeconds);
                return;
            }

            var success = await init;
            cts.Cancel();   // releases the timeout timer
            plugin.State = success
                ? PluginState.Available
                : plugin.State is PluginState.Disabled or PluginState.Unavailable
                    ? plugin.State
                    : PluginState.Error;

            if (!success)
                _logger.Information("Plugin {Name} initialized without optional configuration - its features stay off until configured", plugin.Name);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // The plugin honoured the timeout token.
            plugin.State = PluginState.Error;
            _logger.Warning("Plugin {PluginName} did not finish initializing within {Seconds:F1}s; continuing without it",
                plugin.Name, timeout.TotalSeconds);
        }
        catch (OperationCanceledException)
        {
            plugin.State = PluginState.Unavailable;
        }
        catch (Exception ex)
        {
            plugin.State = PluginState.Error;
            _logger.Error(ex, "Failed to initialize plugin: {PluginName}", plugin.Name);
        }
    }

    /// <summary>
    /// Shut down every registered plugin once. Both the exit command and the window-closing handler
    /// call this; whichever arrives first starts it, the other awaits the same task.
    /// </summary>
    public Task ShutdownAllAsync(CancellationToken ct = default)
    {
        lock (_shutdownLock)
        {
            return _shutdownTask ??= ShutdownCoreAsync(ct);
        }
    }

    // All at once: the window waits only briefly at exit, so one slow plugin must not keep the others from stopping.
    private Task ShutdownCoreAsync(CancellationToken ct) =>
        Task.WhenAll(Snapshot().Select(plugin => ShutdownOneAsync(plugin, ct)));

    private async Task ShutdownOneAsync(IPlugin plugin, CancellationToken ct)
    {
        try
        {
            _logger.Information("Shutting down plugin: {PluginName}", plugin.Name);
            // ConfigureAwait: the exit path blocks the window thread while it waits for this.
            await Task.Run(() => plugin.ShutdownAsync(ct)).WaitAsync(DefaultInitTimeout).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error shutting down plugin: {PluginName}", plugin.Name);
        }
    }
}