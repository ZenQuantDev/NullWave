using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;

namespace NullWave.Plugins.Shared;

/// <summary>How a server is asked to answer in JSON. The prompts ask for JSON anyway; this only enforces it.</summary>
public enum JsonMode { None, JsonObject, JsonSchema }

/// <summary>
/// A local AI app that speaks the OpenAI chat API (LM Studio, llama.cpp, Jan, KoboldCpp). Linked as source into
/// each of those plugins, which only give their name, default port and JSON mode. Settings: "address" and "apiKey".
/// The address is the user's own (possibly another PC at home): the "allowsHost" flag on that setting lets host.Http reach it.
/// </summary>
public abstract class OpenAICompatPlugin : IMoodProvider
{
    private static readonly TimeSpan Quick = TimeSpan.FromSeconds(5); // everything but an answer from the model
    private IPluginHost? _host;
    private ProviderDescriptor? _descriptor;
    // Read on every call, not cached: a probe right after an address change must already use the new address.
    private string Url => NormalizeAddress(_host?.GetSetting<string>("address"), DefaultPort);
    private string ApiKey => _host?.GetSetting<string>("apiKey") ?? "";

    public abstract string Id { get; }
    public abstract string Name { get; }
    public abstract string Description { get; }
    protected abstract int DefaultPort { get; }
    protected abstract JsonMode Json { get; }
    /// <summary>Jan refuses every call without its key.</summary>
    protected virtual bool RequiresKey => false;

    public PluginState State { get; set; } = PluginState.Unavailable;
    public bool IsEnabled { get; set; } = true;
    public ProviderDescriptor Descriptor => _descriptor ??= new(Id, ProviderKind.Mood, Name, PluginId: Id);

    public async Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default)
    {
        _host = host;
        if (!IsEnabled)
        {
            State = PluginState.Disabled;
            return false;
        }

        if (RequiresKey && ApiKey.Length == 0)
        {
            State = PluginState.Unavailable;
            host.Log(LogLevel.Info, $"Set the API key from {Name} in this plugin's settings");
            return false;
        }

        var up = await PingAsync(ct);
        State = up ? PluginState.Available : PluginState.Unavailable;
        if (!up) host.Log(LogLevel.Info, $"{Name} is not answering at {Url}; start its local server");
        return up;
    }

    public Task ShutdownAsync(CancellationToken ct = default)
    {
        State = PluginState.Unavailable;
        return Task.CompletedTask;
    }

    public async Task<bool> PingAsync(CancellationToken ct = default)
    {
        try
        {
            using var limit = Limit(ct);
            using var response = await Http.SendAsync(Request(HttpMethod.Get, "/v1/models"), limit.Token);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                _host?.Log(LogLevel.Warning, $"{Name} refused the API key");
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            return false;
        }
    }

    public async Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken ct = default)
    {
        try
        {
            using var limit = Limit(ct);
            using var response = await Http.SendAsync(Request(HttpMethod.Get, "/v1/models"), limit.Token);
            if (!response.IsSuccessStatusCode) return Array.Empty<string>();
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            return ParseModels(doc.RootElement);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException) { return Array.Empty<string>(); }
    }

    // Models are downloaded and loaded in the app itself.
    public Task<bool> PullModelAsync(string model, IProgress<double>? progress = null, CancellationToken ct = default) =>
        Task.FromResult(false);

    public Task UnloadModelAsync(string model, CancellationToken ct = default) => Task.CompletedTask;

    public async Task<string?> GenerateAsync(ModelRequest request, CancellationToken ct = default)
    {
        try
        {
            // Some builds reject a field they do not know, or thinking options for a model that cannot think.
            foreach (var without in LeftOut)
            {
                var body = BuildBody(request, request.Json ? Json : JsonMode.None);
                foreach (var field in without) body.Remove(field);
                using var response = await PostChat(body, ct);
                if (response.StatusCode != HttpStatusCode.BadRequest || without == LeftOut[^1]) return await ReadAnswer(response, ct);
            }
            return null;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            _host?.Log(LogLevel.Debug, $"Generate failed: {ex.Message}");
            return null;
        }
    }

    // What each try leaves out after "bad request". Without response_format the prompt still asks for JSON.
    private static readonly string[][] LeftOut =
    {
        Array.Empty<string>(), new[] { "reasoning_effort", "chat_template_kwargs" }, new[] { "response_format" },
        new[] { "reasoning_effort", "chat_template_kwargs", "response_format" }
    };

    private Task<HttpResponseMessage> PostChat(Dictionary<string, object> body, CancellationToken ct)
    {
        var message = Request(HttpMethod.Post, "/v1/chat/completions");
        message.Content = JsonContent.Create(body);
        return Http.SendAsync(message, ct);
    }

    private HttpClient Http => _host?.Http ?? throw new HttpRequestException($"{Name} has not started yet.");

    private static CancellationTokenSource Limit(CancellationToken ct)
    {
        var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(Quick);
        return limit;
    }

    private async Task<string?> ReadAnswer(HttpResponseMessage response, CancellationToken ct)
    {
        if (!response.IsSuccessStatusCode)
        {
            _host?.Log(LogLevel.Debug, $"Generate failed with HTTP {(int)response.StatusCode}");
            return null;
        }
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        return ParseAnswer(doc.RootElement);
    }

    private HttpRequestMessage Request(HttpMethod method, string path)
    {
        var message = new HttpRequestMessage(method, Url + path);
        if (ApiKey is { Length: > 0 } key) message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        return message;
    }

    internal static Dictionary<string, object> BuildBody(ModelRequest r, JsonMode mode)
    {
        var body = new Dictionary<string, object>
        {
            ["model"] = r.Model,
            ["messages"] = new[] { new Dictionary<string, string> { ["role"] = "user", ["content"] = r.Prompt } },
            ["temperature"] = r.Temperature,
            ["top_p"] = r.TopP,
            ["max_tokens"] = r.MaxTokens,
            ["stream"] = false,
            // Newer models think first and use up max_tokens before the answer. Tested 22-Dec-2026: llama.cpp takes either
            // field, KoboldCpp only the first.
            ["reasoning_effort"] = "none",
            ["chat_template_kwargs"] = new Dictionary<string, object> { ["enable_thinking"] = false }
        };
        if (mode == JsonMode.JsonObject)
            body["response_format"] = new Dictionary<string, object> { ["type"] = "json_object" };
        else if (mode == JsonMode.JsonSchema) // every NullWave prompt asks for a JSON object
            body["response_format"] = new Dictionary<string, object>
            {
                ["type"] = "json_schema",
                ["json_schema"] = new Dictionary<string, object>
                {
                    ["name"] = "answer",
                    ["schema"] = new Dictionary<string, object> { ["type"] = "object" }
                }
            };
        return body;
    }

    // LM Studio and Jan bring a model for searching texts and list it with the others; it cannot answer.
    private static readonly string[] Embedders = { "embed", "sentence-transformer" };

    internal static IReadOnlyList<string> ParseModels(JsonElement root) =>
        root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array
            ? data.EnumerateArray()
                .Select(m => m.TryGetProperty("id", out var id) ? id.GetString() ?? "" : "")
                .Where(id => id.Length > 0 && !Embedders.Any(e => id.Contains(e, StringComparison.OrdinalIgnoreCase)))
                .ToList()
            : Array.Empty<string>();

    internal static string? ParseAnswer(JsonElement root) =>
        root.TryGetProperty("choices", out var choices) && choices.ValueKind == JsonValueKind.Array &&
        choices.GetArrayLength() > 0 &&
        choices[0].TryGetProperty("message", out var message) &&
        message.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.String
            ? content.GetString()
            : null;

    /// <summary>"host", "host:port" or a URL, with or without the "/v1" people copy from the app, to a base URL.</summary>
    internal static string NormalizeAddress(string? text, int defaultPort)
    {
        var fallback = $"http://127.0.0.1:{defaultPort}";
        if (string.IsNullOrWhiteSpace(text)) return fallback;

        var value = text.Trim();
        if (!value.Contains("://", StringComparison.Ordinal)) value = "http://" + value;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            return fallback;

        // "localhost" tries IPv6 first on Windows and fails slowly when nothing listens; 0.0.0.0 is not connectable.
        var host = uri.Host is "localhost" or "0.0.0.0" or "[::]" ? "127.0.0.1" : uri.Host;
        // shortcut: an explicit ":80" on plain http reads as "no port" and gets the app's default port; no local AI app uses 80.
        var port = uri.IsDefaultPort && uri.Scheme == Uri.UriSchemeHttp ? defaultPort : uri.Port;
        var path = uri.AbsolutePath.TrimEnd('/');
        if (path.EndsWith("/v1", StringComparison.OrdinalIgnoreCase)) path = path[..^3];
        return $"{uri.Scheme}://{host}:{port}{path}";
    }
}
