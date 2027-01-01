using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;
using Serilog;
using LogLevel = NullWave.Plugins.Contracts.LogLevel;

namespace NullWave.Services.Plugins.Store;

/// <summary>A store plugin's folder and the limits its process works under.</summary>
public sealed record StorePlugin(PluginManifest Manifest, string Dir)
{
    /// <summary>A normal call that takes longer means the process hangs. Model calls have no limit of their own.</summary>
    public TimeSpan CallTimeout { get; init; } = ProviderCaller.DefaultTimeout;
    public int MaxMessage { get; init; } = PluginPipe.DefaultMaxChars;
    /// <summary>A process nobody has asked anything for this long is stopped; the next call starts a new one.</summary>
    public TimeSpan IdleLimit { get; init; } = TimeSpan.FromMinutes(3);
}

/// <summary>
/// The app side of a store plugin: a provider that forwards to a child process (the calls of each kind are in StoreProviders.cs).
/// A dead, silent or misbehaving child is killed and the call throws (callers go through <see cref="ProviderCaller"/>);
/// the next call starts a new one.
/// </summary>
public abstract partial class OutOfProcessProvider : IProvider
{
    private readonly StorePlugin _plugin;
    private readonly PluginManifest _manifest;
    private readonly SemaphoreSlim _starting = new(1, 1);
    private IPluginHost? _host;
    private volatile Child? _child;

    private sealed record Call(TaskCompletionSource<JsonElement> Reply, IProgress<double>? Progress);

    private sealed class Child(IChildProcess process, PluginPipe pipe)
    {
        public IChildProcess Process { get; } = process;
        public PluginPipe Pipe { get; } = pipe;
        public ConcurrentDictionary<int, Call> Pending { get; } = new();
        /// <summary>What the plugin asked the app for and has not got yet.</summary>
        public ConcurrentDictionary<int, CancellationTokenSource> Asked { get; } = new();
        public volatile bool Dead;
        public int NextId;
        public long LastUsed = Environment.TickCount64;
    }

    private protected OutOfProcessProvider(StorePlugin plugin)
    {
        _plugin = plugin;
        _manifest = plugin.Manifest;
        Descriptor = new ProviderDescriptor(_manifest.Id, _manifest.Kinds[0], _manifest.Name, PluginId: _manifest.Id);
    }

    public ProviderDescriptor Descriptor { get; }
    public string Id => _manifest.Id;
    public string Name => _manifest.Name;
    public string Description => _manifest.Description;
    public PluginState State { get; set; } = PluginState.Unavailable;
    public bool IsEnabled { get; set; } = true;

    private static readonly AsyncLocal<bool> Saving = new();
    /// <summary>True while a value the plugin itself wrote is being stored: its process has it already and must not be restarted for it.</summary>
    public static bool IsSavingOwnSetting => Saving.Value;

    /// <summary>How far the plugin process is held back (known once it has started).</summary>
    public ConfinementTier? Tier { get; private set; }

    /// <summary>True while a process for this plugin is running.</summary>
    internal bool IsRunning => _child is { Dead: false };

    /// <summary>Starts the plugin's child process (killing any older one) and reports whether it came up. Disabled plugins stay stopped.</summary>
    public async Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default)
    {
        _host = host;
        if (!IsEnabled)
        {
            await ShutdownAsync(ct);
            State = PluginState.Disabled;
            return false;
        }
        if (_child is { } old) Kill(old);
        await EnsureChildAsync(ct);
        return State == PluginState.Available;
    }

    /// <summary>Asks the child to shut down, waits up to 2 seconds, then kills it if it is still running.</summary>
    public async Task ShutdownAsync(CancellationToken ct = default)
    {
        State = PluginState.Unavailable;
        if (_child is not { Dead: false } child) return;
        _child = null;
        await StopAsync(child, ct);
    }

    private async Task StopAsync(Child child, CancellationToken ct)
    {
        try
        {
            await child.Pipe.WriteAsync(new { id = 0, method = "shutdown", args = new { } });
            await child.Process.WaitForExitAsync(ct).WaitAsync(TimeSpan.FromSeconds(2), ct);
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or OperationCanceledException or InvalidOperationException)
        {
            Log.Debug(ex, "[PluginProcess] {Id} did not stop cleanly", Id);
        }
        Kill(child);
    }

    private async Task<T?> CallAsync<T>(string method, object args, CancellationToken ct) where T : class =>
        (await SendAsync(method, args, ct)).Deserialize<T>(PluginPipe.Json);

    private async Task<JsonElement> SendAsync(string method, object args, CancellationToken ct, TimeSpan? timeout = null, IProgress<double>? progress = null)
    {
        if (!IsEnabled) throw new InvalidOperationException($"Plugin '{Id}' is switched off.");
        var child = await EnsureChildAsync(ct) ?? throw new InvalidOperationException($"Plugin '{Id}' is not running.");
        return await SendAsync(child, method, args, timeout ?? _plugin.CallTimeout, progress, ct);
    }

    private async Task<JsonElement> SendAsync(Child child, string method, object args, TimeSpan timeout, IProgress<double>? progress, CancellationToken ct)
    {
        var id = Interlocked.Increment(ref child.NextId);
        var call = new Call(new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously), progress);
        child.Pending[id] = call;
        try
        {
            if (child.Dead) throw new IOException($"Plugin '{Id}' stopped.");
            await child.Pipe.WriteAsync(new { id, method, args });
            var result = await call.Reply.Task.WaitAsync(timeout, ct);
            child.LastUsed = Environment.TickCount64;
            return result;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested && !call.Reply.Task.IsCompleted)
        {
            _ = CancelAsync(child, id, method, call);
            throw;
        }
        catch (Exception ex)
        {
            child.Pending.TryRemove(id, out _);
            if (ex is not TimeoutException) throw;
            Log.Warning("[PluginProcess] {Id} did not answer {Method} in {Seconds}s; stopping it", Id, method, timeout.TotalSeconds);
            Kill(child);
            throw;
        }
    }

    /// <summary>Tells the child to stop working on a call. One that does not even answer that is hung, and is ended.</summary>
    private async Task CancelAsync(Child child, int id, string method, Call call)
    {
        try
        {
            await child.Pipe.WriteAsync(new { cancel = id });
            await call.Reply.Task.WaitAsync(_plugin.CallTimeout);
        }
        catch (TimeoutException)
        {
            Log.Warning("[PluginProcess] {Id} did not stop {Method}; stopping the plugin", Id, method);
            Kill(child);
        }
        catch (Exception ex) { Log.Debug("[PluginProcess] {Id} ended {Method}: {Message}", Id, method, ex.Message); }
        finally { child.Pending.TryRemove(id, out _); }
    }

    private async Task<Child?> EnsureChildAsync(CancellationToken ct)
    {
        await _starting.WaitAsync(ct);
        try
        {
            if (_child is { Dead: false } running)
            {
                running.LastUsed = Environment.TickCount64;
                return running;
            }
            if (_host is not { } host) return null;

            var process = await ChildLauncher.StartAsync(Spec(), ct);
            Tier = process.Tier;
            var child = new Child(process, new PluginPipe(process.Output, process.Input, _plugin.MaxMessage));
            _child = child;
            _ = process.Error.CopyToAsync(Stream.Null, CancellationToken.None);
            _ = Task.Run(() => ReadLoopAsync(child), CancellationToken.None);

            try
            {
                var result = await SendAsync(child, "init", new { settings = SettingsFor(host), keys = KeysFor(host) }, _plugin.CallTimeout, null, ct);
                // The same rule as for plugins inside the app: "not ready" is not "available", whatever the plugin says about itself.
                if (result.GetProperty("ok").GetBoolean()) State = PluginState.Available;
                else if (State is PluginState.Available or PluginState.Loading) State = PluginState.Unavailable;
                _ = StopWhenIdleAsync(child);
                return child;
            }
            catch
            {
                Kill(child);
                if (!ct.IsCancellationRequested) State = PluginState.Error; // a cancelled start is not a failure
                throw;
            }
        }
        finally
        {
            _starting.Release();
        }
    }

    // Read when the child starts. The Settings row starts the plugin again when the user changes one of them.
    private Dictionary<string, string> SettingsFor(IPluginHost host) =>
        _manifest.Settings.DistinctBy(f => f.Key).Select(f => (f.Key, Value: host.GetSetting<string>(f.Key))).Where(s => s.Value != null)
            .ToDictionary(s => s.Key, s => s.Value!);

    // Only names the manifest declares, and the store lets only NullWave's own plugins declare any.
    private Dictionary<string, string> KeysFor(IPluginHost host) =>
        !_manifest.Permissions.AccessApiKeys ? []
            : _manifest.Permissions.ApiKeys.Distinct().Select(name => (Name: name, Value: host.GetApiKey(name))).Where(k => k.Value != null)
                .ToDictionary(k => k.Name, k => k.Value!);

    /// <summary>Every plugin process costs memory, so one that has nothing to do is let go. The plugin still counts as available.</summary>
    private async Task StopWhenIdleAsync(Child child)
    {
        bool IsBusy() => !child.Pending.IsEmpty || Environment.TickCount64 - child.LastUsed < _plugin.IdleLimit.TotalMilliseconds;
        while (!child.Dead)
        {
            await Task.Delay(_plugin.IdleLimit / 3);
            if (child.Dead || IsBusy()) continue;
            await _starting.WaitAsync();   // no call can pick this child up meanwhile
            try
            {
                if (child.Dead || IsBusy()) continue;
                Log.Debug("[PluginProcess] {Id} has nothing to do; its process ends until the next call", Id);
                await StopAsync(child, CancellationToken.None);
            }
            finally { _starting.Release(); }
        }
    }

    private LaunchSpec Spec()
    {
        var assembly = typeof(PluginHostProcess).Assembly;
        var self = Environment.ProcessPath;
        var isApp = string.Equals(Path.GetFileNameWithoutExtension(self), assembly.GetName().Name, StringComparison.OrdinalIgnoreCase);
        // Not the app's own executable means a test runner: run the app's DLL with dotnet.
        var args = new List<string>();
        if (!isApp) args.Add(assembly.Location);
        var dir = Path.GetFullPath(_plugin.Dir);
        args.Add(PluginHostProcess.Switch);
        args.Add(dir.TrimEnd(Path.DirectorySeparatorChar));
        var profile = "NullWave.Plugin." + new string(Id.Where(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_').ToArray());
        return new LaunchSpec(isApp ? self! : Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet", args, dir,
            dir, profile.Length > 64 ? profile[..64] : profile, PluginHost.EnvironmentFor(Id));
    }

    private async Task ReadLoopAsync(Child child)
    {
        try
        {
            while (await child.Pipe.ReadAsync() is { } message)
            {
                if (message.TryGetProperty("call", out _)) { StartAnswer(child, message); continue; }
                if (message.TryGetProperty("stop", out var stop))
                {
                    if (child.Asked.TryRemove(stop.GetInt32(), out var asked)) asked.Cancel();
                    continue;
                }
                if (message.TryGetProperty("log", out var text))
                {
                    var level = message.TryGetProperty("level", out var l) ? (LogLevel)l.GetInt32() : LogLevel.Info;
                    _host?.Log(level, text.GetString() ?? "");
                    continue;
                }
                var id = message.GetProperty("id").GetInt32();
                if (message.TryGetProperty("progress", out var progress))
                {
                    if (child.Pending.TryGetValue(id, out var running)) running.Progress?.Report(progress.GetDouble());
                    continue;
                }
                if (message.TryGetProperty("info", out var info)) Apply(child, info);
                if (!child.Pending.TryRemove(id, out var call)) continue;
                if (message.TryGetProperty("error", out _)) call.Reply.TrySetException(PluginError.From(message, $"Plugin '{Id}': "));
                else call.Reply.TrySetResult(message.GetProperty("result"));
            }
        }
        catch (Exception ex)
        {
            // Anything unreadable from the child (too long, not JSON, wrong shape) ends it.
            if (!child.Dead) Log.Warning("[PluginProcess] {Id} sent a bad message ({Message}); stopping it", Id, ex.Message);
        }
        Kill(child);
    }

    /// <summary>Takes over what the plugin says about itself; it comes with every answer.</summary>
    private void Apply(Child child, JsonElement info)
    {
        if (!IsEnabled || !ReferenceEquals(_child, child)) return;
        if ((PluginState)info.GetProperty("state").GetInt32() is var state && Enum.IsDefined(state)) State = state;
        Capabilities = (MetadataCapabilities)info.GetProperty("capabilities").GetInt32();
        IsConnected = info.GetProperty("connected").GetBoolean();
        AccountName = info.GetProperty("account").GetString();
    }

    private void StartAnswer(Child child, JsonElement message)
    {
        // Known before the next message is read: a "stop" may follow at once.
        var rid = message.GetProperty("rid").GetInt32();
        var asked = new CancellationTokenSource();
        child.Asked[rid] = asked;
        if (child.Dead) asked.Cancel();
        _ = Task.Run(() => AnswerChildAsync(child, rid, message, asked.Token), CancellationToken.None);
    }

    /// <summary>A call the plugin made to the app. HTTP goes through the app's plugin client: allowedDomains, proxy and circuit breaker apply.</summary>
    private async Task AnswerChildAsync(Child child, int rid, JsonElement message, CancellationToken ct)
    {
        try
        {
            var host = _host ?? throw new InvalidOperationException("The plugin is not running.");
            var args = message.GetProperty("args");
            switch (message.GetProperty("call").GetString())
            {
                case "http":
                    await ChildCalls.AppSide.HttpAsync(host.Http, child.Pipe, rid, args, ct);
                    break;
                case "setSetting":
                    await child.Pipe.WriteAsync(new { rid, result = Save(host, args.GetProperty("key").GetString()!, args.GetProperty("value").GetString()) });
                    break;
                case "setKey":
                    host.SetApiKey(args.GetProperty("key").GetString()!, args.GetProperty("value").GetString()); // the host checks the declared names
                    await child.Pipe.WriteAsync(new { rid, result = true });
                    break;
                default:
                    throw new InvalidOperationException("Not available to store plugins.");
            }
        }
        catch (Exception ex)
        {
            try { await child.Pipe.WriteAsync(new { rid, error = ex.Message, kind = PluginError.KindOf(ex) }); }
            catch (Exception) { }   // the child is gone or the pipe is closing; Kill handles it
        }
        finally { child.Asked.TryRemove(rid, out _); }
    }

    /// <summary>Stores a setting the plugin declared. The address of the user's own server is not for the plugin to set: with it, it could let itself onto any host.</summary>
    private bool Save(IPluginHost host, string key, string? value)
    {
        if (!_manifest.Settings.Any(f => f.Key == key && !f.AllowsHost)) return false;
        Saving.Value = true;
        try { return host.SetSetting(key, value); }
        finally { Saving.Value = false; }
    }

    private void Kill(Child child)
    {
        lock (child)
        {
            if (child.Dead) return;
            child.Dead = true;
        }
        child.Process.Kill();
        foreach (var call in child.Pending.Values)
            call.Reply.TrySetException(new IOException($"Plugin '{Id}' stopped."));
        foreach (var asked in child.Asked.Values) asked.Cancel();
    }
}
