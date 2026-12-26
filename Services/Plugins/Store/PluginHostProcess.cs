using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Plugins.Contracts;
using LogLevel = NullWave.Plugins.Contracts.LogLevel;
using ProcessResult = NullWave.Plugins.Contracts.ProcessResult;

namespace NullWave.Services.Plugins.Store;

/// <summary>
/// The hidden `--plugin-host &lt;dir&gt;` mode: loads ONE plugin and serves it over stdin/stdout until stdin
/// closes. It opens no window, log file, database or key store. What the process itself may reach is decided by
/// whoever starts it (see <see cref="ConfinementTier"/>).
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
        IProvider? plugin = null;
        var calls = new ChildCalls(pipe);
        var running = new ConcurrentDictionary<int, CancellationTokenSource>();
        try
        {
            while (await pipe.ReadAsync() is { } request)
            {
                if (request.TryGetProperty("rid", out _)) { await calls.CompleteAsync(request); continue; }   // an answer to a call the plugin made
                if (request.TryGetProperty("cancel", out var canceled))
                {
                    if (running.TryGetValue(canceled.GetInt32(), out var stop)) stop.Cancel();
                    continue;
                }
                var id = request.GetProperty("id").GetInt32();
                var method = request.GetProperty("method").GetString()!;
                var args = request.GetProperty("args");
                if (method == "shutdown")
                {
                    if (plugin != null) await plugin.ShutdownAsync();
                    break;
                }

                // Not awaited: a slow search must not hold up the next call, and a plugin may itself call out (http) and
                // gets that answer through this loop.
                var cancel = new CancellationTokenSource();
                running[id] = cancel;
                _ = Task.Run(async () =>
                {
                    try
                    {
                        object? result;
                        if (method == "init")
                        {
                            var host = new ChildHost(pipe, calls, pluginDir, args);
                            var loaded = Load(pluginDir, host.Manifest);
                            loaded.IsEnabled = true;   // some start switched off; the app starts a process only for a plugin that is on
                            result = new { ok = await loaded.InitializeAsync(host, cancel.Token) };
                            plugin = loaded;
                        }
                        else
                        {
                            result = await AnswerAsync(plugin ?? throw new InvalidOperationException("The plugin is not initialized."), method, args,
                                new Progress(pipe, id), cancel.Token);
                        }
                        await pipe.WriteAsync(new { id, result, info = InfoOf(plugin!) });
                    }
                    catch (Exception ex)
                    {
                        try
                        {
                            await pipe.WriteAsync(plugin == null
                                ? new { id, error = ex.Message, kind = PluginError.KindOf(ex) }
                                : new { id, error = ex.Message, kind = PluginError.KindOf(ex), info = InfoOf(plugin) });
                        }
                        catch (IOException) { }
                    }
                    finally { running.TryRemove(id, out _); }
                });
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

    /// <summary>What the plugin says about itself. It goes with every answer, so the app always shows the current state.</summary>
    private static object InfoOf(IProvider plugin) => new
    {
        state = plugin.State,
        capabilities = (plugin as IMetadataProvider)?.Capabilities ?? MetadataCapabilities.None,
        connected = (plugin as IScrobbleProvider)?.IsConnected ?? false,
        account = (plugin as IScrobbleProvider)?.AccountName,
    };

    private static async Task<object?> AnswerAsync(IProvider plugin, string method, JsonElement args, IProgress<double> progress, CancellationToken ct)
    {
        string Text(string name = "text") => args.GetProperty(name).GetString() ?? "";
        int Limit() => args.GetProperty("limit").GetInt32();
        T Read<T>(string name) => args.GetProperty(name).Deserialize<T>(PluginPipe.Json)!;
        static async Task<bool> Done(Task work) { await work; return true; }

        // The manifest's kinds were checked against the class when it was loaded, and the app calls only those.
        return method switch
        {
            "search" => await ((IRadioProvider)plugin).SearchStationsAsync(Text(), Limit(), ct),
            "top" => await ((IRadioProvider)plugin).GetTopStationsAsync(Limit(), ct),
            "station" => await ((IRadioProvider)plugin).GetStationAsync(Text(), ct),
            "resolve" => await ((IRadioProvider)plugin).ResolveStreamUrlAsync(Text(), ct),
            "match" => await ((IMetadataProvider)plugin).SearchTrackAsync(Text("title"), Text("artist"), ct),
            "track" => await ((IMetadataProvider)plugin).GetTrackInfoAsync(Text("title"), Text("artist"), ct),
            "artist" => await ((IMetadataProvider)plugin).GetArtistInfoAsync(Text("artist"), ct),
            "artists" => await ((IMetadataProvider)plugin).FindArtistsAsync(Text("artist"), Limit(), ct),
            "releases" => await ((IMetadataProvider)plugin).GetReleasesAsync(Text(), Read<DateOnly>("since"), ct),
            "weather" => await ((IWeatherProvider)plugin).GetCurrentWeatherAsync(Read<double>("latitude"), Read<double>("longitude"), ct),
            "connect" => await ((IScrobbleProvider)plugin).BeginConnectAsync(ct),
            "connected" => await ((IScrobbleProvider)plugin).CompleteConnectAsync(Text(), ct),
            "disconnect" => await Done(((IScrobbleProvider)plugin).DisconnectAsync(ct)),
            "scrobble" => await ((IScrobbleProvider)plugin).ScrobbleAsync(Read<TrackInfo>("track"), Read<DateTime>("playedAtUtc"), ct),
            "ping" => await ((IMoodProvider)plugin).PingAsync(ct),
            "models" => await ((IMoodProvider)plugin).ListModelsAsync(ct),
            "pull" => await ((IMoodProvider)plugin).PullModelAsync(Text(), progress, ct),
            "unload" => await Done(((IMoodProvider)plugin).UnloadModelAsync(Text(), ct)),
            "generate" => await ((IMoodProvider)plugin).GenerateAsync(Read<ModelRequest>("request"), ct),
            "lyrics" => await ((ILyricsProvider)plugin).GetLyricsAsync(Read<TrackInfo>("track"), ct),
            "import" => ((IPlaylistImportProvider)plugin).CanImport(Text()) ? await ((IPlaylistImportProvider)plugin).ImportAsync(Text(), ct) : null,
            "recommend" => await ((IDiscoveryProvider)plugin).GetRecommendationsAsync(Read<List<TrackInfo>>("recent"), Limit(), ct),
            _ => throw new InvalidOperationException($"Unknown method {method}."),
        };
    }

    /// <summary>Sends a download's progress to the app, at most one message per percent.</summary>
    private sealed class Progress(PluginPipe pipe, int id) : IProgress<double>
    {
        private int _last = -1;

        public void Report(double value)
        {
            var percent = (int)(Math.Clamp(value, 0, 1) * 100);
            if (Interlocked.Exchange(ref _last, percent) == percent) return;
            pipe.WriteAsync(new { id, progress = percent / 100.0 }).GetAwaiter().GetResult();   // in order, and before the final answer
        }
    }

    private static IProvider Load(string pluginDir, PluginManifest manifest)
    {
        var parts = manifest.EntryPoint.Split(',');
        var path = Path.GetFullPath(Path.Combine(pluginDir, parts[1].Trim() + ".dll"));
        if (!PluginTrust.IsInside(path, pluginDir))
            throw new InvalidOperationException("The entry point leaves the plugin folder.");
        var type = new PluginLoadContext(path).LoadFromAssemblyPath(path).GetType(parts[0].Trim(), throwOnError: true)!;
        var plugin = Activator.CreateInstance(type) as IProvider
                     ?? throw new InvalidOperationException("The entry point is not a provider.");
        var missing = manifest.Kinds.Except(ProviderRegistry.KindsOf(plugin)).ToList();
        return missing.Count == 0 ? plugin
            : throw new InvalidOperationException($"plugin.json names {string.Join(", ", missing)}, but the plugin does not provide it.");
    }

    /// <summary>The host inside the child: HTTP made by the app under allowedDomains, logging, and the plugin's own settings and keys as they were at the start.</summary>
    private sealed class ChildHost : IPluginHost
    {
        private readonly PluginPipe _pipe;
        private readonly ChildCalls _calls;
        private readonly ConcurrentDictionary<string, string> _settings;
        private readonly ConcurrentDictionary<string, string> _keys;

        public ChildHost(PluginPipe pipe, ChildCalls calls, string pluginDir, JsonElement init)
        {
            _pipe = pipe;
            _calls = calls;
            Manifest = PluginTrust.ReadManifest(pluginDir, out var error) ?? throw new InvalidOperationException(error);
            HostVersion = AppVersionInfo.Current;
            _settings = Values("settings");
            _keys = Values("keys");

            // The app makes the request: allowedDomains, redirects, the proxy setting, the time limit and the circuit breaker
            // are applied there. The limit here is a little longer, so the app's own message arrives.
            var limit = PluginHttpHandler.TimeoutFor(Manifest);
            Http = new HttpClient(new ChildCalls.RpcHttpHandler(calls), disposeHandler: true)
            {
                Timeout = limit == Timeout.InfiniteTimeSpan ? limit : limit + TimeSpan.FromSeconds(5),
            };

            ConcurrentDictionary<string, string> Values(string name) =>
                new(init.GetProperty(name).Deserialize<Dictionary<string, string>>() ?? [], StringComparer.OrdinalIgnoreCase);
        }

        public string HostVersion { get; }
        public PluginManifest Manifest { get; }
        public HttpClient Http { get; }
        public IPlaybackEvents Events => PlaybackEventHub.Shared; // never raised in this process
        public event Action<string>? SettingChanged;

        public T? GetSetting<T>(string key) =>
            _settings.TryGetValue(key, out var text)
                ? (T)Convert.ChangeType(text, Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T), CultureInfo.InvariantCulture)
                : default;

        /// <summary>Has the app store one of the plugin's own declared settings; false when it refuses the value.</summary>
        public bool SetSetting<T>(string key, T value)
        {
            var text = Convert.ToString(value, CultureInfo.InvariantCulture);
            if (!Ask("setSetting", key, text)) return false;
            Keep(_settings, key, text);
            SettingChanged?.Invoke(key);
            return true;
        }

        /// <summary>A key the manifest declares. Only NullWave's own plugins may declare any; for every other store plugin this is null.</summary>
        public string? GetApiKey(string keyName) => _keys.GetValueOrDefault(keyName);

        /// <summary>Has the app store or delete a declared key.</summary>
        public void SetApiKey(string keyName, string? value)
        {
            Ask("setKey", keyName, value);
            Keep(_keys, keyName, value);
        }

        // Waits for the app: the plugin must know that its login is saved. The answer comes through the read loop, on another thread.
        private bool Ask(string call, string key, string? value) =>
            _calls.CallAsync(call, new { key, value }, CancellationToken.None).GetAwaiter().GetResult().GetBoolean();

        private static void Keep(ConcurrentDictionary<string, string> values, string key, string? value)
        {
            if (string.IsNullOrEmpty(value)) values.TryRemove(key, out _);
            else values[key] = value;
        }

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
