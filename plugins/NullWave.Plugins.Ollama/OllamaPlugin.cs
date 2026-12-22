using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;

namespace NullWave.Plugins.Ollama;

/// <summary>
/// Runs NullWave's AI prompts on a local Ollama daemon (OLLAMA_HOST, default 127.0.0.1:11434).
/// It talks only to that user-chosen local address, so it keeps its own HttpClient instead of host.Http.
/// </summary>
public sealed class OllamaPlugin : IMoodProvider
{
    private static readonly HttpClient Quick = new() { Timeout = TimeSpan.FromSeconds(5) };
    private static readonly HttpClient Long = new() { Timeout = Timeout.InfiniteTimeSpan };
    private IPluginHost? _host;
    // Read on every call: a probe right after the address setting changes must already use the new address.
    private string Url => _host == null ? OllamaEndpoint.Default : ResolveAddress(_host);

    public string Id => "ollama";
    public string Name => "Ollama Local AI";
    public string Description => "On-device AI for smart shuffle and mood playlist ranking";
    public PluginState State { get; set; } = PluginState.Unavailable;
    public bool IsEnabled { get; set; } = true;

    public ProviderDescriptor Descriptor { get; } = new("ollama", ProviderKind.Mood, "Ollama Local AI", PluginId: "ollama");

    public async Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default)
    {
        _host = host;
        if (!IsEnabled)
        {
            State = PluginState.Disabled;
            return false;
        }

        var up = await PingAtStartAsync(ct);
        State = up ? PluginState.Available : PluginState.Unavailable;
        if (!up) host.Log(LogLevel.Info, $"Ollama is not running at {Url}; AI features stay off until it is");
        return up;
    }

    // A running local server answers in milliseconds, but Windows takes 2 s to report a refused connection,
    // and plugin start-up waits for the slowest plugin.
    private async Task<bool> PingAtStartAsync(CancellationToken ct)
    {
        if (!Uri.TryCreate(Url, UriKind.Absolute, out var uri) || !uri.IsLoopback) return await PingAsync(ct);

        using var quick = CancellationTokenSource.CreateLinkedTokenSource(ct);
        quick.CancelAfter(TimeSpan.FromMilliseconds(500));
        try { return await PingAsync(quick.Token); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return false; }
    }

    // The address set in Settings wins; then OLLAMA_HOST; then the default local address.
    private static string ResolveAddress(IPluginHost host) => OllamaEndpoint.Normalize(GivenAddress(host));

    private static string? GivenAddress(IPluginHost? host) =>
        host?.GetSetting<string>("address") ?? Environment.GetEnvironmentVariable("OLLAMA_HOST");

    private bool IsAddressGiven => !string.IsNullOrWhiteSpace(GivenAddress(_host));

    public Task ShutdownAsync(CancellationToken ct = default)
    {
        State = PluginState.Unavailable;
        return Task.CompletedTask;
    }

    public async Task<bool> PingAsync(CancellationToken ct = default)
    {
        // Not installed and no address given: answer at once instead of waiting for a refused connection.
        // A given address is always tried: Ollama in Docker or WSL answers at the default one without being installed here.
        if (!IsAddressGiven && !IsInstalled())
            return false;

        try
        {
            using var response = await Quick.GetAsync($"{Url}/", ct);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Net.Sockets.SocketException or TaskCanceledException
                                       && !ct.IsCancellationRequested)
        {
            return false;
        }
    }

    public async Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken ct = default)
    {
        try
        {
            using var response = await Quick.GetAsync($"{Url}/api/tags", ct);
            if (!response.IsSuccessStatusCode) return Array.Empty<string>();
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            return ParseModels(doc.RootElement);
        }
        catch (HttpRequestException) { return Array.Empty<string>(); }
    }

    public async Task<bool> PullModelAsync(string model, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{Url}/api/pull")
        {
            Content = JsonContent.Create(new { name = model, stream = true })
        };
        using var response = await Long.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode) return false;

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream);
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;
            if (root.TryGetProperty("error", out var error))
            {
                _host?.Log(LogLevel.Warning, $"Model download failed: {error.GetString()}");
                return false;
            }
            if (root.TryGetProperty("total", out var t) && root.TryGetProperty("completed", out var c) && t.GetInt64() > 0)
                progress?.Report((double)c.GetInt64() / t.GetInt64());
        }
        progress?.Report(1.0);
        return true;
    }

    public async Task UnloadModelAsync(string model, CancellationToken ct = default)
    {
        using var response = await Quick.PostAsJsonAsync($"{Url}/api/generate", new { model, prompt = "", keep_alive = 0 }, ct);
        if (response.IsSuccessStatusCode) _host?.Log(LogLevel.Info, $"Evicted '{model}'");
    }

    public async Task<string?> GenerateAsync(ModelRequest request, CancellationToken ct = default)
    {
        try
        {
            using var response = await Long.PostAsJsonAsync($"{Url}/api/generate", BuildBody(request), ct);
            if (!response.IsSuccessStatusCode) return null;
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            return doc.RootElement.TryGetProperty("response", out var text) ? text.GetString() : null;
        }
        catch (HttpRequestException ex)
        {
            _host?.Log(LogLevel.Debug, $"Generate failed: {ex.Message}");
            return null;
        }
    }

    internal static Dictionary<string, object> BuildBody(ModelRequest r)
    {
        var body = new Dictionary<string, object>
        {
            ["model"] = r.Model,
            ["prompt"] = r.Prompt,
            ["stream"] = false,
            ["think"] = false, // newer models think first and would use up MaxTokens before the answer; others ignore it
            ["keep_alive"] = r.KeepAlive,
            ["options"] = new Dictionary<string, object>
            {
                ["temperature"] = r.Temperature,
                ["top_p"] = r.TopP,
                ["num_predict"] = r.MaxTokens,
                ["num_ctx"] = r.ContextSize
            }
        };
        if (r.Json) body["format"] = "json";
        return body;
    }

    internal static IReadOnlyList<string> ParseModels(JsonElement root) =>
        root.TryGetProperty("models", out var models) && models.ValueKind == JsonValueKind.Array
            ? models.EnumerateArray()
                .Select(m => m.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "")
                .Where(n => n.Length > 0)
                .ToList()
            : Array.Empty<string>();

    private static bool IsInstalled()
    {
        var exe = OperatingSystem.IsWindows() ? "ollama.exe" : "ollama";
        var path = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrWhiteSpace(path) &&
            path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Any(dir => File.Exists(Path.Combine(dir.Trim('"'), exe))))
            return true;

        if (OperatingSystem.IsWindows())
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return !string.IsNullOrWhiteSpace(local) && File.Exists(Path.Combine(local, "Programs", "Ollama", "ollama.exe"));
        }

        return OperatingSystem.IsMacOS() && File.Exists("/Applications/Ollama.app/Contents/Resources/ollama");
    }
}
