using System;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;
using NullWave.Plugins.LastFm;

namespace NullWave.Plugins.LibreFm;

/// <summary>
/// Scrobbling to Libre.fm, which copies the Last.fm 2.0 API: the Last.fm plugin's code (linked as source) runs
/// against libre.fm. Libre.fm accepts any API key, so the user only approves NullWave in the browser.
/// Scrobble only: Libre.fm's track.getInfo answered with an error page when checked (2026-12-06).
/// </summary>
public sealed class LibreFmPlugin : IScrobbleProvider
{
    internal static readonly ScrobbleSite Site = new("https://libre.fm/2.0/", "https://libre.fm/api/auth/",
        "LibreFm:SessionKey", "LibreFm:Username", FixedKey: "6e756c6c776176652d6c69627265666d");

    private readonly LastFmPlugin _inner = new(Site);

    public string Id => "librefm";
    public string Name => "Libre.fm";
    public string Description => "Scrobble your listens to Libre.fm, the free Last.fm alternative";
    public PluginState State { get => _inner.State; set => _inner.State = value; }
    public bool IsEnabled { get => _inner.IsEnabled; set => _inner.IsEnabled = value; }

    public ProviderDescriptor Descriptor { get; } = new("librefm", ProviderKind.Scrobble, "Libre.fm", PluginId: "librefm");

    public bool IsConnected => _inner.IsConnected;
    public string? AccountName => _inner.AccountName;

    public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default) => _inner.InitializeAsync(host, ct);
    public Task ShutdownAsync(CancellationToken ct = default) => _inner.ShutdownAsync(ct);
    public Task<ScrobbleConnectStart?> BeginConnectAsync(CancellationToken ct = default) => _inner.BeginConnectAsync(ct);
    public Task<ScrobbleConnectResult> CompleteConnectAsync(string state, CancellationToken ct = default) => _inner.CompleteConnectAsync(state, ct);
    public Task DisconnectAsync(CancellationToken ct = default) => _inner.DisconnectAsync(ct);
    public Task<bool> ScrobbleAsync(TrackInfo track, DateTime playedAtUtc, CancellationToken ct = default) =>
        _inner.ScrobbleAsync(track, playedAtUtc, ct);
}
