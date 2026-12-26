using System;
using System.Collections.Generic;
using NullWave.Models;
using Serilog;

namespace NullWave.Services;

public partial class DatabaseService
{
    public List<FollowedListRecord> GetFollowedLists() => ReadFollow<FollowedListRecord>("SELECT * FROM FollowedLists ORDER BY rowid");

    /// <summary>The songs of a followed list, in the order they were first seen.</summary>
    public List<FollowedItemRecord> GetFollowedItems(string followId) => ReadFollow<FollowedItemRecord>("SELECT * FROM FollowedItems WHERE FollowId = ? ORDER BY rowid", followId);

    /// <summary>Saves a followed list and the given songs of it in one transaction; other songs stay as they are.</summary>
    public void SaveFollow(FollowedListRecord list, IEnumerable<FollowedItemRecord> items) => RunInTransaction(() =>
    {
        // Not InsertOrReplace: that gives a new rowid, and the order would be lost.
        if (_db.Update(list) == 0) _db.Insert(list);
        foreach (var item in items)
            if (_db.Update(item) == 0) _db.Insert(item);
    });

    public void DeleteFollow(string followId) => RunInTransaction(() =>
    {
        _db.Execute("DELETE FROM FollowedItems WHERE FollowId = ?", followId);
        _db.Execute("DELETE FROM FollowedLists WHERE Id = ?", followId);
    });

    private List<T> ReadFollow<T>(string sql, params object[] args) where T : new()
    {
        try { lock (_dbLock) return _db.Query<T>(sql, args); }
        catch (Exception ex) { Log.Warning(ex, "[DatabaseService] Could not read the followed playlists"); return new(); }
    }
}
