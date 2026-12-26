using System;
using System.Collections.Generic;

namespace NullWave.Plugins.Contracts;

/// <summary>The track a request is about, as plain data (no app types cross the plugin boundary).</summary>
public sealed record TrackInfo(string Title, string Artist, string? Album = null, TimeSpan? Duration = null);

/// <summary>The best-matching canonical title and artist for a search.</summary>
public sealed record TrackMatch(string Title, string Artist);

public sealed record TrackDetails(string Title, string Artist)
{
    public IReadOnlyList<string> Tags { get; init; } = Array.Empty<string>();
    public string? AlbumArtUrl { get; init; }
    public string? Album { get; init; }
    /// <summary>The song's length. Since 1.4.</summary>
    public TimeSpan? Duration { get; init; }
    public string? Summary { get; init; }
    public long? Listeners { get; init; }
    public long? PlayCount { get; init; }
}

public sealed record ArtistDetails(string Name)
{
    public string? Bio { get; init; }
    public string? ImageUrl { get; init; }
    /// <summary>Author and licence of the picture, shown with it, e.g. "Jane Doe, CC BY-SA 4.0". Since 1.4.</summary>
    public string? ImageCredit { get; init; }
    /// <summary>The web page of the picture. Since 1.4.</summary>
    public string? ImagePage { get; init; }
    public long? Listeners { get; init; }
    public IReadOnlyList<string> SimilarArtists { get; init; } = Array.Empty<string>();
}


/// <summary>An artist a source found by name. Since 1.4.</summary>
/// <param name="Id">The source's own id, for <see cref="IMetadataProvider.GetReleasesAsync"/>.</param>
public sealed record ArtistHit(string Id, string Name)
{
    /// <summary>A few words that tell artists with one name apart, e.g. "US rapper".</summary>
    public string? About { get; init; }
}

/// <summary>Something an artist released. Since 1.4.</summary>
/// <param name="Date">The day it first came out: a new edition of an old album is not a new release.</param>
/// <param name="Kind">"album", "ep" or "single".</param>
public sealed record ReleaseInfo(string Id, string Title, DateOnly Date, string Kind)
{
    public string? CoverUrl { get; init; }
}
