using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Plugins.Contracts;
using NullWave.Services.Plugins.Store;
using Serilog;

namespace NullWave.Services.Plugins;

/// <summary>A plugin that was found and not loaded. Manifest is null when plugin.json could not be read.</summary>
public sealed record PluginLoadFailure(string Name, string Dir, string Reason, string? Detail, PluginManifest? Manifest);

public class PluginDiscovery
{
    private readonly string[] _pluginRoots;
    private readonly Dictionary<string, AssemblyLoadContext> _contexts = new();
    private readonly object _gate = new(); // folders load at the same time: guards _contexts and the result lists
    private readonly TimeSpan _initTimeout;

    /// <summary>
    /// Shared JSON options for manifest deserialization.
    /// Case-insensitive property names and string enum conversion.
    /// </summary>
    public static readonly JsonSerializerOptions ManifestJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Converters = { new JsonStringEnumConverter() }
    };

    public PluginDiscovery(string pluginsDirectory, TimeSpan? initTimeout = null)
        : this(new[] { pluginsDirectory }, initTimeout)
    {
    }

    /// <summary>Roots are probed in order; the first root declaring a manifest Id owns it.</summary>
    public PluginDiscovery(IEnumerable<string> pluginRoots, TimeSpan? initTimeout = null)
    {
        _pluginRoots = pluginRoots.Where(root => !string.IsNullOrWhiteSpace(root)).ToArray();
        _initTimeout = initTimeout ?? PluginManager.DefaultInitTimeout;
        foreach (var root in _pluginRoots)
        {
            try
            {
                Directory.CreateDirectory(root);
            }
            catch (Exception ex)
            {
                Log.Debug(ex, "[PluginDiscovery] Could not create plugin root {Root}", root);
            }
        }
    }

    /// <summary>Ordered candidate directories. Missing or unreadable roots are skipped.</summary>
    public static IEnumerable<string> EnumeratePluginDirectories(IEnumerable<string> roots)
    {
        foreach (var root in roots)
        {
            if (string.IsNullOrWhiteSpace(root)) continue;

            string[] directories;
            try
            {
                directories = Directory.GetDirectories(root);
            }
            catch (DirectoryNotFoundException)
            {
                continue;
            }
            catch (UnauthorizedAccessException ex)
            {
                Log.Debug(ex, "[PluginDiscovery] Cannot enumerate plugin root {Root}", root);
                continue;
            }

            foreach (var directory in directories.OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
                yield return directory;
        }
    }

    /// <summary>Plugins skipped by the trust check in the last discovery: new, or changed since approval.</summary>
    public List<(PluginManifest Manifest, string Dir)> NeedsApproval { get; } = new();

    /// <summary>User plugins left out of the last discovery because they use a built-in plugin's id.</summary>
    public List<PluginManifest> UsesBuiltInName { get; } = new();

    /// <summary>Plugins found but not loaded, with the reason: <c>Plugin_Problem_{Reason}</c> is its text.</summary>
    public List<PluginLoadFailure> Failures { get; } = new();

    private PluginLoadContext? Failed(string dir, PluginManifest? manifest, string reason, string? detail = null)
    {
        lock (_gate)
            Failures.Add(new PluginLoadFailure(manifest?.Name is { Length: > 0 } name ? name : Path.GetFileName(dir), dir, reason, detail, manifest));
        return null;
    }

    /// <summary>The id a folder declares, or null. Only used to group folders that compete for one id.</summary>
    private static string? PeekId(string dir)
    {
        try
        {
            var json = File.ReadAllText(Path.Combine(dir, "plugin.json"));
            return JsonSerializer.Deserialize<PluginManifest>(json, ManifestJsonOptions)?.Id;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    /// <summary>The folder whose plugins may use the built-in ids.</summary>
    public string BuiltInRoot { get; init; } = NullWavePaths.BundledPluginsDir;

    /// <summary>Finds the plugins in the plugin folders and loads the ones that are switched on and trusted. The rest end up in <see cref="NeedsApproval"/> or <see cref="Failures"/>.</summary>
    public async Task<List<(PluginManifest Manifest, IPlugin Plugin)>> DiscoverAndLoadAsync(
        Func<PluginManifest, IPluginHost> hostFactory,
        CancellationToken ct = default,
        Func<PluginManifest, bool>? enabledState = null,
        Func<PluginManifest, string, bool>? isTrusted = null)
    {
        NeedsApproval.Clear();
        UsesBuiltInName.Clear();
        Failures.Clear();
        var dirs = EnumeratePluginDirectories(_pluginRoots).ToList();
        var results = new (PluginManifest Manifest, IPlugin Plugin)?[dirs.Count];

        // Plugins start at the same time, so start-up waits for the slowest one, not for all of them in turn.
        // Folders that declare the same id still go one after another, in root order.
        var groups = Enumerable.Range(0, dirs.Count)
            .GroupBy(i => PeekId(dirs[i]) ?? dirs[i], StringComparer.OrdinalIgnoreCase);
        await Task.WhenAll(groups.Select(group => Task.Run(async () =>
        {
            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var i in group)
            {
                if (ct.IsCancellationRequested)
                    break;

                try
                {
                    var result = await LoadPluginFromDirectoryAsync(
                        dirs[i], hostFactory, ct, enabledState, seenIds, isTrusted);
                    // Claimed only once it loads, so a copy that cannot load leaves the bundled one working.
                    if (result != null && seenIds.Add(result.Value.Manifest.Id))
                        results[i] = result;
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "[PluginDiscovery] Failed to load plugin from {Dir}", dirs[i]);
                    Failed(dirs[i], null, "Start", ex.Message);
                }
            }
        })));

        // Finish order is random; the user sees these lists in folder order.
        Failures.Sort((a, b) => dirs.IndexOf(a.Dir).CompareTo(dirs.IndexOf(b.Dir)));
        NeedsApproval.Sort((a, b) => dirs.IndexOf(a.Dir).CompareTo(dirs.IndexOf(b.Dir)));
        return results.Where(r => r != null).Select(r => r!.Value).ToList();
    }

    private async Task<(PluginManifest Manifest, IPlugin Plugin)?> LoadPluginFromDirectoryAsync(
        string pluginDir,
        Func<PluginManifest, IPluginHost> hostFactory,
        CancellationToken ct,
        Func<PluginManifest, bool>? enabledState,
        HashSet<string> seenIds,
        Func<PluginManifest, string, bool>? isTrusted = null)
    {
        var manifestPath = Path.Combine(pluginDir, "plugin.json");
        if (!File.Exists(manifestPath))
        {
            Log.Debug("[PluginDiscovery] No plugin.json in {Dir}, skipping", pluginDir);
            return null;
        }

        // Parse manifest
        PluginManifest? manifest;
        try
        {
            var json = await File.ReadAllTextAsync(manifestPath, ct);
            manifest = JsonSerializer.Deserialize<PluginManifest>(json, ManifestJsonOptions);
        }
        catch (JsonException ex)
        {
            Log.Warning(ex, "[PluginDiscovery] Invalid plugin.json in {Dir}", pluginDir);
            Failed(pluginDir, null, "Manifest", ex.Message);
            return null;
        }

        if (manifest == null)
        {
            Log.Warning("[PluginDiscovery] plugin.json deserialized to null in {Dir}", pluginDir);
            Failed(pluginDir, null, "Manifest");
            return null;
        }

        // Validate manifest
        var validationError = ValidateManifest(manifest);
        if (validationError != null)
        {
            Log.Warning("[PluginDiscovery] Manifest validation failed for {PluginId}: {Error}",
                manifest.Id, validationError);
            Failed(pluginDir, manifest, "Manifest", validationError);
            return null;
        }

        var builtIn = PluginTrust.IsInside(pluginDir, BuiltInRoot);
        var fromStore = File.Exists(Path.Combine(pluginDir, PluginStore.Marker));
        if (!builtIn && fromStore && PluginTrust.IsBuiltInStorePlugin(manifest.Id))
        {
            // Its signature was checked when it was installed; the fingerprint from then proves it is still that copy. Anything
            // else under a built-in name is never offered for approval: it would get the keys of the real plugin.
            if (isTrusted?.Invoke(manifest, pluginDir) != true)
            {
                Log.Warning("[PluginDiscovery] The store copy of {PluginId} changed since it was installed; not loaded", manifest.Id);
                Failed(pluginDir, manifest, "StoreChanged");
                return null;
            }
            if (BundledVersion(manifest.Id) is { } bundled && AppVersionInfo.Satisfies(bundled, manifest.Version))
            {
                Log.Information("[PluginDiscovery] {PluginId} {Bundled} in NullWave is as new as the store copy {Version}; using it",
                    manifest.Id, bundled, manifest.Version);
                return null;
            }
        }
        else if (!builtIn && PluginTrust.BuiltInIds.Contains(manifest.Id))
        {
            Log.Warning("[PluginDiscovery] {PluginId} uses the id of a built-in plugin; not loaded", manifest.Id);
            lock (_gate) UsesBuiltInName.Add(manifest);
            Failed(pluginDir, manifest, "BuiltInName");
            return null;
        }

        if (seenIds.Contains(manifest.Id))
        {
            Log.Information("[PluginDiscovery] {PluginId} already claimed by an earlier root; skipping {Dir}",
                manifest.Id, pluginDir);
            return null;
        }

        if (!string.IsNullOrWhiteSpace(manifest.MinHostVersion) &&
            !AppVersionInfo.Satisfies(AppVersionInfo.Current, manifest.MinHostVersion))
        {
            Log.Warning("[PluginDiscovery] {PluginId} requires host {Min}, running {Current}; skipping",
                manifest.Id, manifest.MinHostVersion, AppVersionInfo.Current);
            Failed(pluginDir, manifest, "NewerApp", manifest.MinHostVersion);
            return null;
        }

        if (!ContractsInfo.IsCompatible(manifest.ApiVersion))
        {
            Log.Warning("[PluginDiscovery] {PluginId} targets plugin API {Api}, this NullWave offers {Host}; skipping",
                manifest.Id, manifest.ApiVersion, ContractsInfo.ApiVersion);
            Failed(pluginDir, manifest, "Api", manifest.ApiVersion);
            return null;
        }

        // Before any plugin code is loaded: unapproved or modified plugins wait for the user's consent.
        if (isTrusted != null && !isTrusted(manifest, pluginDir))
        {
            Log.Warning("[PluginDiscovery] {PluginId} is new or changed since it was approved; not loaded until approved",
                manifest.Id);
            lock (_gate) NeedsApproval.Add((manifest, pluginDir));
            Failed(pluginDir, manifest, "Approval");
            return null;
        }

        // Store installs never load into this process (D2).
        if (fromStore)
            return await LoadOutOfProcessAsync(manifest, pluginDir, hostFactory, ct, enabledState);

        // Locate DLL
        var entryParts = manifest.EntryPoint.Split(',');
        var pluginTypeName = entryParts[0].Trim();
        var dllName = entryParts[1].Trim();
        var dllPath = Path.Combine(pluginDir, $"{dllName}.dll");
        
        if (!File.Exists(dllPath))
        {
            Log.Warning("[PluginDiscovery] DLL not found for {PluginId}: {Path}", manifest.Id, dllPath);
            Failed(pluginDir, manifest, "FileMissing", $"{dllName}.dll");
            return null;
        }

        var fullDllPath = Path.GetFullPath(dllPath);
        if (!PluginTrust.IsInside(fullDllPath, pluginDir))
        {
            Log.Warning("[PluginDiscovery] DLL path escapes plugin directory for {PluginId}", manifest.Id);
            Failed(pluginDir, manifest, "Manifest", "entryPoint");
            return null;
        }

        // Load assembly in isolated context
        var context = new PluginLoadContext(dllPath);
        lock (_gate) _contexts[manifest.Id] = context;

        IPlugin? plugin = null;
        void AbandonContext()
        {
            lock (_gate)
                if (_contexts.TryGetValue(manifest.Id, out var current) && ReferenceEquals(current, context))
                    _contexts.Remove(manifest.Id);

            try
            {
                context.Unload();
            }
            catch (Exception ex)
            {
                Log.Debug(ex, "[PluginDiscovery] Unload failed for {PluginId}", manifest.Id);
            }
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(_initTimeout);
        Task<bool>? initTask = null;
        Task<IPlugin?>? createTask = null;
        try
        {
            var assembly = context.LoadFromAssemblyPath(fullDllPath);
            var pluginType = assembly.GetType(pluginTypeName);
            if (pluginType == null)
            {
                Log.Warning("[PluginDiscovery] Plugin type {Type} not found in {PluginId}",
                    pluginTypeName, manifest.Id);
                AbandonContext();
                Failed(pluginDir, manifest, "Start", pluginTypeName);
                return null;
            }

            if (!typeof(IPlugin).IsAssignableFrom(pluginType))
            {
                Log.Warning("[PluginDiscovery] Type {Type} does not implement IPlugin in {PluginId}",
                    pluginTypeName, manifest.Id);
                AbandonContext();
                Failed(pluginDir, manifest, "Start", pluginTypeName);
                return null;
            }

            // Off this thread and limited: a constructor that hangs must not hold up the other plugins.
            createTask = Task.Run(() => (IPlugin?)Activator.CreateInstance(pluginType));
            plugin = await createTask.WaitAsync(_initTimeout, ct);
            if (plugin == null)
            {
                Log.Warning("[PluginDiscovery] Failed to instantiate {Type} in {PluginId}",
                    pluginTypeName, manifest.Id);
                AbandonContext();
                Failed(pluginDir, manifest, "Start", pluginTypeName);
                return null;
            }

            // The registry goes by these ids, so a user plugin must not claim another one than it was approved as.
            if (!builtIn && (!string.Equals(plugin.Id, manifest.Id, StringComparison.OrdinalIgnoreCase)
                || (plugin as IProvider)?.Descriptor.Id is { } providerId && !string.Equals(providerId, manifest.Id, StringComparison.OrdinalIgnoreCase)))
            {
                Log.Warning("[PluginDiscovery] {PluginId} reports a different id in code than in plugin.json; not loaded", manifest.Id);
                AbandonContext();
                Failed(pluginDir, manifest, "IdMismatch", plugin.Id);
                return null;
            }

            if (enabledState != null)
                plugin.IsEnabled = enabledState(manifest);

            if (!plugin.IsEnabled)
            {
                plugin.State = PluginState.Disabled;
                Log.Information("[PluginDiscovery] Loaded disabled plugin: {Name} v{Version}",
                    manifest.Name, manifest.Version);
                return (manifest, plugin);
            }

            var pluginHost = hostFactory(manifest);
            // Off this thread: a plugin that blocks before its first await must still hit the timeout.
            initTask = Task.Run(() => plugin.InitializeAsync(pluginHost, timeoutCts.Token));

            var success = await initTask.WaitAsync(_initTimeout, ct);
            if (!success)
            {
                // Kept loaded: "not configured yet" (no key, service down) must still show a row the user can
                // fix, and re-initialize after the fix. Only throws and timeouts unload a plugin.
                if (plugin.State is PluginState.Available or PluginState.Loading)
                    plugin.State = PluginState.Unavailable;
                Log.Information("[PluginDiscovery] Plugin {Name} v{Version} loaded but inactive (state={State})",
                    manifest.Name, manifest.Version, plugin.State);
                return (manifest, plugin);
            }

            Log.Information("[PluginDiscovery] Loaded plugin: {Name} v{Version}",
                manifest.Name, manifest.Version);
            return (manifest, plugin);
        }
        catch (Exception ex) when (ex is TimeoutException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            timeoutCts.Cancel();
            Log.Warning("[PluginDiscovery] Plugin {Name} initialization timed out after {Seconds}s",
                manifest.Name, _initTimeout.TotalSeconds);
            ObserveLateFailure(createTask);
            ObserveLateFailure(initTask);
            AbandonContext();
            Failed(pluginDir, manifest, "TimedOut");
            return null;
        }
        catch (OperationCanceledException)
        {
            ObserveLateFailure(createTask);
            ObserveLateFailure(initTask);
            AbandonContext();
            throw;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[PluginDiscovery] Failed to load {PluginId} from {Dir}", manifest.Id, pluginDir);
            ObserveLateFailure(createTask);
            ObserveLateFailure(initTask);
            AbandonContext();
            Failed(pluginDir, manifest, "Start", ex.Message);
            return null;
        }
    }

    private async Task<(PluginManifest Manifest, IPlugin Plugin)?> LoadOutOfProcessAsync(
        PluginManifest manifest, string pluginDir, Func<PluginManifest, IPluginHost> hostFactory,
        CancellationToken ct, Func<PluginManifest, bool>? enabledState)
    {
        if (OutOfProcessProvider.Create(new StorePlugin(manifest, pluginDir)) is not { } plugin)
        {
            Log.Warning("[PluginDiscovery] {PluginId} came from the store, and plugins of its kind cannot run in their own process; not loaded",
                manifest.Id);
            Failed(pluginDir, manifest, "StoreKind");
            return null;
        }

        if (enabledState != null) plugin.IsEnabled = enabledState(manifest);
        if (!plugin.IsEnabled)
        {
            plugin.State = PluginState.Disabled;
            return (manifest, plugin);
        }

        try
        {
            await plugin.InitializeAsync(hostFactory(manifest), ct).WaitAsync(_initTimeout, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            Log.Warning("[PluginDiscovery] Store plugin {PluginId} did not start: {Message}", manifest.Id, ex.Message);
            if (BundledVersion(manifest.Id) != null)
            {
                await plugin.ShutdownAsync(CancellationToken.None);
                return null;   // the copy in NullWave takes over until the next start
            }
            // Stays listed: the next call starts a new process.
            plugin.State = PluginState.Error;
        }
        return (manifest, plugin);
    }

    private string? BundledVersion(string id) => new PluginStore("", BuiltInRoot).BundledVersion(id);

    private static void ObserveLateFailure(Task? task)
    {
        if (task is { IsFaulted: true })
        {
            _ = task.Exception;
            return;
        }

        if (task is { IsCompleted: false })
        {
            _ = task.ContinueWith(
                completed => _ = completed.Exception,
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted,
                TaskScheduler.Default);
        }
    }

    /// <summary>Checks a plugin manifest and returns the first problem as text (for example a missing id or a ":" in it), or null when it is fine.</summary>
    internal static string? ValidateManifest(PluginManifest manifest)
    {
        if (string.IsNullOrWhiteSpace(manifest.Id))
            return "Id is required";

        if (manifest.Id.Contains(':'))
            return "Id must not contain ':'"; // it separates the parts of a stored key's name
        
        if (string.IsNullOrWhiteSpace(manifest.Name))
            return "Name is required";
        
        if (string.IsNullOrWhiteSpace(manifest.Version))
            return "Version is required";
        
        if (string.IsNullOrWhiteSpace(manifest.EntryPoint))
            return "EntryPoint is required";
        
        var entryParts = manifest.EntryPoint.Split(',');
        if (entryParts.Length != 2 ||
            string.IsNullOrWhiteSpace(entryParts[0]) ||
            string.IsNullOrWhiteSpace(entryParts[1]))
        {
            return "EntryPoint must be 'Namespace.Type, AssemblyName'";
        }
        
        if (manifest.Kinds == null || manifest.Kinds.Length == 0)
            return "At least one Kind is required";

        if (manifest.Permissions == null || manifest.Permissions.ApiKeys == null)
            return "Permissions and apiKeys must not be null";

        if (manifest.Permissions.AllowedDomains == null || manifest.Settings == null ||
            manifest.Settings.Any(field => field?.Options == null))
            return "allowedDomains, settings and options must not be null";

        if (!string.IsNullOrWhiteSpace(manifest.MinHostVersion) &&
            !IsVersionRequirement(manifest.MinHostVersion))
        {
            return "MinHostVersion must be a major.minor.patch version with an optional prerelease suffix";
        }

        return null;
    }

    private static bool IsVersionRequirement(string value)
    {
        var versionParts = value.Split('-', 2);
        if (versionParts.Length == 2 && string.IsNullOrWhiteSpace(versionParts[1]))
            return false;

        var coreVersion = versionParts[0];
        var parts = coreVersion.Split('.');
        return parts.Length == 3 &&
               parts.All(part => int.TryParse(
                   part, NumberStyles.None, CultureInfo.InvariantCulture, out _));
    }

    /// <summary>Loads one folder while the app runs, with the same checks as at start.</summary>
    public async Task<(PluginManifest Manifest, IPlugin Plugin)?> LoadOneAsync(string dir,
        Func<PluginManifest, IPluginHost> hostFactory, Func<PluginManifest, bool>? enabledState,
        Func<PluginManifest, string, bool>? isTrusted)
    {
        Failures.RemoveAll(f => f.Dir == dir);
        NeedsApproval.RemoveAll(n => n.Dir == dir);
        try
        {
            return await LoadPluginFromDirectoryAsync(dir, hostFactory, CancellationToken.None, enabledState,
                new HashSet<string>(), isTrusted);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[PluginDiscovery] Failed to load plugin from {Dir}", dir);
            Failed(dir, null, "Start", ex.Message);
            return null;
        }
    }

    /// <summary>Releases one plugin's code. The memory goes once nothing refers to it.</summary>
    public void Unload(string id)
    {
        if (_contexts.Remove(id, out var context)) context.Unload();
    }

    /// <summary>Unloads every loaded plugin's assembly context; a failure on one is logged and the rest continue.</summary>
    public void UnloadAll()
    {
        foreach (var (pluginId, context) in _contexts.ToArray())
        {
            try
            {
                context.Unload();
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[PluginDiscovery] Failed to unload context for {PluginId}", pluginId);
            }
        }

        _contexts.Clear();
    }
}

internal class PluginLoadContext : AssemblyLoadContext
{
    private readonly AssemblyDependencyResolver _resolver;

    public PluginLoadContext(string pluginPath) : base(isCollectible: true)
    {
        _resolver = new AssemblyDependencyResolver(pluginPath);
    }

    /// <summary>Resolves a plugin's assemblies from its own folder, but never loads its own copy of the Contracts assembly: the app's copy is used.</summary>
    protected override Assembly? Load(AssemblyName assemblyName)
    {
        // Prevent loading Contracts from plugin directory - use host's copy
        if (assemblyName.Name == "NullWave.Plugins.Contracts")
            return null;

        var path = _resolver.ResolveAssemblyToPath(assemblyName);
        if (path != null)
            return LoadFromAssemblyPath(path);

        return null;
    }
}