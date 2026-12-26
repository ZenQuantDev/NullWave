using System;
using System.Collections.Generic;
using System.Linq;
using NullWave.Models;
using NullWave.Services.Sync;

namespace NullWave.Services;

/// <summary>What sync changes about one song.</summary>
public sealed record SyncedSong(Track Track, bool Favorite, int Plays, DateTime? LastPlayed);

public partial class DatabaseService
{
    /// <summary>The sync table; null when sync was never used here. Throws when it cannot be read.</summary>
    public SyncBook? LoadSync()
    {
        lock (_dbLock)
        {
            if (_db.Find<SyncDeviceRecord>(1) is not { } device) return null;
            static (string, Guid) Pair(string key) => (key[..key.IndexOf('|')], Guid.Parse(key.AsSpan(key.IndexOf('|') + 1)));
            return new SyncBook(device.Me, device.PlaysId, device.Counter)
            {
                Items = new(_db.Query<SyncItemRecord>("SELECT * FROM SyncItems").Select(r => KeyValuePair.Create(r.Key, new SyncItem(r.Value, r.Versions, r.AtUtcMs, r.Away)))),
                Plays = new(_db.Query<SyncPlayRecord>("SELECT * FROM SyncPlays").Select(r => KeyValuePair.Create((Guid.Parse(r.Key.AsSpan(0, r.Key.IndexOf('|'))), r.Key[(r.Key.IndexOf('|') + 1)..]), r.Count))),
                Links = new(_db.Query<SyncLinkRecord>("SELECT * FROM SyncLinks").Select(r => KeyValuePair.Create(Pair(r.Key), Guid.Parse(r.OurId)))),
                Questions = new(_db.Query<SyncQuestionRecord>("SELECT * FROM SyncQuestions").Select(r => KeyValuePair.Create(r.Id,
                    new SyncQuestion(r.Id, r.Key, r.Device, r.Value, r.Versions, r.AtUtcMs, r.AskedUtcMs, r.DecidedUtcMs)))),
            };
        }
    }

    /// <summary>Saves what changed in the table together with the playlists and songs that changed with it: all or nothing. Throws when it fails.</summary>
    /// <param name="all">The table starts over (a restored library): the old rows go.</param>
    public void SaveSync(SyncBook book, IReadOnlyCollection<Playlist> save, IReadOnlyCollection<Guid> delete, IReadOnlyCollection<SyncedSong> songs, bool all = false)
    {
        FlushWrites(); // a table that is ahead of the library would take the user's last change for undone
        lock (_dbLock)
            _db.RunInTransaction(() =>
            {
                if (all) foreach (var table in (string[])["SyncItems", "SyncPlays", "SyncLinks", "SyncQuestions"]) _db.Execute($"DELETE FROM {table}");
                _db.InsertOrReplace(new SyncDeviceRecord { Me = book.Me, PlaysId = book.PlaysId, Counter = book.Counter });

                Write(book.Items, k => k, (k, i) => new SyncItemRecord { Key = k, Value = i.Value, Versions = i.Versions, AtUtcMs = i.At, Away = i.Away });
                Write(book.Plays, k => $"{k.Song}|{k.Device}", (k, count) => new SyncPlayRecord { Key = $"{k.Song}|{k.Device}", Count = count });
                Write(book.Links, k => $"{k.Device}|{k.Theirs}", (k, ours) => new SyncLinkRecord { Key = $"{k.Device}|{k.Theirs}", OurId = ours.ToString() });
                Write(book.Questions, k => k, (k, q) => new SyncQuestionRecord { Id = k, Key = q.Key, Device = q.Device, Value = q.Value, Versions = q.Versions, AtUtcMs = q.At, AskedUtcMs = q.Asked, DecidedUtcMs = q.Decided });

                foreach (var playlist in save) WritePlaylist(playlist);
                foreach (var id in delete) RemovePlaylist(id);
                foreach (var song in songs)
                    _db.Execute("UPDATE Tracks SET IsFavorite = ?, PlayCount = ?, LastPlayed = ? WHERE Id = ?", song.Favorite, song.Plays, song.LastPlayed, song.Track.Id.ToString());

                void Write<TKey, TValue, TRecord>(SyncTable<TKey, TValue> table, Func<TKey, string> name, Func<TKey, TValue, TRecord> record) where TKey : notnull where TRecord : new()
                {
                    foreach (var key in all ? table.All().Select(r => r.Key) : table.Changed)
                        if (table.TryGetValue(key, out var value)) _db.InsertOrReplace(record(key, value)); else _db.Delete<TRecord>(name(key));
                }
            });
    }
}
