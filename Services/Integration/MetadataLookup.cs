using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;
using NullWave.Services.Plugins;

namespace NullWave.Services.Integration;

/// <summary>
/// The app's way to ask the active metadata provider (Settings → Integrations, Last.fm by default) for track
/// and artist information. Every call goes through <see cref="ProviderCaller"/>; NullWave's own tag policy
/// (denylist, at most <see cref="MaxTags"/>) is applied here, whichever provider answered.
/// </summary>
public sealed class MetadataLookup
{
    public const int MaxTags = 5;
    private readonly Func<IMetadataProvider?> _provider;

    public MetadataLookup(Func<IMetadataProvider?> provider) => _provider = provider;

    public MetadataLookup(ProviderRegistry registry)
        : this(() => Usable(registry)) { }

    /// <summary>The user's choice, or the next working source while that one can do nothing (a refused key).</summary>
    private static IMetadataProvider? Usable(ProviderRegistry registry)
    {
        var active = registry.GetActive<IMetadataProvider>(ProviderKind.Metadata);
        if (active is not { Capabilities: MetadataCapabilities.None }) return active;
        return registry.List(ProviderKind.Metadata).OfType<IMetadataProvider>()
            .FirstOrDefault(p => p.IsEnabled && p.State == PluginState.Available && p.Capabilities != MetadataCapabilities.None);
    }

    /// <summary>True when an enabled, configured metadata provider is active.</summary>
    public bool IsAvailable => _provider() != null;

    private IMetadataProvider? With(MetadataCapabilities capability) =>
        _provider() is { } p && p.Capabilities.HasFlag(capability) ? p : null;

    /// <summary>The provider's canonical title and artist, or the input unchanged.</summary>
    public async Task<(string Title, string Artist)> SearchTrackAsync(string title, string artist, CancellationToken ct = default)
    {
        if (With(MetadataCapabilities.Search) is not { } p) return (title, artist);
        var match = await ProviderCaller.CallAsync(p, t => p.SearchTrackAsync(title, artist, t), ct: ct);
        return match == null ? (title, artist) : (match.Title, match.Artist);
    }

    public async Task<TrackDetails?> GetTrackInfoAsync(string title, string artist, CancellationToken ct = default)
    {
        if (With(MetadataCapabilities.TrackInfo) is not { } p) return null;
        var details = await ProviderCaller.CallAsync(p, t => p.GetTrackInfoAsync(title, artist, t), ct: ct);
        return details == null ? null : details with
        {
            Tags = details.Tags.Where(tag => !string.IsNullOrWhiteSpace(tag) && !TagDenylist.IsBlocked(tag)).Take(MaxTags).ToList()
        };
    }

    public async Task<ArtistDetails?> GetArtistInfoAsync(string artist, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(artist) || With(MetadataCapabilities.ArtistInfo) is not { } p) return null;
        return await ProviderCaller.CallAsync(p, t => p.GetArtistInfoAsync(artist, t), ct: ct);
    }
}
