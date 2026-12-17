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
    public string? Summary { get; init; }
    public long? Listeners { get; init; }
    public long? PlayCount { get; init; }
}

public sealed record ArtistDetails(string Name)
{
    public string? Bio { get; init; }
    public string? ImageUrl { get; init; }
    public long? Listeners { get; init; }
    public IReadOnlyList<string> SimilarArtists { get; init; } = Array.Empty<string>();
}
