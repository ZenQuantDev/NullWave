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
/// It talks only to that address: the "allowsHost" flag on the setting lets host.Http reach one the user typed.
/// </summary>
public sealed class OllamaPlugin : IMoodProvider
{
    private static readonly TimeSpan Quick = TimeSpan.FromSeconds(5); // everything but an answer from the model and a download
    private HttpClient Http => _host?.Http ?? throw new HttpRequestException("The Ollama plugin has not started yet.");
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
    private Task<bool> PingAtStartAsync(CancellationToken ct) =>
        PingAsync(Uri.TryCreate(Url, UriKind.Absolute, out var uri) && uri.IsLoopback ? TimeSpan.FromMilliseconds(500) : Quick, ct);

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

    // Most people who never gave an address do not have Ollama: then the refused connection is not waited for.
    public Task<bool> PingAsync(CancellationToken ct = default) => PingAsync(IsAddressGiven ? Quick : TimeSpan.FromSeconds(1), ct);

    private async Task<bool> PingAsync(TimeSpan limit, CancellationToken ct)
    {
        try
        {
            using var stop = Limit(limit, ct);
            using var response = await Http.GetAsync($"{Url}/", stop.Token);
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
            using var limit = Limit(Quick, ct);
            using var response = await Http.GetAsync($"{Url}/api/tags", limit.Token);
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
        using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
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
        using var limit = Limit(Quick, ct);
        using var response = await Http.PostAsJsonAsync($"{Url}/api/generate", new { model, prompt = "", keep_alive = 0 }, limit.Token);
        if (response.IsSuccessStatusCode) _host?.Log(LogLevel.Info, $"Evicted '{model}'");
    }

    public async Task<string?> GenerateAsync(ModelRequest request, CancellationToken ct = default)
    {
        try
        {
            using var response = await Http.PostAsJsonAsync($"{Url}/api/generate", BuildBody(request), ct);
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

    private static CancellationTokenSource Limit(TimeSpan after, CancellationToken ct)
    {
        var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(after);
        return limit;
    }
}
