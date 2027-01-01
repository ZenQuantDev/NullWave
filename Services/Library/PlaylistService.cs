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
    private readonly List<Playlist> _deleted = new(); // this session's, so Undo of a song or a merge reaches them too
    private readonly DatabaseService _db;

    /// <summary>(playlist, songs): taken out of one playlist, all at once. The player may be playing a sorted copy of it.</summary>
    public event Action<Guid, IReadOnlyCollection<Guid>>? TracksTakenOut;
    /// <summary>A playlist was saved or deleted.</summary>
    public event Action? Changed;
    /// <summary>Tracks were added to, or put back into, one playlist, all at once.</summary>
    public event Action<Guid, IReadOnlyCollection<Track>>? TracksPutIn;

    private void Save(Playlist playlist) { _db.SavePlaylist(playlist); Changed?.Invoke(); }
    private void Delete(Guid id) { _db.DeletePlaylist(id); Changed?.Invoke(); }

    /// <summary>Loads playlists and folders from the database, matching each playlist's tracks to the live library objects, and removes duplicate playlists.</summary>
    public PlaylistService(DatabaseService db, LibraryService library)
    {
        _db = db;
        _playlists = _db.LoadPlaylists(library.GetAll().ToList());
        _folders = _db.LoadPlaylistFolders();
        if (!_db.LoadFailed) Deduplicate(); // it saves and deletes: what could not be read would be lost
    }

    /// <summary>All playlists, read-only. Meant for the UI thread: the list is not locked.</summary>
    public IReadOnlyList<Playlist> GetAll() => _playlists.AsReadOnly();
    /// <summary>All playlist folders, read-only.</summary>
    public IReadOnlyList<PlaylistFolder> GetAllFolders() => _folders.AsReadOnly();

    /// <summary>Makes a new playlist (optionally inside a folder) and saves it. Names are not checked here; use <see cref="NameExists"/> first.</summary>
    public Playlist Create(string name, string? description = null, Guid? folderId = null)
    {
        var playlist = new Playlist { Name = name, Description = description, FolderId = folderId };
        _playlists.Add(playlist);
        Save(playlist);
        return playlist;
    }

    /// <summary>Makes a new playlist with these tracks in this order and saves it once. A track listed twice is kept once.</summary>
    public Playlist CreateFrom(string name, IEnumerable<Track> tracks, string? description = null, Guid? folderId = null)
    {
        var playlist = new Playlist { Name = name, Description = description, FolderId = folderId };
        foreach (var track in tracks.DistinctBy(t => t.Id))
        {
            playlist.Tracks.Add(track);
            playlist.TrackDateAdded[track.Id] = DateTime.UtcNow;
        }
        _playlists.Add(playlist);
        Save(playlist);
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

    /// <summary>Deletes a playlist but not its tracks. Unknown id: nothing happens.</summary>
    public void Remove(Guid id)
    {
        var playlist = _playlists.FirstOrDefault(p => p.Id == id);
        if (playlist != null)
        {
            _playlists.Remove(playlist);
            _deleted.Add(playlist);
            Delete(id);
        }
    }

    /// <summary>Deletes a folder. The playlists inside move out to the top level.</summary>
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
                Save(playlist);
            }
        }
    }

    /// <summary>The playlist with this id, or null.</summary>
    public Playlist? GetById(Guid id) => _playlists.FirstOrDefault(p => p.Id == id);
    public PlaylistFolder? GetFolderById(Guid id) => _folders.FirstOrDefault(f => f.Id == id);

    /// <summary>Persist metadata changes (rename, cover, folder move).</summary>
    public void UpdatePlaylist(Playlist playlist) => Save(playlist);

    /// <summary>NEW: persist folder metadata (expanded/collapsed state, name edits).</summary>
    public void UpdateFolder(PlaylistFolder folder) => _db.SavePlaylistFolder(folder);

    /// <summary>Appends a track and records when it was added. False if the playlist is unknown or already has the track.</summary>
    public bool AddTrack(Guid playlistId, Track track)
    {
        var playlist = GetById(playlistId);
        if (playlist == null) return false;
        if (playlist.Tracks.Any(t => t.Id == track.Id)) return false;

        playlist.Tracks.Add(track);
        // NEW: Track the exact time it was added to this specific playlist
        playlist.TrackDateAdded[track.Id] = DateTime.UtcNow;
        Save(playlist);
        TracksPutIn?.Invoke(playlistId, [track]);
        return true;
    }

    /// <summary>Appends the tracks the playlist does not have yet and saves it once. Returns how many were added.</summary>
    public int AddTracks(Guid playlistId, IEnumerable<Track> tracks)
    {
        if (GetById(playlistId) is not { } playlist) return 0;
        var known = playlist.Tracks.Select(t => t.Id).ToHashSet();
        var added = tracks.Where(t => known.Add(t.Id)).ToList();
        foreach (var track in added)
        {
            playlist.Tracks.Add(track);
            playlist.TrackDateAdded[track.Id] = DateTime.UtcNow;
        }
        if (added.Count > 0) Save(playlist);
        if (added.Count > 0) TracksPutIn?.Invoke(playlistId, added);
        return added.Count;
    }

    /// <summary>Takes several tracks out of one playlist and saves it once.</summary>
    public void RemoveTracks(Guid playlistId, IEnumerable<Guid> trackIds)
    {
        if (GetById(playlistId) is not { } playlist) return;
        var gone = trackIds.ToHashSet();
        for (var i = playlist.Tracks.Count - 1; i >= 0; i--)
        {
            if (!gone.Contains(playlist.Tracks[i].Id)) continue;
            playlist.TrackDateAdded.Remove(playlist.Tracks[i].Id);
            playlist.Tracks.RemoveAt(i);
        }
        Save(playlist);
        TracksTakenOut?.Invoke(playlistId, gone);
    }

    /// <summary>Takes one track out of one playlist. False if either is not found.</summary>
    public bool RemoveTrack(Guid playlistId, Guid trackId)
    {
        var playlist = GetById(playlistId);
        if (playlist == null) return false;

        var track = playlist.Tracks.FirstOrDefault(t => t.Id == trackId);
        if (track == null) return false;

        playlist.Tracks.Remove(track);
        playlist.TrackDateAdded.Remove(trackId); // Clean up dictionary
        Save(playlist);
        TracksTakenOut?.Invoke(playlistId, [trackId]);
        return true;
    }

    /// <summary>Moves tracks of a playlist next to <paramref name="target"/>; they keep their order among each other. False when nothing changes.</summary>
    public bool MoveTracks(Guid playlistId, IReadOnlyCollection<Track> moved, Track target, bool below)
    {
        var playlist = GetById(playlistId);
        if (playlist == null) return false;
        var block = playlist.Tracks.Where(moved.Contains).ToList();
        var order = playlist.Tracks.Where(t => !moved.Contains(t)).ToList();
        var at = order.IndexOf(target);
        if (block.Count == 0 || at < 0) return false;
        order.InsertRange(below ? at + 1 : at, block);
        if (order.SequenceEqual(playlist.Tracks)) return false;

        for (var i = 0; i < order.Count; i++)
            if (playlist.Tracks.IndexOf(order[i]) is var from && from != i) playlist.Tracks.Move(from, i);

        Save(playlist);
        return true;
    }

    /// <summary>Renames a playlist and saves. False if it does not exist.</summary>
    public bool Rename(Guid id, string newName)
    {
        var playlist = GetById(id);
        if (playlist == null) return false;
        playlist.Name = newName;
        Save(playlist);
        return true;
    }

    /// <summary>Renames a folder and saves. False if it does not exist.</summary>
    public bool RenameFolder(Guid id, string newName)
    {
        var folder = GetFolderById(id);
        if (folder == null) return false;
        folder.Name = newName;
        _db.SavePlaylistFolder(folder);
        return true;
    }

    /// <summary>Makes these playlists look like the ones of another own device; null = deleted. Nothing changes when <paramref name="save"/> throws.</summary>
    /// <param name="save">Writes the changed playlists and deletes the others, in one transaction with the rest of the sync.</param>
    public void UseSynced(IReadOnlyDictionary<Guid, Sync.SyncList?> lists, IReadOnlyDictionary<Guid, Track> library, Action<IReadOnlyCollection<Playlist>, IReadOnlyCollection<Guid>> save)
    {
        var changed = new List<(Playlist? Old, Playlist New)>();
        foreach (var (id, list) in lists)
        {
            if (list == null) continue;
            var old = GetById(id);
            var copy = new Playlist
            {
                Id = id, Name = list.Name, Description = list.Description, FolderId = old?.FolderId, CustomArtPath = old?.CustomArtPath, DateCreated = old?.DateCreated ?? DateTime.UtcNow,
                Tracks = new(list.Songs.Where(library.ContainsKey).Select(s => library[s])),
            };
            foreach (var track in copy.Tracks) copy.TrackDateAdded[track.Id] = old != null && old.Tracks.Contains(track) ? old.GetDateAdded(track.Id) : DateTime.UtcNow;
            changed.Add((old, copy));
        }
        var deleted = lists.Where(l => l.Value == null && GetById(l.Key) != null).Select(l => l.Key).ToList();
        save(changed.ConvertAll(c => c.New), deleted);
        if (changed.Count + deleted.Count == 0) return;

        foreach (var (old, now) in changed)
        {
            if (old == null) { _playlists.Add(now); continue; }
            (old.Name, old.Description, old.TrackDateAdded) = (now.Name, now.Description, now.TrackDateAdded);
            var gone = old.Tracks.Except(now.Tracks).ToList();
            foreach (var track in gone) old.Tracks.Remove(track);
            for (var i = 0; i < now.Tracks.Count; i++)
                if (old.Tracks.IndexOf(now.Tracks[i]) is var from && from < 0) old.Tracks.Insert(i, now.Tracks[i]);
                else if (from != i) old.Tracks.Move(from, i);
            TracksTakenOut?.Invoke(old.Id, gone.Select(t => t.Id).ToList());
        }
        foreach (var id in deleted)
        {
            _deleted.Add(GetById(id)!);
            _playlists.RemoveAll(p => p.Id == id);
        }
        Changed?.Invoke();
    }

    /// <summary>Puts a playlist in a folder, or back at the top level when folderId is null.</summary>
    public void MovePlaylistToFolder(Guid playlistId, Guid? folderId)
    {
        var playlist = GetById(playlistId);
        if (playlist != null)
        {
            playlist.FolderId = folderId;
            Save(playlist);
        }
    }

    /// <summary>True if a playlist already has this name (case ignored).</summary>
    public bool NameExists(string name) =>
        _playlists.Any(p => p.Name.Trim().Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>The name, or the name with a short code when a playlist has it already: two playlists with one name are merged at the next start.</summary>
    public string FreeName(string name) => NameExists(name = name.Trim()) ? $"{name} ({Guid.NewGuid().ToString()[..4]})" : name;

    /// <summary>Puts a deleted playlist back (for Undo). Ignored if it already exists.</summary>
    public void Restore(Playlist playlist)
    {
        if (_playlists.Any(p => p.Id == playlist.Id)) return;
        playlist.Name = FreeName(playlist.Name);
        _deleted.Remove(playlist);
        _playlists.Add(playlist);
        Save(playlist);
    }

    /// <summary>Puts a deleted folder back (for Undo) and moves its playlists into it again.</summary>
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
            if (pl != null) { pl.FolderId = folder.Id; Save(pl); }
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
                    Save(pl);
                }
                _folders.Remove(dup);
                _db.DeletePlaylistFolder(dup.Id);
                removedFolders++;
            }
        }

        // Playlists: keep the one with the most tracks; MERGE the rest instead of deleting.
        // Not with sync: a rename on another device can give two lists one name, and merging would delete one everywhere.
        foreach (var group in (_db.HasSync ? [] : _playlists)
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
                        keep.TrackDateAdded[track.Id] = dup.GetDateAdded(track.Id);
                        mergedTracks++;
                        mergedInGroup++;
                    }
                }
                
                _playlists.Remove(dup);
                Delete(dup.Id);
                removedPlaylists++;
            }
            
            if (mergedInGroup > 0)
            {
                Save(keep);
                Log.Information("[PlaylistService] Merged {Count} unique tracks from duplicate playlist '{Name}' into the primary copy.", mergedInGroup, keep.Name);
            }
        }

        if (removedFolders + removedPlaylists > 0)
            Log.Information(
                "[PlaylistService] Startup integrity sweep removed {Folders} duplicate folder(s) and {Playlists} duplicate playlist(s), merging {Tracks} orphaned tracks.",
                removedFolders, removedPlaylists, mergedTracks);
    }

    /// <summary>Where a track is in a playlist, so Undo can put it back there.</summary>
    public readonly record struct Place(Guid PlaylistId, int Index, DateTime Added);

    /// <summary>Where this track is: every playlist that has it, with its place and the date it was added.</summary>
    public List<Place> GetPlaces(Guid trackId) => GetPlaces([trackId])[trackId];

    /// <summary>The same for many tracks, going through each playlist only once.</summary>
    public Dictionary<Guid, List<Place>> GetPlaces(IReadOnlyCollection<Guid> trackIds)
    {
        var places = trackIds.Distinct().ToDictionary(id => id, _ => new List<Place>());
        foreach (var playlist in _playlists.Concat(_deleted))
            for (var i = 0; i < playlist.Tracks.Count; i++)
            {
                var id = playlist.Tracks[i].Id;
                if (places.TryGetValue(id, out var found) && (found.Count == 0 || found[^1].PlaylistId != playlist.Id))
                    found.Add(new Place(playlist.Id, i, playlist.GetDateAdded(id)));
            }
        return places;
    }

    /// <summary>Puts tracks back where they were in their playlists (Undo) and saves each changed playlist once; playlists that already have a track are skipped.</summary>
    public void RestoreTracks(IEnumerable<(Track Track, List<Place> Places)> items)
    {
        foreach (var group in items.SelectMany(i => i.Places.Select(place => (i.Track, Place: place))).GroupBy(x => x.Place.PlaylistId))
        {
            if ((GetById(group.Key) ?? _deleted.FirstOrDefault(p => p.Id == group.Key)) is not { } playlist) continue;
            var known = playlist.Tracks.Select(t => t.Id).ToHashSet();
            var back = new List<Track>();
            foreach (var (track, place) in group.OrderBy(x => x.Place.Index)) // from the top, so every place is right again when its turn comes
            {
                if (!known.Add(track.Id)) continue;
                playlist.Tracks.Insert(Math.Min(place.Index, playlist.Tracks.Count), track);
                playlist.TrackDateAdded[track.Id] = place.Added;
                back.Add(track);
            }
            if (_deleted.Contains(playlist)) continue;
            if (back.Count > 0) TracksPutIn?.Invoke(playlist.Id, back);
            Save(playlist);
        }
    }

    /// <summary>Puts <paramref name="kept"/> where a merged duplicate was, unless the playlist already has it.</summary>
    public void ReplaceTrack(Guid oldId, Track kept) => ApplyLibraryChanges([(oldId, kept)]);

    /// <summary>Removes the track from every playlist (used when a track is deleted). True if any playlist changed.</summary>
    public bool RemoveTrackFromAllPlaylists(Guid trackId) => ApplyLibraryChanges([(trackId, null)]);

    /// <summary>Applies merges (Kept is the song that stays) and removals (Kept is null) in their order, then saves each
    /// changed playlist once. True if any playlist changed.</summary>
    public bool ApplyLibraryChanges(IReadOnlyList<(Guid Id, Track? Kept)> changes)
    {
        var changed = new HashSet<Playlist>();
        foreach (var playlist in _playlists.Concat(_deleted))
        {
            var tracks = playlist.Tracks;
            var ids = tracks.Select(t => t.Id).ToHashSet();
            var gone = new HashSet<Guid>(); // taken out together: thousands of songs one by one froze the window for seconds
            void TakeOut()
            {
                for (var i = tracks.Count - 1; i >= 0 && gone.Count > 0; i--)
                    if (gone.Contains(tracks[i].Id)) tracks.RemoveAt(i);
                gone.Clear();
            }
            foreach (var (id, kept) in changes)
            {
                if (!ids.Contains(id)) continue;
                if (kept == null) gone.Add(id);
                else if (ids.Contains(kept.Id)) continue; // the removal that follows a merge drops the old one
                else
                {
                    TakeOut();
                    tracks[tracks.IndexOf(tracks.First(t => t.Id == id))] = kept;
                    ids.Add(kept.Id);
                    if (playlist.TrackDateAdded.TryGetValue(id, out var added)) playlist.TrackDateAdded[kept.Id] = added;
                }
                if (kept == null || !tracks.Any(t => t.Id == id)) ids.Remove(id); // listed twice: the other copy still has to go
                playlist.TrackDateAdded.Remove(id);
                changed.Add(playlist);
            }
            TakeOut();
        }
        foreach (var playlist in changed.Except(_deleted)) Save(playlist);
        return changed.Count > 0;
    }
}