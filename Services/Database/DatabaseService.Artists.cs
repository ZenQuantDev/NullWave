using System;
using System.Collections.Generic;
using NullWave.Models;
using Serilog;

namespace NullWave.Services;

public partial class DatabaseService
{
    public List<FollowedArtistRecord> GetFollowedArtists() => ReadArtists<FollowedArtistRecord>("SELECT * FROM FollowedArtists ORDER BY LastCheckedUtcMs, rowid");

    public void SaveFollowedArtist(FollowedArtistRecord artist) => RunInTransaction(() => _db.InsertOrReplace(artist));

    /// <summary>Stops following an artist and forgets the releases that were found.</summary>
    public void DeleteFollowedArtist(string artistKey) => RunInTransaction(() =>
    {
        _db.Execute("DELETE FROM SeenReleases WHERE ArtistKey = ?", artistKey);
        _db.Execute("DELETE FROM FollowedArtists WHERE ArtistKey = ?", artistKey);
    });

    public List<SeenReleaseRecord> GetSeenReleases() => ReadArtists<SeenReleaseRecord>("SELECT * FROM SeenReleases ORDER BY Date DESC, rowid");

    /// <summary>Saves an answer about one artist: the new releases, and when it came. Nothing when the artist is not followed any more, or as somebody else.</summary>
    public void SaveReleases(FollowedArtistRecord artist, IEnumerable<SeenReleaseRecord> found, long nowUtcMs) => RunInTransaction(() =>
    {
        if (_db.Execute("UPDATE FollowedArtists SET LastCheckedUtcMs = ? WHERE ArtistKey = ? AND SourceId = ?", nowUtcMs, artist.ArtistKey, artist.SourceId) == 0) return;
        foreach (var release in found) _db.Insert(release, "OR IGNORE");
    });

    public void SetReleaseState(string releaseId, int state) => RunInTransaction(() => _db.Execute("UPDATE SeenReleases SET State = ? WHERE ReleaseId = ?", state, releaseId));

    /// <summary>Forgets releases from before a day (yyyy-MM-dd): the source is not asked about them any more.</summary>
    public void DeleteReleasesBefore(string day) => RunInTransaction(() => _db.Execute("DELETE FROM SeenReleases WHERE Date < ?", day));

    private List<T> ReadArtists<T>(string sql, params object[] args) where T : new()
    {
        try { lock (_dbLock) return _db.Query<T>(sql, args); }
        catch (Exception ex) { Log.Warning("[DatabaseService] Could not read the followed artists: {Error}", ex.GetType().Name); return new(); }
    }
}
