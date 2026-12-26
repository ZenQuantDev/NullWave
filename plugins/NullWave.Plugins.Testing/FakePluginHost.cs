using NullWave.Plugins.Contracts;

namespace NullWave.Plugins.Testing;

/// <summary>An <see cref="IPluginHost"/> for tests: settings and keys live in memory, logs, toasts and opened links are
/// recorded, HTTP goes to a handler you script, and playback events are raised by hand. No permission or domain rules are
/// applied, so test those against the real host.</summary>
public sealed class FakePluginHost : IPluginHost
{
    private readonly Dictionary<string, object?> _settings = new();
    private readonly Dictionary<string, string?> _keys = new();
    private readonly FakePlaybackEvents _events = new();

    /// <param name="manifest">The plugin's manifest; a bare one is made when null.</param>
    /// <param name="http">Answers every plugin request, e.g. <c>new StubHandler(req =&gt; ...)</c>; unscripted calls get 404.</param>
    public FakePluginHost(PluginManifest? manifest = null, HttpMessageHandler? http = null)
    {
        Manifest = manifest ?? new PluginManifest("test.plugin", "Test plugin", "tester", "1.0.0", "", [], false, PluginAvailability.Installed);
        Http = new HttpClient(http ?? new StubHandler(_ => new HttpResponseMessage(System.Net.HttpStatusCode.NotFound)));
    }

    public string HostVersion { get; set; } = "0.0.0-test";
    public PluginManifest Manifest { get; }
    public HttpClient Http { get; }
    public IPlaybackEvents Events => _events;
    public FakePlaybackEvents Playback => _events;

    public List<(LogLevel Level, string Message, Exception? Error)> Logs { get; } = new();
    public List<(string Message, string Type)> Toasts { get; } = new();
    public List<string> OpenedUrls { get; } = new();
    public List<TrackSnapshot> Library { get; } = new();

    /// <summary>What <see cref="ConfirmAsync"/> answers.</summary>
    public bool ConfirmAnswer { get; set; } = true;

    public event Action<string>? SettingChanged;

    public T? GetSetting<T>(string key) => _settings.TryGetValue(key, out var v) && v is T t ? t : default;

    public bool SetSetting<T>(string key, T value)
    {
        _settings[key] = value;
        SettingChanged?.Invoke(key);
        return true;
    }

    public string? GetApiKey(string keyName) => _keys.GetValueOrDefault(keyName);
    public void SetApiKey(string keyName, string? value) => _keys[keyName] = value;
    public void Log(LogLevel level, string message, Exception? exception = null) => Logs.Add((level, message, exception));
    public void ShowToast(string message, string type = "Info", int durationMs = 3000) => Toasts.Add((message, type));
    public Task<bool> ConfirmAsync(string title, string message) => Task.FromResult(ConfirmAnswer);
    public void OpenUrl(string url) { if (url.StartsWith("http://") || url.StartsWith("https://")) OpenedUrls.Add(url); }
    public IReadOnlyList<TrackSnapshot> GetLibraryTracks() => Library;

    public async Task<string> DownloadToTempAsync(string url, CancellationToken ct = default)
    {
        var path = Path.GetTempFileName();
        await File.WriteAllBytesAsync(path, await Http.GetByteArrayAsync(url, ct), ct);
        return path;
    }

    public Task<ProcessResult> RunProcessAsync(string executable, string[] args, TimeSpan timeout, CancellationToken ct = default)
        => throw new NotSupportedException("The real host refuses RunProcessAsync too.");
}

public sealed class FakePlaybackEvents : IPlaybackEvents
{
    public event Action<TrackInfo>? TrackStarted;
    public event Action<TrackInfo>? TrackFinished;
    public event Action<TrackInfo>? PlaybackPaused;
    public event Action<TrackInfo>? PlaybackResumed;

    public void RaiseStarted(TrackInfo t) => TrackStarted?.Invoke(t);
    public void RaiseFinished(TrackInfo t) => TrackFinished?.Invoke(t);
    public void RaisePaused(TrackInfo t) => PlaybackPaused?.Invoke(t);
    public void RaiseResumed(TrackInfo t) => PlaybackResumed?.Invoke(t);
}

/// <summary>Answers HTTP requests from a function, so a test scripts the server.</summary>
public sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
{
    public List<Uri> Requests { get; } = new();

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        lock (Requests) Requests.Add(request.RequestUri!); // a plugin may ask two servers at once
        return Task.FromResult(answer(request));
    }
}
