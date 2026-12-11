using System;
using System.Collections.Generic;
using System.Linq;
using NullWave.Models;
using Serilog;

namespace NullWave.Services;

public class PlaylistService
{
    private readonly List<Playlist> _playlists = new();
    private readonly List<PlaylistFolder> _folders = new();
    private readonly DatabaseService _db;

    public PlaylistService(DatabaseService db, LibraryService library)
    {
        _db = db;
        _playlists = _db.LoadPlaylists(library.GetAll().ToList());
        _folders = _db.LoadPlaylistFolders();
        Deduplicate();
    }

    public IReadOnlyList<Playlist> GetAll() => _playlists.AsReadOnly();
    public IReadOnlyList<PlaylistFolder> GetAllFolders() => _folders.AsReadOnly();

    public Playlist Create(string name, string? description = null, Guid? folderId = null)
    {
        var playlist = new Playlist { Name = name, Description = description, FolderId = folderId };
        _playlists.Add(playlist);
        _db.SavePlaylist(playlist);
        return playlist;
    }

    /// <summary>Idempotent: never creates a second folder with the same name.</summary>
    public PlaylistFolder CreateFolder(string name)
    {
        var existing = _folders.FirstOrDefault(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase));
        if (existing != null) return existing;

        var folder = new PlaylistFolder { Name = name };
        _folders.Add(folder);
        _db.SavePlaylistFolder(folder);
        return folder;
    }

    public void Remove(Guid id)
    {
        var playlist = _playlists.FirstOrDefault(p => p.Id == id);
        if (playlist != null)
        {
            _playlists.Remove(playlist);
            _db.DeletePlaylist(id);
        }
    }

    public void RemoveFolder(Guid id)
    {
        var folder = _folders.FirstOrDefault(f => f.Id == id);
        if (folder != null)
        {
            _folders.Remove(folder);
            _db.DeletePlaylistFolder(id);

            foreach (var playlist in _playlists.Where(p => p.FolderId == id).ToList())
            {
                playlist.FolderId = null;
                _db.SavePlaylist(playlist);
            }
        }
    }

    public Playlist? GetById(Guid id) => _playlists.FirstOrDefault(p => p.Id == id);
    public PlaylistFolder? GetFolderById(Guid id) => _folders.FirstOrDefault(f => f.Id == id);

    /// <summary>Persist metadata changes (rename, cover, folder move).</summary>
    public void UpdatePlaylist(Playlist playlist) => _db.SavePlaylist(playlist);

    /// <summary>NEW: persist folder metadata (expanded/collapsed state, name edits).</summary>
    public void UpdateFolder(PlaylistFolder folder) => _db.SavePlaylistFolder(folder);

    public bool AddTrack(Guid playlistId, Track track)
    {
        var playlist = GetById(playlistId);
        if (playlist == null) return false;
        if (playlist.Tracks.Any(t => t.Id == track.Id)) return false;

        playlist.Tracks.Add(track);
        // NEW: Track the exact time it was added to this specific playlist
        playlist.TrackDateAdded[track.Id] = DateTime.UtcNow;
        _db.SavePlaylist(playlist);
        return true;
    }

    public bool RemoveTrack(Guid playlistId, Guid trackId)
    {
        var playlist = GetById(playlistId);
        if (playlist == null) return false;

        var track = playlist.Tracks.FirstOrDefault(t => t.Id == trackId);
        if (track == null) return false;

        playlist.Tracks.Remove(track);
        playlist.TrackDateAdded.Remove(trackId); // Clean up dictionary
        _db.SavePlaylist(playlist);
        return true;
    }

    public bool MoveTrack(Guid playlistId, int fromIndex, int toIndex)
    {
        var playlist = GetById(playlistId);
        if (playlist == null) return false;
        if (fromIndex < 0 || toIndex < 0) return false;
        if (fromIndex >= playlist.Tracks.Count || toIndex >= playlist.Tracks.Count) return false;

        // UPDATED: Use ObservableCollection's native Move for single-operation UI updates
        playlist.Tracks.Move(fromIndex, toIndex);

        _db.SavePlaylist(playlist);
        return true;
    }

    public bool Rename(Guid id, string newName)
    {
        var playlist = GetById(id);
        if (playlist == null) return false;
        playlist.Name = newName;
        _db.SavePlaylist(playlist);
        return true;
    }

    public bool RenameFolder(Guid id, string newName)
    {
        var folder = GetFolderById(id);
        if (folder == null) return false;
        folder.Name = newName;
        _db.SavePlaylistFolder(folder);
        return true;
    }

    public void MovePlaylistToFolder(Guid playlistId, Guid? folderId)
    {
        var playlist = GetById(playlistId);
        if (playlist != null)
        {
            playlist.FolderId = folderId;
            _db.SavePlaylist(playlist);
        }
    }

    public int GetTrackCount(Guid id) => GetById(id)?.Tracks.Count ?? 0;

    public bool NameExists(string name) =>
        _playlists.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    public void Restore(Playlist playlist)
    {
        if (_playlists.Any(p => p.Id == playlist.Id)) return;
        _playlists.Add(playlist);
        _db.SavePlaylist(playlist);
    }

    public void RestoreFolder(PlaylistFolder folder, IEnumerable<Guid> memberPlaylistIds)
    {
        if (_folders.All(f => f.Id != folder.Id))
        {
            _folders.Add(folder);
            _db.SavePlaylistFolder(folder);
        }
        foreach (var id in memberPlaylistIds)
        {
            var pl = GetById(id);
            if (pl != null) { pl.FolderId = folder.Id; _db.SavePlaylist(pl); }
        }
    }

    /// <summary>
    /// One-time startup integrity sweep. Merges duplicate folders (re-homing their
    /// playlists into the kept folder) and deletes duplicate playlist rows, so a
    /// database written by older buggy boots heals itself permanently.
    /// </summary>
    internal void Deduplicate()
    {
        int removedFolders = 0, removedPlaylists = 0, mergedTracks = 0;

        // Folders: keep the one holding the most playlists; re-home the rest.
        foreach (var group in _folders
                     .GroupBy(f => f.Name.Trim().ToLowerInvariant())
                     .Where(g => g.Count() > 1)
                     .ToList())
        {
            var keep = group.OrderByDescending(f => _playlists.Count(p => p.FolderId == f.Id)).First();
            foreach (var dup in group.Where(f => f.Id != keep.Id).ToList())
            {
                foreach (var pl in _playlists.Where(p => p.FolderId == dup.Id).ToList())
                {
                    pl.FolderId = keep.Id;
                    _db.SavePlaylist(pl);
                }
                _folders.Remove(dup);
                _db.DeletePlaylistFolder(dup.Id);
                removedFolders++;
            }
        }

        // Playlists: keep the one with the most tracks; MERGE the rest instead of deleting.
        foreach (var group in _playlists
                     .GroupBy(p => p.Name.Trim().ToLowerInvariant())
                     .Where(g => g.Count() > 1)
                     .ToList())
        {
            var keep = group.OrderByDescending(p => p.Tracks.Count).First();
            int mergedInGroup = 0;
            foreach (var dup in group.Where(p => p.Id != keep.Id).ToList())
            {
                // 2.1 FIX: Merge unique tracks from the duplicate into the kept playlist
                foreach (var track in dup.Tracks)
                {
                    if (!keep.Tracks.Any(t => t.Id == track.Id))
                    {
                        keep.Tracks.Add(track);
                        if (dup.TrackDateAdded.TryGetValue(track.Id, out var dateAdded))
                            keep.TrackDateAdded[track.Id] = dateAdded;
                        mergedTracks++;
                    }
                }
                
                _playlists.Remove(dup);
                _db.DeletePlaylist(dup.Id);
                removedPlaylists++;
            }
            
            if (mergedInGroup > 0)
            {
                _db.SavePlaylist(keep);
                Log.Information("[PlaylistService] Merged {Count} unique tracks from duplicate playlist '{Name}' into the primary copy.", mergedInGroup, keep.Name);
            }
        }

        if (removedFolders + removedPlaylists > 0)
            Log.Information(
                "[PlaylistService] Startup integrity sweep removed {Folders} duplicate folder(s) and {Playlists} duplicate playlist(s), merging {Tracks} orphaned tracks.",
                removedFolders, removedPlaylists, mergedTracks);
    }

    public List<Guid> GetPlaylistIdsContaining(Guid trackId) =>
        _playlists.Where(p => p.Tracks.Any(t => t.Id == trackId)).Select(p => p.Id).ToList();

    public void AddTrackToPlaylists(Track track, IEnumerable<Guid> playlistIds)
    {
        foreach (var id in playlistIds) AddTrack(id, track);
    }

    /// <summary>Puts <paramref name="kept"/> where a merged duplicate was, unless the playlist already has it.</summary>
    public void ReplaceTrack(Guid oldId, Track kept)
    {
        foreach (var playlist in _playlists)
        {
            if (playlist.Tracks.FirstOrDefault(t => t.Id == oldId) is not { } old) continue;
            if (playlist.Tracks.Any(t => t.Id == kept.Id)) continue;
            playlist.Tracks[playlist.Tracks.IndexOf(old)] = kept;
            if (playlist.TrackDateAdded.TryGetValue(oldId, out var added)) playlist.TrackDateAdded[kept.Id] = added;
            playlist.TrackDateAdded.Remove(oldId);
            _db.SavePlaylist(playlist);
        }
    }

    public bool RemoveTrackFromAllPlaylists(Guid trackId)
    {
        var removed = false;
        foreach (var playlist in _playlists)
        {
            var track = playlist.Tracks.FirstOrDefault(t => t.Id == trackId);
            if (track != null)
            {
                playlist.Tracks.Remove(track);
                playlist.TrackDateAdded.Remove(trackId);
                _db.SavePlaylist(playlist);
                removed = true;
            }
        }
        return removed;
    }
}