using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;

namespace NullWave.Plugins.ListenBrainz;

/// <summary>
/// Scrobbling to ListenBrainz. The account is the user token from listenbrainz.org/settings, pasted into this
/// plugin's settings (no browser sign-in).
/// </summary>
public sealed class ListenBrainzPlugin : IScrobbleProvider
{
    private const string Api = "https://api.listenbrainz.org/1";
    private const string TokenPage = "https://listenbrainz.org/settings/";
    private IPluginHost? _host;
    private string _token = "";
    private bool _unchecked; // the server could not be asked: keep the token, so listens reach the retry backlog

    public string Id => "listenbrainz";
    public string Name => "ListenBrainz";
    public string Description => "Scrobble your listens to ListenBrainz, the open listening history by MetaBrainz";
    public PluginState State { get; set; } = PluginState.Unavailable;
    public bool IsEnabled { get; set; } = true;

    public ProviderDescriptor Descriptor { get; } = new("listenbrainz", ProviderKind.Scrobble, "ListenBrainz", PluginId: "listenbrainz");

    public bool IsConnected => State == PluginState.Available && (AccountName != null || _unchecked);
    public string? AccountName { get; private set; }

    public async Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default)
    {
        _host = host;
        AccountName = null;
        _unchecked = false;
        if (!IsEnabled)
        {
            State = PluginState.Disabled;
            return false;
        }

        _token = host.GetSetting<string>("token") ?? "";
        if (_token.Length == 0)
        {
            State = PluginState.Unavailable;
            host.Log(LogLevel.Info, $"Paste your user token from {TokenPage} in the plugin settings");
            return false;
        }

        AccountName = await ValidateAsync(ct);
        State = AccountName != null || _unchecked ? PluginState.Available : PluginState.Unavailable;
        return State == PluginState.Available;
    }

    public Task ShutdownAsync(CancellationToken ct = default)
    {
        State = PluginState.Unavailable;
        return Task.CompletedTask;
    }

    // No browser sign-in: the token setting is the account, so there is nothing to begin or complete.
    public Task<ScrobbleConnectStart?> BeginConnectAsync(CancellationToken ct = default) =>
        Task.FromResult<ScrobbleConnectStart?>(null);

    public Task<ScrobbleConnectResult> CompleteConnectAsync(string state, CancellationToken ct = default) =>
        Task.FromResult(new ScrobbleConnectResult(false, Error: $"Paste your user token from {TokenPage} in the plugin settings."));

    public Task DisconnectAsync(CancellationToken ct = default)
    {
        AccountName = null;
        _unchecked = false;
        _token = "";
        _host?.SetSetting("token", ""); // empty clears the stored token
        return Task.CompletedTask;
    }

    public async Task<bool> ScrobbleAsync(TrackInfo track, DateTime playedAtUtc, CancellationToken ct = default)
    {
        if (!IsConnected || _host == null) return false;
        if (string.IsNullOrWhiteSpace(track.Title) || string.IsNullOrWhiteSpace(track.Artist) ||
            track.Artist.Equals("Unknown Artist", StringComparison.OrdinalIgnoreCase) ||
            track.Artist.Equals("Unknown", StringComparison.OrdinalIgnoreCase))
            return false;

        using var request = Request(HttpMethod.Post, "/submit-listens");
        request.Content = JsonContent.Create(BuildListen(track, playedAtUtc));
        using var response = await _host.Http.SendAsync(request, ct);
        if (response.IsSuccessStatusCode) return true;

        _host.Log(LogLevel.Warning, $"Listen rejected with HTTP {(int)response.StatusCode}");
        return false;
    }

    /// <summary>The user name the token belongs to, or null when it is not valid.</summary>
    private async Task<string?> ValidateAsync(CancellationToken ct)
    {
        // A slow server must not hold up every plugin at start; a timeout counts as "could not ask".
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromSeconds(4));
        using var request = Request(HttpMethod.Get, "/validate-token");
        HttpResponseMessage response;
        try { response = await _host!.Http.SendAsync(request, limit.Token); }
        catch (Exception ex) when (ex is HttpRequestException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            _host!.Log(LogLevel.Warning, $"Token check failed: {ex.Message}");
            _unchecked = true;
            return null;
        }
        using var _ = response;
        if (!response.IsSuccessStatusCode && response.StatusCode != System.Net.HttpStatusCode.Unauthorized)
        {
            _host.Log(LogLevel.Warning, $"Token check failed with HTTP {(int)response.StatusCode}");
            _unchecked = true;
            return null;
        }
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        string? user;
        try
        {
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            user = ParseValidation(doc.RootElement);
        }
        catch (JsonException)
        {
            _host.Log(LogLevel.Warning, "Token check got a page instead of an answer; try again later");
            _unchecked = true;
            return null;
        }
        if (user == null) _host.Log(LogLevel.Warning, "ListenBrainz did not accept the user token");
        return user;
    }

    private HttpRequestMessage Request(HttpMethod method, string path)
    {
        var request = new HttpRequestMessage(method, Api + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Token", _token);
        return request;
    }

    internal static string? ParseValidation(JsonElement root) =>
        root.TryGetProperty("valid", out var valid) && valid.ValueKind == JsonValueKind.True &&
        root.TryGetProperty("user_name", out var user) ? user.GetString() : null;

    internal static Dictionary<string, object> BuildListen(TrackInfo track, DateTime playedAtUtc)
    {
        var info = new Dictionary<string, object> { ["media_player"] = "NullWave", ["submission_client"] = "NullWave" };
        if (track.Duration is { } d) info["duration_ms"] = (long)d.TotalMilliseconds;

        var metadata = new Dictionary<string, object>
        {
            ["artist_name"] = track.Artist,
            ["track_name"] = track.Title,
            ["additional_info"] = info
        };
        if (!string.IsNullOrWhiteSpace(track.Album)) metadata["release_name"] = track.Album;

        return new Dictionary<string, object>
        {
            ["listen_type"] = "single",
            ["payload"] = new[]
            {
                new Dictionary<string, object>
                {
                    ["listened_at"] = new DateTimeOffset(DateTime.SpecifyKind(playedAtUtc, DateTimeKind.Utc)).ToUnixTimeSeconds(),
                    ["track_metadata"] = metadata
                }
            }
        };
    }
}
