using NullWave.Plugins.Contracts;

namespace TestRadioPlugin;

/// <summary>What every test plugin below has in common.</summary>
public abstract class TestPlugin(string id, ProviderKind kind) : IProvider
{
    protected IPluginHost Host = null!;
    public ProviderDescriptor Descriptor { get; } = new(id, kind, "Test");
    public string Id => id;
    public string Name => "Test";
    public string Description => "";
    public PluginState State { get; set; }
    public bool IsEnabled { get; set; }   // off until the user switches it on, like most plugins NullWave ships

    public virtual Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default)
    {
        Host = host;
        State = IsEnabled ? PluginState.Available : PluginState.Disabled;
        return Task.FromResult(IsEnabled);
    }

    public Task ShutdownAsync(CancellationToken ct = default) => Task.CompletedTask;
}

/// <summary>Knows releases; gives also entries the app must not use.</summary>
public sealed class TestReleases() : TestPlugin("testreleases", ProviderKind.Metadata), IMetadataProvider
{
    public MetadataCapabilities Capabilities => MetadataCapabilities.Releases;
    public Task<TrackMatch?> SearchTrackAsync(string title, string artist, CancellationToken ct = default) => Task.FromResult<TrackMatch?>(null);
    public Task<TrackDetails?> GetTrackInfoAsync(string title, string artist, CancellationToken ct = default) => Task.FromResult<TrackDetails?>(null);
    public Task<ArtistDetails?> GetArtistInfoAsync(string artist, CancellationToken ct = default) => Task.FromResult<ArtistDetails?>(null);
    public Task<IReadOnlyList<ArtistHit>?> FindArtistsAsync(string name, int limit, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ArtistHit>?>([new("1", name) { About = limit.ToString() }, new(null!, name), new("2", null!), null!]);
    public Task<IReadOnlyList<ReleaseInfo>?> GetReleasesAsync(string artistId, DateOnly since, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ReleaseInfo>?>(artistId == "many"
        ? Enumerable.Range(0, 300).Select(i => new ReleaseInfo($"{i}", "S", since, "single")).ToList()
        : [new("r1", "Song", since, "single") { CoverUrl = "file:///secret.png" }, new(null!, "No id", since, "album"), new("r2", null!, since, "album"), new("r3", "No kind", since, null!), null!]);
}

/// <summary>Metadata and scrobbling in one plugin, with a login it saves itself, like Last.fm.</summary>
public sealed class TestAccount() : TestPlugin("lastfm", ProviderKind.Metadata), IMetadataProvider, IScrobbleProvider
{
    private int _starts;

    public MetadataCapabilities Capabilities => MetadataCapabilities.TrackInfo | MetadataCapabilities.Tags;
    public bool IsConnected => AccountName != null;
    public string? AccountName { get; private set; }

    public override Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default)
    {
        _starts++;
        AccountName = host.GetApiKey("LastFm:Username");
        return base.InitializeAsync(host, ct);
    }

    public Task<TrackMatch?> SearchTrackAsync(string title, string artist, CancellationToken ct = default) =>
        Task.FromResult<TrackMatch?>(new TrackMatch(title + "!", artist));

    public Task<TrackDetails?> GetTrackInfoAsync(string title, string artist, CancellationToken ct = default) =>
        Task.FromResult<TrackDetails?>(new TrackDetails(title, artist)
        {
            Tags = ["rock", null!], AlbumArtUrl = "file:///secret.png", Album = $"starts {_starts}", Listeners = 5, Duration = TimeSpan.FromSeconds(213),
            Summary = Host.GetApiKey("NotDeclared") ?? Host.GetSetting<string>("token") ?? "none",
        });

    public Task<ArtistDetails?> GetArtistInfoAsync(string artist, CancellationToken ct = default) => Task.FromResult<ArtistDetails?>(null);

    public Task<ScrobbleConnectStart?> BeginConnectAsync(CancellationToken ct = default) =>
        Task.FromResult<ScrobbleConnectStart?>(new ScrobbleConnectStart("https://example.com/allow", "s1"));

    public Task<ScrobbleConnectResult> CompleteConnectAsync(string state, CancellationToken ct = default)
    {
        AccountName = "ann-" + state;
        Host.SetApiKey("LastFm:Username", AccountName);
        return Task.FromResult(new ScrobbleConnectResult(true, AccountName));
    }

    public Task DisconnectAsync(CancellationToken ct = default)
    {
        AccountName = null;
        Host.SetApiKey("LastFm:Username", null);
        Host.SetSetting("token", "");
        return Task.CompletedTask;
    }

    public Task<bool> ScrobbleAsync(TrackInfo track, DateTime playedAtUtc, CancellationToken ct = default) =>
        Task.FromResult(playedAtUtc.Kind == DateTimeKind.Utc && track.Duration == TimeSpan.FromSeconds(90));
}

/// <summary>A local AI: slow answers, progress, and a server address the user types.</summary>
public sealed class TestMood() : TestPlugin("testmood", ProviderKind.Mood), IMoodProvider
{
    private string _last = "";

    public async Task<bool> PingAsync(CancellationToken ct = default) =>
        (await Host.Http.GetAsync(Host.GetSetting<string>("address")!, ct)).IsSuccessStatusCode;

    public Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<string>>([_last]);

    public async Task<bool> PullModelAsync(string model, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        for (var i = 1; i <= 4; i++) { progress?.Report(i / 4.0); await Task.Delay(1, ct); }
        return true;
    }

    // Tries to let itself onto another server.
    public Task UnloadModelAsync(string model, CancellationToken ct = default)
    {
        _last = Host.SetSetting("address", "http://elsewhere.invalid/") ? "changed" : "refused";
        return Task.CompletedTask;
    }

    public async Task<string?> GenerateAsync(ModelRequest request, CancellationToken ct = default)
    {
        if (request.Prompt == "deaf") Thread.Sleep(Timeout.Infinite);
        try { await Task.Delay(request.Prompt == "forever" ? Timeout.Infinite : 3000, ct); }
        catch (OperationCanceledException) { _last = "stopped"; throw; }
        return $"{request.Model} {request.MaxTokens}";
    }
}

/// <summary>Lyrics, an import, tips and weather, each with one answer.</summary>
public sealed class TestLyrics() : TestPlugin("testlyrics", ProviderKind.Lyrics), ILyricsProvider
{
    public Task<Lyrics?> GetLyricsAsync(TrackInfo track, CancellationToken ct = default) =>
        Task.FromResult<Lyrics?>(new Lyrics(LyricsKind.Synced, [new LyricsLine(TimeSpan.FromMilliseconds(1500), track.Title)], "Test"));
}

public sealed class TestImport() : TestPlugin("testimport", ProviderKind.PlaylistImport), IPlaylistImportProvider
{
    public bool CanImport(string url) => url.EndsWith("/list");
    public Task<ImportedPlaylist?> ImportAsync(string url, CancellationToken ct = default) =>
        Task.FromResult<ImportedPlaylist?>(new ImportedPlaylist("L", [new ImportedTrack("a", "b", null, "https://example.com/a"), new ImportedTrack("c", "d", null, "file:///c")]));
}

public sealed class TestDiscovery() : TestPlugin("testdiscovery", ProviderKind.Discovery), IDiscoveryProvider
{
    public Task<IReadOnlyList<TrackInfo>> GetRecommendationsAsync(IReadOnlyList<TrackInfo> recent, int limit, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<TrackInfo>>([new TrackInfo($"after {recent[^1].Title}", "x")]);
}

public sealed class TestWeather() : TestPlugin("testweather", ProviderKind.Weather), IWeatherProvider
{
    public Task<WeatherReport?> GetCurrentWeatherAsync(double latitude, double longitude, CancellationToken ct = default) =>
        Task.FromResult<WeatherReport?>(new WeatherReport("Rain", latitude + longitude, "wet"));
}
