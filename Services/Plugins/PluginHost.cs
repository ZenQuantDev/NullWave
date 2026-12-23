using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Threading;
using NullWave.Helpers;
using NullWave.Plugins.Contracts;
using NullWave.Services.Security;

namespace NullWave.Services.Plugins;

/// <summary>What a plugin can reach in NullWave. One per plugin (see <see cref="PluginHostFactory"/>).</summary>
public class PluginHost : IPluginHost
{
    private const long MaxDownloadBytes = 100L * 1024 * 1024;

    private readonly PreferencesService _prefs;
    private readonly KeyStoreService _keyStore;
    private readonly PluginManifest _manifest;
    private readonly LibraryService? _library;
    private readonly Lazy<HttpClient> _http;

    public string HostVersion => AppVersionInfo.Current;
    public PluginManifest Manifest => _manifest;
    public HttpClient Http => _http.Value;
    public IPlaybackEvents Events => PlaybackEventHub.Shared;
    public event Action<string>? SettingChanged;

    public PluginHost(PreferencesService prefs, KeyStoreService keyStore, PluginManifest manifest,
        LibraryService? library = null, HttpMessageHandler? httpInner = null)
    {
        _prefs = prefs;
        _keyStore = keyStore;
        _manifest = manifest;
        _library = library;
        _builtIn = PluginTrust.BuiltInIds.Contains(manifest.Id);
        _http = new Lazy<HttpClient>(() => PluginHttpHandler.CreateClient(manifest, HostVersion, httpInner, OwnServers));
    }

    /// <summary>The servers of the user this plugin may contact: what they typed into its "allowsHost" settings.</summary>
    private IEnumerable<string> OwnServers() =>
        _manifest.Settings.Where(f => f.AllowsHost && f.Kind != PluginSettingKind.Secret).Select(f => GetSettingText(f.Key))
            .Concat(EnvironmentFor(_manifest.Id).Values).Select(PluginHttpHandler.HostOf).OfType<string>();

    /// <summary>Environment variables a plugin is known to read. A plugin process gets no others from the user's environment.</summary>
    internal static IReadOnlyDictionary<string, string> EnvironmentFor(string id) =>
        string.Equals(id, "ollama", StringComparison.OrdinalIgnoreCase) && Environment.GetEnvironmentVariable("OLLAMA_HOST") is { Length: > 0 } address
            ? new Dictionary<string, string> { ["OLLAMA_HOST"] = address }
            : new Dictionary<string, string>();

    // --- Settings ---

    private PluginSettingField? Field(string key) =>
        _manifest.Settings.FirstOrDefault(f => string.Equals(f.Key, key, StringComparison.OrdinalIgnoreCase));

    private string SecretName(string key) => $"Plugin:{_manifest.Id}:{key}";

    /// <summary>The stored text of a setting, or its declared default.</summary>
    private string? GetSettingText(string key)
    {
        var field = Field(key);
        string? stored;
        if (field?.Kind == PluginSettingKind.Secret)
            stored = _keyStore.GetKey(SecretName(key));
        else
        {
            stored = _prefs.Read(p =>
            {
                var config = p.PluginConfigs.FirstOrDefault(c =>
                    string.Equals(c.Name, _manifest.Id, StringComparison.OrdinalIgnoreCase));
                return config != null && config.Settings.TryGetValue(key, out var value) ? value : null;
            });
        }
        return stored ?? field?.Default;
    }

    public T? GetSetting<T>(string key)
    {
        var text = GetSettingText(key);
        if (text == null) return default;
        var target = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
        try
        {
            return (T)Convert.ChangeType(text, target, CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
        {
            Serilog.Log.Warning("[PluginHost] Plugin {PluginId} setting {Key} is not a {Type}", _manifest.Id, key, target.Name);
            return default;
        }
    }

    public bool SetSetting<T>(string key, T value)
    {
        var field = Field(key);
        var text = Convert.ToString(value, CultureInfo.InvariantCulture);
        if (field != null && !PluginSettingRules.TryNormalize(field, text, out text))
        {
            Serilog.Log.Warning("[PluginHost] Plugin {PluginId} setting {Key} refused a value that does not fit its declaration",
                _manifest.Id, key);
            return false;
        }

        if (field?.Kind == PluginSettingKind.Secret)
        {
            if (string.IsNullOrEmpty(text)) _keyStore.DeleteKey(SecretName(key));
            else _keyStore.SaveKey(SecretName(key), text);
        }
        else
        {
            _prefs.Update(p =>
            {
                var settings = PluginEnabledState.ConfigFor(p, _manifest.Id, _manifest.EnabledByDefault).Settings;
                if (text == null) settings.Remove(key);
                else settings[key] = text;
            });
        }

        SettingChanged?.Invoke(key);
        return true;
    }

    private readonly bool _builtIn;

    // Only a built-in plugin reaches the app's named keys. A user plugin gets its own space, whatever name it declares,
    // so it cannot read another plugin's token or the pairing key.
    private string KeyName(string keyName) => _builtIn ? keyName : $"Plugin:{_manifest.Id}:api:{keyName}";

    private bool MayUseKey(string keyName, string action)
    {
        if (_manifest.Permissions.AccessApiKeys &&
            _manifest.Permissions.ApiKeys?.Contains(keyName, StringComparer.OrdinalIgnoreCase) == true)
            return true;

        Serilog.Log.Warning("[PluginHost] Plugin {PluginId} tried to {Action} undeclared API key {Key}",
            _manifest.Id, action, keyName);
        return false;
    }

    /// <summary>Returns the plugin's stored key if its manifest allows keys. Built-in plugins may fall back to an environment variable. Every read is logged.</summary>
    public string? GetApiKey(string keyName)
    {
        if (!MayUseKey(keyName, "read")) return null;

        var key = _keyStore.GetKey(KeyName(keyName)) ?? (_builtIn ? EnvironmentFallback(keyName) : null);
        // Built-in plugins read their own keys at every start; a third-party one doing it stays in the log.
        Serilog.Log.Write(_builtIn ? Serilog.Events.LogEventLevel.Debug : Serilog.Events.LogEventLevel.Information,
            "[PluginHost] Plugin {PluginId} accessed API key {Key}", _manifest.Id, keyName);
        return key;
    }

    // The environment variables README.md documents for keys that now live in bundled plugins.
    private static string? EnvironmentFallback(string keyName) => keyName switch
    {
        "LastFm" => Environment.GetEnvironmentVariable("NULLWAVE_LASTFM_KEY"),
        "LastFm:Secret" => Environment.GetEnvironmentVariable("NULLWAVE_LASTFM_SECRET"),
        "OpenWeather" => Environment.GetEnvironmentVariable("NULLWAVE_OPENWEATHER_KEY"),
        _ => null
    };

    /// <summary>Saves the plugin's key, or deletes it when the value is empty. Needs the key permission; the action is logged.</summary>
    public void SetApiKey(string keyName, string? value)
    {
        if (!MayUseKey(keyName, "write")) return;

        if (string.IsNullOrEmpty(value)) _keyStore.DeleteKey(KeyName(keyName));
        else _keyStore.SaveKey(KeyName(keyName), value);
        Serilog.Log.Information("[PluginHost] Plugin {PluginId} {Action} API key {Key}",
            _manifest.Id, string.IsNullOrEmpty(value) ? "deleted" : "stored", keyName);
    }

    /// <summary>Writes a plugin log line to the app log, prefixed with the plugin id.</summary>
    public void Log(LogLevel level, string message, Exception? exception = null)
    {
        var prefix = $"[{_manifest.Id}]";
        switch (level)
        {
            case LogLevel.Debug:
                Serilog.Log.Debug(exception, "{Prefix} {Message}", prefix, message);
                break;
            case LogLevel.Info:
                Serilog.Log.Information(exception, "{Prefix} {Message}", prefix, message);
                break;
            case LogLevel.Warning:
                Serilog.Log.Warning(exception, "{Prefix} {Message}", prefix, message);
                break;
            case LogLevel.Error:
                Serilog.Log.Error(exception, "{Prefix} {Message}", prefix, message);
                break;
        }
    }

    /// <summary>Shows a toast for the plugin. Plugin code runs on pool threads, so the toast is posted to the UI thread.</summary>
    public void ShowToast(string message, string type = "Info", int durationMs = 3000)
    {
        var toastType = type.ToLowerInvariant() switch
        {
            "success" => Models.ToastType.Success,
            "warning" => Models.ToastType.Warning,
            "error" => Models.ToastType.Error,
            _ => Models.ToastType.Info
        };

        void Show() => ToastService.Instance.Show(message, toastType, durationMs, scope: _manifest.Id);
        // Plugin code runs on pool threads; the toast list belongs to the window thread.
        if (Application.Current == null || Dispatcher.UIThread.CheckAccess()) Show();
        else Dispatcher.UIThread.Post(Show);
    }

    /// <summary>Asks the user to confirm. The plugin name leads the title so it can't pose as NullWave. With no window it refuses instead of approving.</summary>
    public async Task<bool> ConfirmAsync(string title, string message)
    {
        // No window (headless, tests, shutdown): refuse rather than auto-approve.
        if (DialogService.Instance.MainWindow == null) return false;
        // The plugin name leads the title, so a plugin cannot pass its question off as NullWave's own.
        var heading = $"{_manifest.Name}: {title}";
        var approved = await DialogService.Instance.ShowDialogAsync<bool>(() => new Views.ConfirmDialog(heading, message));
        Serilog.Log.Information("[PluginHost] Plugin {PluginId} confirmation {Result}", _manifest.Id, approved ? "approved" : "declined");
        return approved;
    }

    /// <summary>Opens a web address in the default browser.</summary>
    public void OpenUrl(string url) => ShellHelper.OpenUrl(url);

    /// <summary>Returns a read-only copy of the library, but only for plugins with the readLibrary permission; others get an empty list and a warning in the log.</summary>
    public IReadOnlyList<TrackSnapshot> GetLibraryTracks()
    {
        if (!_manifest.Permissions.ReadLibrary || _library == null)
        {
            Serilog.Log.Warning("[PluginHost] Plugin {PluginId} asked for the library without the readLibrary permission", _manifest.Id);
            return Array.Empty<TrackSnapshot>();
        }

        return _library.GetAll()
            .Select(t => new TrackSnapshot(t.Id, t.Title, t.Artist, t.Album,
                t.Duration > TimeSpan.Zero ? t.Duration : null, t.FilePath, t.Url, t.Tags.ToArray()))
            .ToList();
    }

    /// <summary>Downloads a file to a temp file and returns its path. Stops at the size limit (counted while streaming, since the length header can lie) and deletes the partial file on any failure.</summary>
    public async Task<string> DownloadToTempAsync(string url, CancellationToken ct = default)
    {
        using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > MaxDownloadBytes)
            throw new HttpRequestException($"The file is larger than {MaxDownloadBytes / (1024 * 1024)} MB.");

        var path = Path.Combine(Path.GetTempPath(), $"nullwave-{_manifest.Id}-{Guid.NewGuid():N}.tmp");
        try
        {
            await using var source = await response.Content.ReadAsStreamAsync(ct);
            await using var target = File.Create(path);
            var buffer = new byte[81920];
            long total = 0;
            int read;
            while ((read = await source.ReadAsync(buffer, ct)) > 0)
            {
                // The length header can be missing or wrong: count what actually arrives.
                if ((total += read) > MaxDownloadBytes)
                    throw new HttpRequestException($"The file is larger than {MaxDownloadBytes / (1024 * 1024)} MB.");
                await target.WriteAsync(buffer.AsMemory(0, read), ct);
            }
            return path;
        }
        catch
        {
            File.Delete(path);
            throw;
        }
    }

    /// <summary>Not available yet: always refuses with "Permission denied" until the plugin sandbox exists.</summary>
    public Task<NullWave.Plugins.Contracts.ProcessResult> RunProcessAsync(string executable, string[] args, TimeSpan timeout, CancellationToken ct = default)
    {
        // shortcut: no process sandbox yet, so nothing runs even with the permission; revisit with the v0.7 sandbox.
        Serilog.Log.Warning("[PluginHost] Plugin {PluginId} tried to run a process; plugins cannot run processes yet", _manifest.Id);
        return Task.FromResult(new NullWave.Plugins.Contracts.ProcessResult(-1, "", "Permission denied", false, false));
    }
}
