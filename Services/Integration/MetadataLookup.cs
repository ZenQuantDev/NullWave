using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Plugins.Contracts;
using NullWave.Services.Plugins;

namespace NullWave.Services.Integration;

/// <summary>
/// The app's way to ask the active metadata provider (Settings → Integrations; the first free source, MusicBrainz, unless the user picks another) for track
/// and artist information. Every call goes through <see cref="ProviderCaller"/>; NullWave's own tag policy
/// (denylist, at most <see cref="MaxTags"/>) is applied here, whichever provider answered.
/// </summary>
public sealed class MetadataLookup
{
    public const int MaxTags = 5;
    private const string LastFmNoPhoto = "2a96cbd8b46e442fc41c2b86b821562f"; // Last.fm's grey star
    private readonly Func<IMetadataProvider?> _provider;

    private readonly Func<IEnumerable<IMetadataProvider>> _others;

    private readonly Func<string, CancellationToken, Task<ArtistDetails?>>? _wikipedia;

    public MetadataLookup(Func<IMetadataProvider?> provider, Func<IEnumerable<IMetadataProvider>>? others = null,
        Func<string, CancellationToken, Task<ArtistDetails?>>? wikipedia = null)
    {
        _provider = provider;
        _others = others ?? (() => []);
        _wikipedia = wikipedia;
    }

    public MetadataLookup(ProviderRegistry registry)
        // Wikipedia answers for the biography and the photo when no provider has them (Last.fm refuses keys without Pro).
        : this(() => Usable(registry), () => Working(registry), WikipediaBio.FetchAsync) { }

    private static IEnumerable<IMetadataProvider> Working(ProviderRegistry registry) =>
        registry.List(ProviderKind.Metadata).OfType<IMetadataProvider>()
            .Where(p => p.IsEnabled && p.State == PluginState.Available);

    /// <summary>The user's choice, or the next working source while that one can do nothing (a refused key).</summary>
    private static IMetadataProvider? Usable(ProviderRegistry registry)
    {
        var active = registry.GetActive<IMetadataProvider>(ProviderKind.Metadata);
        if (active is not { Capabilities: MetadataCapabilities.None }) return active;
        return Working(registry).FirstOrDefault(p => p.Capabilities != MetadataCapabilities.None);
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

    /// <summary>Asks the active metadata provider for a track's details and drops blank or denied tags and tags beyond the limit; null if no provider can do it.</summary>
    public async Task<TrackDetails?> GetTrackInfoAsync(string title, string artist, CancellationToken ct = default)
    {
        if (With(MetadataCapabilities.TrackInfo) is not { } p) return null;
        var details = await ProviderCaller.CallAsync(p, t => p.GetTrackInfoAsync(title, artist, t), ct: ct);
        return details == null ? null : details with
        {
            Tags = TagNames.Clean(details.Tags)
        };
    }

    /// <summary>MusicBrainz, the source of album version lengths; null while its plugin is off or older than 1.1.0, the first one with releases and lengths.</summary>
    public IMetadataProvider? LengthSource => _others().FirstOrDefault(p => p.Id == "musicbrainz" && p.Capabilities.HasFlag(MetadataCapabilities.Releases));

    /// <summary>The first source that knows new releases of an artist; null when none is on.</summary>
    public IMetadataProvider? ReleaseSource => With(MetadataCapabilities.Releases) ?? _others().FirstOrDefault(p => p.Capabilities.HasFlag(MetadataCapabilities.Releases));

    /// <summary>What <see cref="LengthSource"/> knows about a song.</summary>
    public Task<TrackDetails?> AskLengthAsync(string title, string artist, CancellationToken ct = default) =>
        LengthSource is { } p ? ProviderCaller.CallAsync(p, t => p.GetTrackInfoAsync(TrackNormalizer.CleanTitle(title), TrackNormalizer.ArtistOfChannel(artist), t), ct: ct) : Task.FromResult<TrackDetails?>(null);

    /// <summary>The album of this song, from the first source that knows one for the same artist and title.</summary>
    public async Task<string?> FindAlbumAsync(string title, string artist, CancellationToken ct = default)
    {
        var wantedTitle = TrackNormalizer.NormalizeForCompare(TrackNormalizer.CleanTitle(title));
        var wantedArtist = TrackNormalizer.NormalizeForCompare(TrackCollections.MainArtist(artist));
        if (wantedTitle.Length == 0 || wantedArtist.Length == 0) return null;

        var sources = (_provider() is { } active ? _others().Prepend(active) : _others()).Distinct()
            .Where(p => p.Capabilities.HasFlag(MetadataCapabilities.TrackInfo));
        foreach (var p in sources)
        {
            var d = await ProviderCaller.CallAsync(p, t => p.GetTrackInfoAsync(title, artist, t), ct: ct);
            if (string.IsNullOrWhiteSpace(d?.Album)) continue;
            // Search returns the closest hit, not "nothing": keep it only when it is the same song.
            var foundTitle = TrackNormalizer.NormalizeForCompare(TrackNormalizer.CleanTitle(d.Title));
            if (TrackNormalizer.NormalizeForCompare(d.Artist) == wantedArtist
                && (foundTitle.Contains(wantedTitle) || wantedTitle.Contains(foundTitle)) && foundTitle.Length > 0)
                return d.Album.Trim();
        }
        return null;
    }

    /// <summary>A biography shorter than this counts as a short description.</summary>
    internal const int ShortBioLength = 200;

    /// <summary>
    /// The active source first, then the other enabled ones for whatever it left empty (a photo, a bio, fans).
    /// Sources are asked together; <paramref name="onPartial"/> gets the merged answer each time one more source has
    /// answered, so a slow source never holds back the rest. Wikipedia is asked at the same time; its text is used while
    /// no source has a full biography, its photo while no source has one. An answer about a differently named artist is dropped: search APIs return the
    /// closest hit, not "nothing".
    /// </summary>
    public async Task<ArtistDetails?> GetArtistInfoAsync(string artist, CancellationToken ct = default, Action<ArtistDetails>? onPartial = null)
    {
        if (string.IsNullOrWhiteSpace(artist)) return null;
        artist = TrackNormalizer.ArtistOfChannel(artist); // songs from a YouTube channel can carry its name: "Crystal Castles official"
        var wanted = TrackNormalizer.NormalizeForCompare(artist); // "Beyonce" is "Beyoncé", "Елка" is "Ёлка"

        var calls = (_provider() is { } active ? _others().Prepend(active) : _others()).Distinct()
            .Where(p => p.Capabilities.HasFlag(MetadataCapabilities.ArtistInfo))
            .Select(p => ProviderCaller.CallAsync(p, t => p.GetArtistInfoAsync(artist, t), ct: ct))
            .ToList(); // kept in priority order: the active source wins a tie
        var wikipedia = _wikipedia?.Invoke(artist, ct) ?? Task.FromResult<ArtistDetails?>(null);
        var waiting = calls.Append<Task>(wikipedia).ToList();
        ArtistDetails? merged = null;
        while (waiting.Count > 0)
        {
            var done = await Task.WhenAny(waiting);
            await done; // passes on a cancel by the caller
            waiting.Remove(done);

            merged = Merge(calls.Select(c => c.IsCompletedSuccessfully ? Accept(c.Result, wanted) : null));
            // A one-line description ("American rapper", as MusicBrainz gives) is not a biography: Wikipedia wins when longer.
            var length = merged?.Bio?.Length ?? 0;
            if (wikipedia.IsCompletedSuccessfully && wikipedia.Result is { } wiki)
            {
                merged = WithPhotoOf(merged ?? new ArtistDetails(artist), wiki);
                if (length < ShortBioLength && wiki.Bio?.Length > length) merged = merged with { Bio = wiki.Bio };
            }
            if (merged != null && waiting.Count > 0) onPartial?.Invoke(merged);
        }
        return merged;
    }

    /// <summary>Fills a missing photo; it always comes together with its own credit.</summary>
    internal static ArtistDetails WithPhotoOf(ArtistDetails info, ArtistDetails? other) =>
        info.ImageUrl != null || other?.ImageUrl == null ? info
            : info with { ImageUrl = other.ImageUrl, ImageCredit = other.ImageCredit, ImagePage = other.ImagePage };

    private static ArtistDetails? Accept(ArtistDetails? found, string wanted)
    {
        if (found == null || TrackNormalizer.NormalizeForCompare(found.Name) != wanted) return null;
        return found.ImageUrl is { } url && (url.Length == 0 || url.Contains(LastFmNoPhoto)) ? found with { ImageUrl = null } : found;
    }

    private static ArtistDetails? Merge(IEnumerable<ArtistDetails?> inPriorityOrder)
    {
        ArtistDetails? merged = null;
        foreach (var found in inPriorityOrder)
        {
            if (found == null) continue;
            merged = merged == null ? found : WithPhotoOf(merged, found) with
            {
                Bio = string.IsNullOrWhiteSpace(merged.Bio) ? found.Bio : merged.Bio,
                Listeners = merged.Listeners ?? found.Listeners,
                SimilarArtists = merged.SimilarArtists.Count > 0 ? merged.SimilarArtists : found.SimilarArtists
            };
        }
        return merged;
    }
}
