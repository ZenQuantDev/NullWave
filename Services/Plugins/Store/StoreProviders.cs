using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;

namespace NullWave.Services.Plugins.Store;

// One class per kind: the registry lists a provider under every kind interface it implements, so each class names
// exactly the ones its plugin declares. The members themselves are in OutOfProcessProvider.
internal sealed class StoreRadioProvider(StorePlugin plugin) : OutOfProcessProvider(plugin), IRadioProvider;
internal sealed class StoreMetadataProvider(StorePlugin plugin) : OutOfProcessProvider(plugin), IMetadataProvider;
internal sealed class StoreWeatherProvider(StorePlugin plugin) : OutOfProcessProvider(plugin), IWeatherProvider;
internal sealed class StoreScrobbleProvider(StorePlugin plugin) : OutOfProcessProvider(plugin), IScrobbleProvider;
internal sealed class StoreMetadataScrobbleProvider(StorePlugin plugin) : OutOfProcessProvider(plugin), IMetadataProvider, IScrobbleProvider;
internal sealed class StoreMoodProvider(StorePlugin plugin) : OutOfProcessProvider(plugin), IMoodProvider;
internal sealed class StoreLyricsProvider(StorePlugin plugin) : OutOfProcessProvider(plugin), ILyricsProvider;
internal sealed class StoreImportProvider(StorePlugin plugin) : OutOfProcessProvider(plugin), IPlaylistImportProvider;
internal sealed class StoreDiscoveryProvider(StorePlugin plugin) : OutOfProcessProvider(plugin), IDiscoveryProvider;

// What each kind asks its process. The process is not trusted: every answer is cleaned before the app sees it.
public abstract partial class OutOfProcessProvider
{
    /// <summary>The provider for a store plugin, or null when a plugin with these kinds cannot run in its own process.</summary>
    public static OutOfProcessProvider? Create(StorePlugin plugin) => plugin.Manifest.Kinds.Distinct().Order().ToArray() switch
    {
        [ProviderKind.Radio] => new StoreRadioProvider(plugin),
        [ProviderKind.Metadata] => new StoreMetadataProvider(plugin),
        [ProviderKind.Weather] => new StoreWeatherProvider(plugin),
        [ProviderKind.Scrobble] => new StoreScrobbleProvider(plugin),
        [ProviderKind.Metadata, ProviderKind.Scrobble] => new StoreMetadataScrobbleProvider(plugin),
        [ProviderKind.Mood] => new StoreMoodProvider(plugin),
        [ProviderKind.Lyrics] => new StoreLyricsProvider(plugin),
        [ProviderKind.PlaylistImport] => new StoreImportProvider(plugin),
        [ProviderKind.Discovery] => new StoreDiscoveryProvider(plugin),
        _ => null,
    };

    /// <summary>True when a plugin with exactly these kinds can come from the store.</summary>
    public static bool Supports(ProviderKind[]? kinds) =>
        kinds is { Length: > 0 }
        && Create(new StorePlugin(new PluginManifest("", "", "", "", "", kinds, false, PluginAvailability.Installed), "")) != null;

    // A plugin must not hand the player or the browser a local file or another scheme.
    private static string? WebUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? url
            : null;

    private static IReadOnlyList<string> Texts(IReadOnlyList<string>? list) => list?.Where(t => t != null).ToList() ?? [];

    // --- Radio ---

    /// <summary>Asks the plugin for stations that match a text.</summary>
    public async Task<List<RadioStationInfo>> SearchStationsAsync(string query, int limit = 50, CancellationToken ct = default) =>
        Clean(await CallAsync<List<RadioStationInfo>>("search", new { text = query, limit }, ct));

    /// <summary>Asks the plugin for its top stations.</summary>
    public async Task<List<RadioStationInfo>> GetTopStationsAsync(int limit = 50, CancellationToken ct = default) =>
        Clean(await CallAsync<List<RadioStationInfo>>("top", new { limit }, ct));

    /// <summary>Asks the plugin for one station by id, or null.</summary>
    public async Task<RadioStationInfo?> GetStationAsync(string stationId, CancellationToken ct = default) =>
        await CallAsync<RadioStationInfo>("station", new { text = stationId }, ct) is { } s ? Clean(s) : null;

    /// <summary>Asks the plugin for a station's stream address.</summary>
    public async Task<string?> ResolveStreamUrlAsync(string stationId, CancellationToken ct = default) =>
        WebUrl(await CallAsync<string>("resolve", new { text = stationId }, ct));

    private static RadioStationInfo Clean(RadioStationInfo s) =>
        s with { StreamUrl = WebUrl(s.StreamUrl), LogoUrl = WebUrl(s.LogoUrl) };

    private static List<RadioStationInfo> Clean(List<RadioStationInfo>? list) =>
        list?.Where(s => s is { Id: not null, Name: not null }).Select(Clean).ToList() ?? [];

    // --- Metadata ---

    /// <summary>What the plugin can look up; known once it has started.</summary>
    public MetadataCapabilities Capabilities { get; private set; }

    /// <summary>Asks the plugin for the usual title and artist of a song.</summary>
    public async Task<TrackMatch?> SearchTrackAsync(string title, string artist, CancellationToken ct = default) =>
        await CallAsync<TrackMatch>("match", new { title, artist }, ct) is { Title: not null, Artist: not null } m ? m : null;

    /// <summary>Asks the plugin for a song's tags, album and cover address.</summary>
    public async Task<TrackDetails?> GetTrackInfoAsync(string title, string artist, CancellationToken ct = default) =>
        await CallAsync<TrackDetails>("track", new { title, artist }, ct) is { Title: not null, Artist: not null } d
            ? d with { AlbumArtUrl = WebUrl(d.AlbumArtUrl), Tags = Texts(d.Tags) }
            : null;

    /// <summary>Asks the plugin about an artist.</summary>
    public async Task<ArtistDetails?> GetArtistInfoAsync(string artist, CancellationToken ct = default) =>
        await CallAsync<ArtistDetails>("artist", new { artist }, ct) is { Name: not null } a
            ? a with { ImageUrl = WebUrl(a.ImageUrl), ImagePage = WebUrl(a.ImagePage), SimilarArtists = Texts(a.SimilarArtists) }
            : null;

    /// <summary>Asks the plugin for artists with a name.</summary>
    public async Task<IReadOnlyList<ArtistHit>?> FindArtistsAsync(string name, int limit, CancellationToken ct = default) =>
        (await CallAsync<List<ArtistHit>>("artists", new { artist = name, limit }, ct))?.Where(a => a is { Id: not null, Name: not null }).Take(limit).ToList();

    /// <summary>Asks the plugin what an artist released since a day.</summary>
    public async Task<IReadOnlyList<ReleaseInfo>?> GetReleasesAsync(string artistId, DateOnly since, CancellationToken ct = default) =>
        (await CallAsync<List<ReleaseInfo>>("releases", new { text = artistId, since }, ct))?.Where(r => r is { Id: not null, Title: not null, Kind: not null }).Take(100)
            .Select(r => r with { CoverUrl = WebUrl(r.CoverUrl) }).ToList();

    // --- Weather ---

    /// <summary>Asks the plugin for the weather at a place.</summary>
    public async Task<WeatherReport?> GetCurrentWeatherAsync(double latitude, double longitude, CancellationToken ct = default) =>
        await CallAsync<WeatherReport>("weather", new { latitude, longitude }, ct) is { Condition: not null, Description: not null } w ? w : null;

    // --- Scrobbling ---

    public bool IsConnected { get; private set; }
    public string? AccountName { get; private set; }

    /// <summary>Asks the plugin for the page where the user allows it to use their account.</summary>
    public async Task<ScrobbleConnectStart?> BeginConnectAsync(CancellationToken ct = default) =>
        await CallAsync<ScrobbleConnectStart>("connect", new { }, ct) is { State: not null } s && WebUrl(s.AuthorizeUrl) != null ? s : null;

    /// <summary>Tells the plugin that the user has allowed it.</summary>
    public async Task<ScrobbleConnectResult> CompleteConnectAsync(string state, CancellationToken ct = default) =>
        await CallAsync<ScrobbleConnectResult>("connected", new { text = state }, ct) ?? new ScrobbleConnectResult(false);

    /// <summary>Makes the plugin forget the account.</summary>
    public Task DisconnectAsync(CancellationToken ct = default) => SendAsync("disconnect", new { }, ct);

    /// <summary>Hands one listen to the plugin; true when the service took it.</summary>
    public async Task<bool> ScrobbleAsync(TrackInfo track, DateTime playedAtUtc, CancellationToken ct = default) =>
        (await SendAsync("scrobble", new { track, playedAtUtc }, ct)).GetBoolean();

    // --- Local AI. Answers and downloads can take minutes: there the caller's own limit counts. ---

    /// <summary>True when the AI app behind the plugin answers.</summary>
    public async Task<bool> PingAsync(CancellationToken ct = default) => (await SendAsync("ping", new { }, ct)).GetBoolean();

    /// <summary>The models the AI app has.</summary>
    public async Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken ct = default) =>
        Texts(await CallAsync<List<string>>("models", new { }, ct));

    /// <summary>Has the AI app download a model.</summary>
    public async Task<bool> PullModelAsync(string model, IProgress<double>? progress = null, CancellationToken ct = default) =>
        (await SendAsync("pull", new { text = model }, ct, Timeout.InfiniteTimeSpan, progress)).GetBoolean();

    /// <summary>Has the AI app free the memory of a model.</summary>
    public Task UnloadModelAsync(string model, CancellationToken ct = default) => SendAsync("unload", new { text = model }, ct);

    /// <summary>Has the model answer a prompt.</summary>
    public async Task<string?> GenerateAsync(ModelRequest request, CancellationToken ct = default) =>
        (await SendAsync("generate", new { request }, ct, Timeout.InfiniteTimeSpan)).GetString();

    // --- Lyrics ---

    /// <summary>Asks the plugin for a song's lyrics.</summary>
    public async Task<Lyrics?> GetLyricsAsync(TrackInfo track, CancellationToken ct = default) =>
        await CallAsync<Lyrics>("lyrics", new { track }, ct) is { Lines: not null } l && Enum.IsDefined(l.Kind)
            ? l with { Lines = l.Lines.Where(line => line?.Text != null).ToList(), Source = l.Source ?? Name }
            : null;

    // --- Links to lists ---

    /// <summary>True for a link to one of the plugin's own websites. This must answer at once, so the plugin itself is asked only when it imports.</summary>
    public bool CanImport(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && PluginHttpHandler.IsAllowed(_manifest, uri);

    /// <summary>Has the plugin read the list behind a link; null when it does not take that link.</summary>
    public async Task<ImportedPlaylist?> ImportAsync(string url, CancellationToken ct = default) =>
        (await SendAsync("import", new { text = url }, ct, PluginImportService.Timeout)).Deserialize<ImportedPlaylist>(PluginPipe.Json)
            is { Name: not null, Tracks: not null } list
            ? list with { Tracks = list.Tracks.Where(t => t is { Title: not null, Artist: not null }).Select(t => t with { Url = WebUrl(t.Url) }).ToList() }
            : null;

    // --- Discovery ---

    /// <summary>Asks the plugin what to play after these songs.</summary>
    public async Task<IReadOnlyList<TrackInfo>> GetRecommendationsAsync(IReadOnlyList<TrackInfo> recent, int limit, CancellationToken ct = default) =>
        (await CallAsync<List<TrackInfo>>("recommend", new { recent, limit }, ct))?.Where(t => t is { Title: not null, Artist: not null }).ToList() ?? [];
}
