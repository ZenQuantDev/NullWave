using System;
using System.Collections.Generic;
using System.Linq;
using NullWave.Helpers;
using NullWave.Models;
using SQLite;
using Serilog;

namespace NullWave.Services;

public partial class DatabaseService
{
    /// <summary>Saves a playlist and its track list.</summary>
    public void SavePlaylist(Playlist playlist)
    {
        lock (_dbLock)
        {
            try
            {
                _db.RunInTransaction(() => WritePlaylist(playlist));
            }
            catch (Exception ex)
            {
                Log.Error(ex, "[DatabaseService] Failed to save playlist {Name}", playlist.Name);
            }
        }
    }

    private void WritePlaylist(Playlist playlist)
    {
        var record = PlaylistRecord.FromPlaylist(playlist);
        _db.InsertOrReplace(record);
        var unread = LoadFailed ? RowsNeverShown(record.Id, playlist) : [];
        _db.Execute("DELETE FROM PlaylistTracks WHERE PlaylistId = ?", record.Id);

        int sortOrder = 0;
        foreach (var track in playlist.Tracks)
        {
            _db.Insert(new PlaylistTrackRecord
            {
                PlaylistId = record.Id,
                TrackId = track.Id.ToString(),
                SortOrder = sortOrder++,
                DateAdded = playlist.GetDateAdded(track.Id)
            });
        }
        foreach (var row in unread)
        {
            row.SortOrder = sortOrder++;
            _db.Insert(row);
        }
    }

    private readonly Dictionary<string, HashSet<string>> _shown = []; // per playlist, the songs its list in memory got

    /// <summary>With a library read in part, the list in memory misses songs; saving it must not drop them.</summary>
    private List<PlaylistTrackRecord> RowsNeverShown(string playlistId, Playlist playlist)
    {
        var rows = _db.Table<PlaylistTrackRecord>().Where(pt => pt.PlaylistId == playlistId).ToList();
        // A read can end short without an error; then nothing is rewritten.
        if (rows.Count < _db.ExecuteScalar<int>("SELECT COUNT(*) FROM PlaylistTracks WHERE PlaylistId = ?", playlistId))
            throw new InvalidOperationException("The playlist was read only in part.");
        if (!_shown.TryGetValue(playlistId, out var shown)) _shown[playlistId] = shown = [];
        var listed = playlist.Tracks.Select(t => t.Id.ToString()).ToHashSet();
        var unread = rows.Where(pt => !shown.Contains(pt.TrackId) && !listed.Contains(pt.TrackId)).OrderBy(pt => pt.SortOrder).ToList();
        shown.UnionWith(listed); // shown from now on: taking it out later is meant
        return unread;
    }

    private void RemovePlaylist(Guid id)
    {
        _db.Delete<PlaylistRecord>(id.ToString());
        _db.Execute("DELETE FROM PlaylistTracks WHERE PlaylistId = ?", id.ToString());
    }

    /// <summary>Loads all playlists in track order, matching tracks against the given library; tracks no longer in the library are skipped.</summary>
    public List<Playlist> LoadPlaylists(List<Track> entireLibrary)
    {
        var playlists = new List<Playlist>();
        lock (_dbLock)
        {
            try
            {
                var trackMap = entireLibrary.ToDictionary(t => t.Id.ToString());
                var rows = 0;

                foreach (var plRecord in _db.Table<PlaylistRecord>().ToList())
                {
                    var playlist = plRecord.ToPlaylist();

                    var ptRecords = _db.Table<PlaylistTrackRecord>()
                        .Where(pt => pt.PlaylistId == plRecord.Id)
                        .OrderBy(pt => pt.SortOrder)
                        .ToList();
                    rows += ptRecords.Count;

                    _shown[plRecord.Id] = ptRecords.Select(pt => pt.TrackId).Where(trackMap.ContainsKey).ToHashSet();

                    foreach (var pt in ptRecords)
                    {
                        if (trackMap.TryGetValue(pt.TrackId, out var track))
                        {
                            playlist.Tracks.Add(track);
                            playlist.TrackDateAdded[track.Id] = pt.DateAdded == default 
                                ? playlist.DateCreated 
                                : pt.DateAdded;
                        }
                    }

                    playlists.Add(playlist);
                }
                // As in LoadAll: a read error only shows as a short list.
                if (playlists.Count < _db.ExecuteScalar<int>("SELECT COUNT(*) FROM Playlists")
                    || rows < _db.ExecuteScalar<int>("SELECT COUNT(*) FROM PlaylistTracks WHERE PlaylistId IN (SELECT Id FROM Playlists)")) LoadFailed = true;
            }
            catch (Exception ex)
            {
                LoadFailed = true; // sync must not take the missing ones for deleted
                Log.Error(ex, "[DatabaseService] Failed to load playlists from database.");
            }
        }
        return playlists;
    }

    /// <summary>Saves or updates a playlist folder.</summary>
    public void SavePlaylistFolder(PlaylistFolder folder)
    {
        lock (_dbLock)
        {
            try
            {
                _db.InsertOrReplace(new PlaylistFolderRecord
                {
                    Id = folder.Id.ToString(),
                    Name = folder.Name,
                    CreatedAt = folder.DateCreated
                });
            }
            catch (Exception ex) { Log.Error(ex, "Failed to save playlist folder to database."); }
        }
    }

    /// <summary>Loads all playlist folders.</summary>
    public List<PlaylistFolder> LoadPlaylistFolders()
    {
        var folders = new List<PlaylistFolder>();
        lock (_dbLock)
        {
            try
            {
                foreach (var record in _db.Table<PlaylistFolderRecord>().ToList())
                {
                    folders.Add(new PlaylistFolder
                    {
                        Id = Guid.TryParse(record.Id, out var id) ? id : Guid.NewGuid(),
                        Name = record.Name,
                        DateCreated = record.CreatedAt
                    });
                }
            }
            catch (Exception ex) { Log.Error(ex, "Failed to load playlist folders from database."); }
        }
        return folders;
    }

    /// <summary>Deletes a folder record.</summary>
    public void DeletePlaylistFolder(Guid id)
    {
        lock (_dbLock)
        {
            try { _db.Delete<PlaylistFolderRecord>(id.ToString()); }
            catch (Exception ex) { Log.Error(ex, "Failed to delete playlist folder from database."); }
        }
    }

    /// <summary>Deletes a playlist and its track rows.</summary>
    public void DeletePlaylist(Guid id)
    {
        lock (_dbLock)
        {
            try
            {
                RemovePlaylist(id);
            }
            catch (Exception ex) { Log.Error(ex, "Failed to delete playlist from database."); }
        }
    }
}