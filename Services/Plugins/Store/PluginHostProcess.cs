using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using LogLevel = NullWave.Plugins.Contracts.LogLevel;
using ProcessResult = NullWave.Plugins.Contracts.ProcessResult;

namespace NullWave.Services.Plugins.Store;

/// <summary>
/// The hidden `--plugin-host &lt;dir&gt;` mode: loads ONE radio plugin and serves it over stdin/stdout until stdin
/// closes. It opens no window, log file, database or key store. This is crash and memory isolation, not an OS
/// sandbox: the code still runs with the user's rights.
/// </summary>
public static class PluginHostProcess
{
    public const string Switch = "--plugin-host";

    /// <summary>Entry point of the confined plugin process: reads requests from stdin and answers on stdout (plugin console output is redirected to stderr so it can't corrupt the protocol). Returns the exit code.</summary>
    public static async Task<int> RunAsync(string pluginDir)
    {
        var pipe = new PluginPipe(Console.OpenStandardInput(), Console.OpenStandardOutput());
        // A plugin's Console.WriteLine must not end up inside the protocol.
        Console.SetOut(Console.Error);
        IRadioProvider? plugin = null;
        var calls = new ChildCalls(pipe);
        try
        {
            while (await pipe.ReadAsync() is { } request)
            {
                if (request.TryGetProperty("rid", out _)) { calls.Complete(request); continue; }   // an answer to a call the plugin made
                var id = request.GetProperty("id").GetInt32();
                var method = request.GetProperty("method").GetString();
                var args = request.GetProperty("args");
                if (method == "shutdown")
                {
                    if (plugin != null) await plugin.ShutdownAsync();
                    break;
                }
                if (method == "init")
                {
                    // Not awaited: init may itself call out (http), and the answer arrives through this loop.
                    _ = Task.Run(async () =>
                    {
                        try
                        {
                            var host = new ChildHost(pipe, calls, pluginDir, args);
                            var loaded = Load(pluginDir, host.Manifest);
                            var ok = await loaded.InitializeAsync(host);
                            plugin = loaded;
                            await pipe.WriteAsync(new { id, result = new { ok } });
                        }
                        catch (Exception ex) { try { await pipe.WriteAsync(new { id, error = ex.Message }); } catch (IOException) { } }
                    });
                    continue;
                }
                // Not awaited: a slow search must not hold up the next call.
                var current = plugin;
                _ = Task.Run(() => AnswerAsync(pipe, current, id, method, args));
            }
            return 0;
        }
        catch (Exception ex)
        {
            try { await pipe.WriteAsync(new { log = $"Plugin host failed: {ex.Message}", level = LogLevel.Error }); }
            catch (IOException) { }
            return 1;
        }
    }

    private static async Task AnswerAsync(PluginPipe pipe, IRadioProvider? plugin, int id, string? method, JsonElement args)
    {
        try
        {
            if (plugin == null) throw new InvalidOperationException("The plugin is not initialized.");
            string Text() => args.GetProperty("text").GetString() ?? "";
            int Limit() => args.GetProperty("limit").GetInt32();
            object? result = method switch
            {
                "search" => await plugin.SearchStationsAsync(Text(), Limit()),
                "top" => await plugin.GetTopStationsAsync(Limit()),
                "station" => await plugin.GetStationAsync(Text()),
                "resolve" => await plugin.ResolveStreamUrlAsync(Text()),
                _ => throw new InvalidOperationException($"Unknown method {method}."),
            };
            await pipe.WriteAsync(new { id, result });
        }
        catch (Exception ex)
        {
            try { await pipe.WriteAsync(new { id, error = ex.Message }); }
            catch (IOException) { }
        }
    }

    private static IRadioProvider Load(string pluginDir, PluginManifest manifest)
    {
        var parts = manifest.EntryPoint.Split(',');
        var path = Path.GetFullPath(Path.Combine(pluginDir, parts[1].Trim() + ".dll"));
        if (!PluginTrust.IsInside(path, pluginDir))
            throw new InvalidOperationException("The entry point leaves the plugin folder.");
        var type = new PluginLoadContext(path).LoadFromAssemblyPath(path).GetType(parts[0].Trim(), throwOnError: true)!;
        return Activator.CreateInstance(type) as IRadioProvider
               ?? throw new InvalidOperationException("The entry point is not a radio provider.");
    }

    /// <summary>The host inside the child: HTTP made by the app under allowedDomains, logging, and a read-only settings snapshot.</summary>
    private sealed class ChildHost : IPluginHost
    {
        private readonly PluginPipe _pipe;
        private readonly Dictionary<string, string> _settings;

        public ChildHost(PluginPipe pipe, ChildCalls calls, string pluginDir, JsonElement init)
        {
            _pipe = pipe;
            Manifest = PluginTrust.ReadManifest(pluginDir, out var error) ?? throw new InvalidOperationException(error);
            HostVersion = AppVersionInfo.Current;
            _settings = init.GetProperty("settings").Deserialize<Dictionary<string, string>>() ?? [];

            // The app makes the request: allowedDomains, redirects, the proxy setting and the circuit breaker are applied there.
            Http = new HttpClient(new ChildCalls.RpcHttpHandler(calls), disposeHandler: true) { Timeout = TimeSpan.FromSeconds(20) };
        }

        public string HostVersion { get; }
        public PluginManifest Manifest { get; }
        public HttpClient Http { get; }
        public IPlaybackEvents Events => PlaybackEventHub.Shared; // never raised in this process
        public event Action<string>? SettingChanged { add { } remove { } }

        public T? GetSetting<T>(string key) =>
            _settings.TryGetValue(key, out var text)
                ? (T)Convert.ChangeType(text, Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T), CultureInfo.InvariantCulture)
                : default;

        public bool SetSetting<T>(string key, T value) => false;
        /// <summary>Store plugins never get API keys: always null.</summary>
        public string? GetApiKey(string keyName) => null;
        /// <summary>Store plugins can't save keys: does nothing.</summary>
        public void SetApiKey(string keyName, string? value) { }

        /// <summary>Sends the plugin's log line to the app over the pipe.</summary>
        public void Log(LogLevel level, string message, Exception? exception = null) =>
            _ = _pipe.WriteAsync(new { log = exception == null ? message : $"{message}: {exception.Message}", level });

        /// <summary>Store plugins can't show toasts: does nothing.</summary>
        public void ShowToast(string message, string type = "Info", int durationMs = 3000) { }
        /// <summary>Store plugins can't ask the user: always answers no.</summary>
        public Task<bool> ConfirmAsync(string title, string message) => Task.FromResult(false);
        /// <summary>Store plugins can't open web pages: does nothing.</summary>
        public void OpenUrl(string url) { }
        /// <summary>Store plugins can't read the library: always empty.</summary>
        public IReadOnlyList<TrackSnapshot> GetLibraryTracks() => [];

        /// <summary>Not available to store plugins: throws.</summary>
        public Task<string> DownloadToTempAsync(string url, CancellationToken ct = default) =>
            throw new NotSupportedException("Downloads are not available to store plugins.");

        /// <summary>Not available to store plugins: always "Permission denied".</summary>
        public Task<ProcessResult> RunProcessAsync(string executable, string[] args, TimeSpan timeout, CancellationToken ct = default) =>
            Task.FromResult(new ProcessResult(-1, "", "Permission denied", false, false));
    }
}
