using System;
using System.Globalization;
using SQLite;

namespace NullWave.Models;

/// <summary>An artist whose new releases NullWave looks for.</summary>
[Table("FollowedArtists")]
public class FollowedArtistRecord
{
    /// <summary>TrackCollections.ArtistKey of the songs in the library.</summary>
    [PrimaryKey] public string ArtistKey { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>The provider's id of the artist, and the provider it belongs to.</summary>
    public string SourceId { get; set; } = "";
    public string Source { get; set; } = "";
    public long SinceUtcMs { get; set; }
    /// <summary>The last time the source answered.</summary>
    public long LastCheckedUtcMs { get; set; }
}

/// <summary>A new release that was found, kept so that it is shown once.</summary>
[Table("SeenReleases")]
public class SeenReleaseRecord
{
    [PrimaryKey] public string ReleaseId { get; set; } = "";
    [Indexed] public string ArtistKey { get; set; } = "";
    public string Artist { get; set; } = "";
    public string Title { get; set; } = "";
    /// <summary>"album", "ep" or "single".</summary>
    public string Kind { get; set; } = "";
    /// <summary>yyyy-MM-dd.</summary>
    public string Date { get; set; } = "";
    public string? CoverUrl { get; set; }
    /// <summary>A ReleaseState.</summary>
    public int State { get; set; }

    [Ignore] public DateOnly Day => DateOnly.TryParseExact(Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : default;
}
