using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;

namespace NullWave.Plugins.LastFm;

/// <summary>
/// Last.fm: track and artist information (metadata) and scrobbling. The API key and secret come from
/// Settings → API Keys; the session key and user name are written back through the host when the user
/// connects an account.
/// </summary>
public sealed class LastFmPlugin : IMetadataProvider, IScrobbleProvider
{
    internal const string KeyApi = "LastFm", KeySecret = "LastFm:Secret", KeySession = "LastFm:SessionKey", KeyUser = "LastFm:Username";

    // Calls are only made once initialized (State == Available), so the host is set.
    private HttpClient Http => _host?.Http ?? throw new InvalidOperationException("Last.fm plugin is not initialized");
    private IPluginHost? _host;
    private readonly ScrobbleSite _site;
    private string _apiKey = "", _apiSecret = "", _sessionKey = "";

    public LastFmPlugin() : this(ScrobbleSite.LastFm) { }

    internal LastFmPlugin(ScrobbleSite site) => _site = site;

    public string Id => "lastfm";
    public string Name => "Last.fm";
    public string Description => "Metadata, artist bios and scrobbling. Needs a Last.fm API key from a Pro account (Last.fm rule from 1 Dec 2026); off by default.";
    public PluginState State { get; set; } = PluginState.Unavailable;
    public bool IsEnabled { get; set; } = true;

    public ProviderDescriptor Descriptor { get; } = new("lastfm", ProviderKind.Metadata, "Last.fm", PluginId: "lastfm");

    // None while the key is refused, so lookups move to another source (MetadataLookup).
    public MetadataCapabilities Capabilities => Volatile.Read(ref _refusals) >= RefusalLimit ? MetadataCapabilities.None :
        MetadataCapabilities.Search | MetadataCapabilities.TrackInfo | MetadataCapabilities.ArtistInfo |
        MetadataCapabilities.Tags | MetadataCapabilities.Artwork;

    public bool IsConnected => State == PluginState.Available && _sessionKey.Length > 0 && _apiSecret.Length > 0;
    public string? AccountName { get; private set; }

    private const int RefusalLimit = 5;
    private int _refusals; // 401/403 answers in a row; at the limit, reads pause until the keys are saved again

    public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default)
    {
        _host = host;
        _refusals = 0;
        if (!IsEnabled)
        {
            State = PluginState.Disabled;
            return Task.FromResult(false);
        }

        // Read once per (re)initialization: the host re-initializes the plugin after keys are saved.
        _apiKey = _site.FixedKey ?? host.GetApiKey(KeyApi) ?? "";
        _apiSecret = _site.FixedKey ?? host.GetApiKey(KeySecret) ?? "";
        _sessionKey = host.GetApiKey(_site.KeySession) ?? "";
        AccountName = host.GetApiKey(_site.KeyUser);

        if (string.IsNullOrWhiteSpace(_apiKey))
        {
            State = PluginState.Unavailable;
            host.Log(LogLevel.Info, "No API key configured");
            return Task.FromResult(false);
        }

        State = PluginState.Available;
        host.Log(LogLevel.Info, $"Ready (scrobbling {(IsConnected ? "connected" : "not connected")})");
        return Task.FromResult(true);
    }

    public Task ShutdownAsync(CancellationToken ct = default)
    {
        State = PluginState.Unavailable;
        return Task.CompletedTask;
    }

    // --- Metadata ---

    public async Task<TrackMatch?> SearchTrackAsync(string title, string artist, CancellationToken ct = default)
    {
        if (!CanRead) return null;
        using var doc = await GetJsonAsync(
            $"{_site.ApiUrl}?method=track.search&track={E(title)}&artist={E(artist)}&api_key={_apiKey}&format=json&limit=1", ct);
        return doc == null ? null : ParseSearch(doc.RootElement);
    }

    public async Task<TrackDetails?> GetTrackInfoAsync(string title, string artist, CancellationToken ct = default)
    {
        if (!CanRead) return null;
        using var doc = await GetJsonAsync(
            $"{_site.ApiUrl}?method=track.getInfo&track={E(title)}&artist={E(artist)}&api_key={_apiKey}&format=json", ct);
        return doc == null ? null : ParseTrackInfo(doc.RootElement, title, artist);
    }

    public async Task<ArtistDetails?> GetArtistInfoAsync(string artist, CancellationToken ct = default)
    {
        if (!CanRead || string.IsNullOrWhiteSpace(artist)) return null;
        using var doc = await GetJsonAsync(
            $"{_site.ApiUrl}?method=artist.getInfo&artist={E(artist)}&api_key={_apiKey}&format=json", ct);
        return doc == null ? null : ParseArtistInfo(doc.RootElement, artist);
    }

    // --- Scrobbling ---

    public async Task<ScrobbleConnectStart?> BeginConnectAsync(CancellationToken ct = default)
    {
        if (!CanSign) return null;
        var sig = Sign(new SortedDictionary<string, string> { ["method"] = "auth.getToken", ["api_key"] = _apiKey });
        using var doc = await GetJsonAsync($"{_site.ApiUrl}?method=auth.getToken&api_key={_apiKey}&api_sig={sig}&format=json", ct);
        var token = doc != null && doc.RootElement.TryGetProperty("token", out var t) ? t.GetString() : null;
        return string.IsNullOrEmpty(token) ? null : new ScrobbleConnectStart($"{_site.AuthUrl}?api_key={_apiKey}&token={token}", token);
    }

    public async Task<ScrobbleConnectResult> CompleteConnectAsync(string state, CancellationToken ct = default)
    {
        if (!CanSign) return new ScrobbleConnectResult(false, Error: "Set the API key and secret first.");

        var sig = Sign(new SortedDictionary<string, string>
        {
            ["method"] = "auth.getSession", ["api_key"] = _apiKey, ["token"] = state
        });
        using var response = await Http.GetAsync(
            $"{_site.ApiUrl}?method=auth.getSession&api_key={_apiKey}&token={E(state)}&api_sig={sig}&format=json", ct);
        var json = await response.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(json);

        if (!response.IsSuccessStatusCode || !doc.RootElement.TryGetProperty("session", out var session))
        {
            var message = doc.RootElement.TryGetProperty("message", out var m) ? m.GetString() : null;
            return new ScrobbleConnectResult(false, Error: message ?? "Approve the request in the browser first.");
        }

        _sessionKey = session.GetProperty("key").GetString() ?? "";
        AccountName = session.GetProperty("name").GetString() ?? "";
        _host?.SetApiKey(_site.KeySession, _sessionKey);
        _host?.SetApiKey(_site.KeyUser, AccountName);
        _host?.Log(LogLevel.Info, "Scrobbling account connected");
        return new ScrobbleConnectResult(true, AccountName);
    }

    public Task DisconnectAsync(CancellationToken ct = default)
    {
        _sessionKey = "";
        AccountName = null;
        _host?.SetApiKey(_site.KeySession, null);
        _host?.SetApiKey(_site.KeyUser, null);
        return Task.CompletedTask;
    }

    public async Task<bool> ScrobbleAsync(TrackInfo track, DateTime playedAtUtc, CancellationToken ct = default)
    {
        if (!IsConnected) return false;
        if (string.IsNullOrWhiteSpace(track.Title) || string.IsNullOrWhiteSpace(track.Artist) ||
            track.Artist.Equals("Unknown Artist", StringComparison.OrdinalIgnoreCase) ||
            track.Artist.Equals("Unknown", StringComparison.OrdinalIgnoreCase))
            return false;

        var timestamp = new DateTimeOffset(DateTime.SpecifyKind(playedAtUtc, DateTimeKind.Utc))
            .ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var parameters = new SortedDictionary<string, string>
        {
            ["method"] = "track.scrobble", ["api_key"] = _apiKey, ["sk"] = _sessionKey,
            ["artist"] = track.Artist, ["track"] = track.Title, ["timestamp"] = timestamp
        };
        var form = new Dictionary<string, string>(parameters) { ["api_sig"] = Sign(parameters), ["format"] = "json" };

        using var response = await Http.PostAsync(_site.ApiUrl, new FormUrlEncodedContent(form), ct);
        if (response.IsSuccessStatusCode) return true;

        _host?.Log(LogLevel.Warning, $"Scrobble rejected with HTTP {(int)response.StatusCode}");
        return false;
    }

    // --- Helpers ---

    private bool CanRead => State == PluginState.Available && _apiKey.Length > 0;
    private bool CanSign => CanRead && _apiSecret.Length > 0;

    private static string E(string value) => Uri.EscapeDataString(value ?? "");

    private async Task<JsonDocument?> GetJsonAsync(string url, CancellationToken ct)
    {
        // The state stays Available so scrobbling is not touched; only lookups stop.
        // Signing in (auth.*) is still tried: the user asks for it, and the refusal may not apply to it.
        if (Volatile.Read(ref _refusals) >= RefusalLimit && !url.Contains("method=auth.", StringComparison.Ordinal)) return null;
        using var response = await Http.GetAsync(url, ct);
        if (!response.IsSuccessStatusCode)
        {
            _host?.Log(LogLevel.Debug, $"Request failed with HTTP {(int)response.StatusCode}");
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                && Interlocked.Increment(ref _refusals) == RefusalLimit)
                _host?.Log(LogLevel.Warning,
                    $"Lookups paused: refused {RefusalLimit} times with HTTP {(int)response.StatusCode} ({await ErrorMessageAsync(response, ct)}). Check the API key in Settings, then save it again.");
            return null;
        }
        Volatile.Write(ref _refusals, 0);
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        return await JsonDocument.ParseAsync(stream, cancellationToken: ct);
    }

    private static async Task<string> ErrorMessageAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            return doc.RootElement.TryGetProperty("message", out var m) ? m.GetString() ?? "no reason given" : "no reason given";
        }
        catch (JsonException) { return "no reason given"; }
    }

    /// <summary>Last.fm API signature: md5 over sorted key+value pairs (format/callback excluded) plus the secret.</summary>
    internal string Sign(SortedDictionary<string, string> parameters) => Sign(parameters, _apiSecret);

    internal static string Sign(SortedDictionary<string, string> parameters, string secret)
    {
        var sb = new StringBuilder();
        foreach (var (key, value) in parameters)
        {
            if (key is "format" or "callback") continue;
            sb.Append(key).Append(value);
        }
        sb.Append(secret);
        return Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(sb.ToString()))).ToLowerInvariant();
    }

    internal static TrackMatch? ParseSearch(JsonElement root)
    {
        if (!root.TryGetProperty("results", out var results) ||
            !results.TryGetProperty("trackmatches", out var matches) ||
            !matches.TryGetProperty("track", out var tracks) ||
            tracks.ValueKind != JsonValueKind.Array || tracks.GetArrayLength() == 0)
            return null;

        var first = tracks[0];
        var title = first.TryGetProperty("name", out var n) ? n.GetString() : null;
        var artist = first.TryGetProperty("artist", out var a) ? a.GetString() : null;
        return string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(artist) ? null : new TrackMatch(title, artist);
    }

    internal static TrackDetails? ParseTrackInfo(JsonElement root, string title, string artist)
    {
        if (!root.TryGetProperty("track", out var track)) return null;

        var tags = new List<string>();
        if (track.TryGetProperty("toptags", out var toptags) && toptags.TryGetProperty("tag", out var tagArray) &&
            tagArray.ValueKind == JsonValueKind.Array)
        {
            foreach (var tag in tagArray.EnumerateArray())
            {
                var name = tag.TryGetProperty("name", out var tn) ? tn.GetString() : null;
                if (!string.IsNullOrWhiteSpace(name)) tags.Add(name);
            }
        }

        string? art = null;
        if (track.TryGetProperty("album", out var album) && album.TryGetProperty("image", out var images))
        {
            foreach (var img in images.EnumerateArray())
            {
                var size = img.TryGetProperty("size", out var s) ? s.GetString() : null;
                if (size is not ("extralarge" or "large")) continue;
                var url = img.TryGetProperty("#text", out var u) ? u.GetString() : null;
                if (!string.IsNullOrEmpty(url)) { art = url; break; }
            }
        }

        return new TrackDetails(
            track.TryGetProperty("name", out var tn2) ? tn2.GetString() ?? title : title,
            track.TryGetProperty("artist", out var ar) && ar.TryGetProperty("name", out var an) ? an.GetString() ?? artist : artist)
        {
            Tags = tags,
            AlbumArtUrl = art,
            Summary = track.TryGetProperty("wiki", out var wiki) && wiki.TryGetProperty("summary", out var sum)
                ? StripReadMore(sum.GetString()) : null,
            Listeners = Number(track, "listeners"),
            PlayCount = Number(track, "playcount")
        };
    }

    internal static ArtistDetails? ParseArtistInfo(JsonElement root, string artist)
    {
        if (!root.TryGetProperty("artist", out var el)) return null;

        string? image = null;
        if (el.TryGetProperty("image", out var images))
        {
            foreach (var img in images.EnumerateArray())
            {
                var size = img.TryGetProperty("size", out var s) ? s.GetString() : null;
                if (size is not ("extralarge" or "mega")) continue;
                var url = img.TryGetProperty("#text", out var u) ? u.GetString() : null;
                if (!string.IsNullOrEmpty(url)) { image = url; break; }
            }
        }

        var similar = new List<string>();
        if (el.TryGetProperty("similar", out var sim) && sim.TryGetProperty("artist", out var simArtists))
        {
            foreach (var s in simArtists.EnumerateArray())
            {
                var name = s.TryGetProperty("name", out var n) ? n.GetString() : null;
                if (!string.IsNullOrEmpty(name)) similar.Add(name);
                if (similar.Count >= 6) break;
            }
        }

        return new ArtistDetails(el.TryGetProperty("name", out var nm) ? nm.GetString() ?? artist : artist)
        {
            Bio = el.TryGetProperty("bio", out var bio) && bio.TryGetProperty("summary", out var summary)
                ? StripReadMore(summary.GetString()) : null,
            ImageUrl = image,
            Listeners = el.TryGetProperty("stats", out var stats) ? Number(stats, "listeners") : null,
            SimilarArtists = similar
        };
    }

    // Last.fm appends '<a href="...">Read more on Last.fm</a>' to summaries.
    private static string? StripReadMore(string? raw)
    {
        if (raw == null) return null;
        var cut = raw.IndexOf("<a href", StringComparison.OrdinalIgnoreCase);
        return (cut > 0 ? raw[..cut] : raw).Trim();
    }

    private static long? Number(JsonElement el, string name) =>
        el.TryGetProperty(name, out var v) && long.TryParse(v.ValueKind == JsonValueKind.String ? v.GetString() : v.GetRawText(),
            NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;
}

/// <summary>A service that speaks the Last.fm 2.0 API: Last.fm itself, or Libre.fm, which copies it.</summary>
/// <param name="FixedKey">Used as API key and secret instead of the user's keys (Libre.fm accepts any).</param>
internal sealed record ScrobbleSite(string ApiUrl, string AuthUrl, string KeySession, string KeyUser, string? FixedKey = null)
{
    public static readonly ScrobbleSite LastFm = new("https://ws.audioscrobbler.com/2.0/", "https://www.last.fm/api/auth/",
        LastFmPlugin.KeySession, LastFmPlugin.KeyUser);
}
