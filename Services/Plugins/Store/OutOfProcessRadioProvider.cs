using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using Serilog;
using LogLevel = NullWave.Plugins.Contracts.LogLevel;

namespace NullWave.Services.Plugins.Store;

/// <summary>
/// The app side of a store radio plugin: an <see cref="IRadioProvider"/> that forwards to a child process.
/// A dead, silent or misbehaving child is killed and the call throws (callers go through <see cref="ProviderCaller"/>);
/// the next call starts a new one.
/// </summary>
public sealed class OutOfProcessRadioProvider : IRadioProvider
{
    private readonly PluginManifest _manifest;
    private readonly string _dir;
    private readonly TimeSpan _callTimeout;
    private readonly int _maxMessage;
    private readonly Func<Preferences> _prefs;
    private readonly SemaphoreSlim _starting = new(1, 1);
    private IPluginHost? _host;
    private volatile Child? _child;

    private sealed class Child(IChildProcess process, PluginPipe pipe)
    {
        public IChildProcess Process { get; } = process;
        public PluginPipe Pipe { get; } = pipe;
        public ConcurrentDictionary<int, TaskCompletionSource<JsonElement>> Pending { get; } = new();
        public volatile bool Dead;
        public int NextId;
    }

    public OutOfProcessRadioProvider(PluginManifest manifest, string dir, TimeSpan? callTimeout = null,
        int maxMessage = 1024 * 1024, Func<Preferences>? prefs = null)
    {
        _manifest = manifest;
        _dir = dir;
        _callTimeout = callTimeout ?? ProviderCaller.DefaultTimeout;
        _maxMessage = maxMessage;
        _prefs = prefs ?? (() => PreferencesService.Shared.Current);
        Descriptor = new ProviderDescriptor(manifest.Id, ProviderKind.Radio, manifest.Name, PluginId: manifest.Id);
    }

    public ProviderDescriptor Descriptor { get; }
    public string Id => _manifest.Id;
    public string Name => _manifest.Name;
    public string Description => _manifest.Description;
    public PluginState State { get; set; } = PluginState.Unavailable;
    public bool IsEnabled { get; set; } = true;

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

    /// <summary>Asks the child to search stations by text; the answer is cleaned because the child is not trusted.</summary>
    public async Task<List<RadioStationInfo>> SearchStationsAsync(string query, int limit = 50, CancellationToken ct = default) =>
        Clean(await CallAsync<List<RadioStationInfo>>("search", new { text = query, limit }, ct));

    /// <summary>Asks the child for its top stations (cleaned).</summary>
    public async Task<List<RadioStationInfo>> GetTopStationsAsync(int limit = 50, CancellationToken ct = default) =>
        Clean(await CallAsync<List<RadioStationInfo>>("top", new { limit }, ct));

    /// <summary>Asks the child for one station by id (cleaned), or null.</summary>
    public async Task<RadioStationInfo?> GetStationAsync(string stationId, CancellationToken ct = default) =>
        await CallAsync<RadioStationInfo>("station", new { text = stationId }, ct) is { } s ? Clean(s) : null;

    /// <summary>Asks the child for a station's stream address; only http and https addresses are accepted.</summary>
    public async Task<string?> ResolveStreamUrlAsync(string stationId, CancellationToken ct = default) =>
        WebUrl(await CallAsync<string>("resolve", new { text = stationId }, ct));

    // The child is not trusted: a station must not hand the player a local file or another scheme.
    private static string? WebUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? url
            : null;

    private static RadioStationInfo Clean(RadioStationInfo s) =>
        s with { StreamUrl = WebUrl(s.StreamUrl), LogoUrl = WebUrl(s.LogoUrl) };

    private static List<RadioStationInfo> Clean(List<RadioStationInfo>? list) =>
        list?.Where(s => s is { Id: not null, Name: not null }).Select(Clean).ToList() ?? [];

    private async Task<T?> CallAsync<T>(string method, object args, CancellationToken ct) where T : class
    {
        if (!IsEnabled) throw new InvalidOperationException($"Plugin '{Id}' is switched off.");
        var child = await EnsureChildAsync(ct) ?? throw new InvalidOperationException($"Plugin '{Id}' is not running.");
        return (await SendAsync(child, method, args, ct)).Deserialize<T>(PluginPipe.Json);
    }

    private async Task<JsonElement> SendAsync(Child child, string method, object args, CancellationToken ct)
    {
        var id = Interlocked.Increment(ref child.NextId);
        var reply = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        child.Pending[id] = reply;
        try
        {
            if (child.Dead) throw new IOException($"Plugin '{Id}' stopped.");
            await child.Pipe.WriteAsync(new { id, method, args });
            return await reply.Task.WaitAsync(_callTimeout, ct);
        }
        catch (TimeoutException)
        {
            Log.Warning("[PluginProcess] {Id} did not answer {Method} in {Seconds}s; stopping it", Id, method, _callTimeout.TotalSeconds);
            Kill(child);
            throw;
        }
        finally
        {
            child.Pending.TryRemove(id, out _);
        }
    }

    private async Task<Child?> EnsureChildAsync(CancellationToken ct)
    {
        await _starting.WaitAsync(ct);
        try
        {
            if (_child is { Dead: false } running) return running;
            if (_host == null) return null;

            var process = await ChildLauncher.StartAsync(Spec(), ct);
            Tier = process.Tier;
            var child = new Child(process, new PluginPipe(process.Output, process.Input, _maxMessage));
            _child = child;
            _ = process.Error.CopyToAsync(Stream.Null, CancellationToken.None);
            _ = Task.Run(() => ReadLoopAsync(child), CancellationToken.None);

            try
            {
                var settings = new Dictionary<string, string>();
                // shortcut: settings are read when the child starts; a change applies after the plugin is re-enabled.
                foreach (var field in _manifest.Settings.Where(f => f.Kind != PluginSettingKind.Secret))
                    if (_host.GetSetting<string>(field.Key) is { } value)
                        settings[field.Key] = value;
                var result = await SendAsync(child, "init", new
                {
                    settings,
                }, ct);
                State = result.GetProperty("ok").GetBoolean() ? PluginState.Available : PluginState.Unavailable;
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

    /// <summary>How far the plugin process is held back (known once it has started).</summary>
    public ConfinementTier? Tier { get; private set; }

    private LaunchSpec Spec()
    {
        var assembly = typeof(PluginHostProcess).Assembly;
        var self = Environment.ProcessPath;
        var isApp = string.Equals(Path.GetFileNameWithoutExtension(self), assembly.GetName().Name, StringComparison.OrdinalIgnoreCase);
        // Not the app's own executable means a test runner: run the app's DLL with dotnet.
        var args = new List<string>();
        if (!isApp) args.Add(assembly.Location);
        args.Add(PluginHostProcess.Switch);
        args.Add(Path.GetFullPath(_dir).TrimEnd(Path.DirectorySeparatorChar));
        var profile = "NullWave.Plugin." + new string(Id.Where(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_').ToArray());
        return new LaunchSpec(isApp ? self! : Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet", args, Path.GetFullPath(_dir),
            Path.GetFullPath(_dir), profile.Length > 64 ? profile[..64] : profile);
    }

    private async Task ReadLoopAsync(Child child)
    {
        try
        {
            while (await child.Pipe.ReadAsync() is { } message)
            {
                if (message.TryGetProperty("call", out _)) { _ = Task.Run(() => AnswerChildAsync(child, message)); continue; }
                if (message.TryGetProperty("log", out var text))
                {
                    var level = message.TryGetProperty("level", out var l) ? (LogLevel)l.GetInt32() : LogLevel.Info;
                    _host?.Log(level, text.GetString() ?? "");
                    continue;
                }
                if (!child.Pending.TryRemove(message.GetProperty("id").GetInt32(), out var reply)) continue;
                if (message.TryGetProperty("error", out var error))
                    reply.TrySetException(new InvalidOperationException($"Plugin '{Id}': {error.GetString()}"));
                else
                    reply.TrySetResult(message.GetProperty("result"));
            }
        }
        catch (Exception ex)
        {
            // Anything unreadable from the child (too long, not JSON, wrong shape) ends it.
            if (!child.Dead) Log.Warning("[PluginProcess] {Id} sent a bad message ({Message}); stopping it", Id, ex.Message);
        }
        Kill(child);
    }

    /// <summary>A call the plugin made to the app. HTTP goes through the app's plugin client: allowedDomains, proxy and circuit breaker apply.</summary>
    private async Task AnswerChildAsync(Child child, JsonElement message)
    {
        var rid = message.GetProperty("rid").GetInt32();
        try
        {
            if (message.GetProperty("call").GetString() != "http" || _host == null) throw new InvalidOperationException("Not available to store plugins.");
            var result = await ChildCalls.AppSide.HttpAsync(_host.Http, message.GetProperty("args"), CancellationToken.None);
            await child.Pipe.WriteAsync(new { rid, result });
        }
        catch (Exception ex)
        {
            try { await child.Pipe.WriteAsync(new { rid, error = ex.Message }); }
            catch (Exception) { }   // the child is gone or the pipe is closing; Kill handles it
        }
    }

    private void Kill(Child child)
    {
        lock (child)
        {
            if (child.Dead) return;
            child.Dead = true;
        }
        child.Process.Kill();
        foreach (var reply in child.Pending.Values)
            reply.TrySetException(new IOException($"Plugin '{Id}' stopped."));
    }
}
