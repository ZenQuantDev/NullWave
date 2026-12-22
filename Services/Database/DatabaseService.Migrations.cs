using System;
using System.Linq;
using NullWave.Helpers;
using NullWave.Models;
using SQLite;
using Serilog;

namespace NullWave.Services;

public partial class DatabaseService
{
    private void MigrateSchema()
    {
        lock (_dbLock)
        {
            try
            {
                int v = _db.ExecuteScalar<int>("PRAGMA user_version;");
                if (v == 0)
                {
                    v = DetectCurrentVersion();
                    if (v > 0)
                    {
                        _db.Execute($"PRAGMA user_version = {v};");
                        Log.Information("[DatabaseService] Detected existing legacy schema at version {Version}", v);
                    }
                }

                void Step(int target, string sql)
                {
                    if (v >= target) return;
                    try
                    {
                        _db.Execute(sql);
                    }
                    catch (SQLite.SQLiteException ex) when (ex.Message.Contains("duplicate column", StringComparison.OrdinalIgnoreCase))
                    {
                        // sqlite-net's CreateTable already added this column based on the TrackRecord model.
                        // Safe to ignore and bump the version.
                        Log.Debug("[DatabaseService] Migration {Target}: column already exists, skipping ALTER TABLE.", target);
                    }
                    v = target;
                    _db.Execute($"PRAGMA user_version = {target};");
                }

                Step(1, "ALTER TABLE Playlists ADD COLUMN CustomArtPath VARCHAR;");
                Step(2, "ALTER TABLE Tracks ADD COLUMN DurationMs INTEGER DEFAULT 0;");
                Step(3, "ALTER TABLE Tracks ADD COLUMN MediaType VARCHAR DEFAULT 'Music';");
                Step(4, "ALTER TABLE Tracks ADD COLUMN PlaybackPositionTicks INTEGER DEFAULT 0;");
                Step(5, "ALTER TABLE Tracks ADD COLUMN Album VARCHAR;");
                Step(6, "ALTER TABLE Tracks ADD COLUMN TrackNumber INTEGER DEFAULT 0;");
                Step(7, "ALTER TABLE PlaylistTracks ADD COLUMN DateAdded DATETIME;");

                if (v < 8)
                {
                    var repaired = _db.Execute("UPDATE Tracks SET MediaType = 'Music' WHERE MediaType = 'Radio' AND (FilePath IS NOT NULL OR Source IN ('YouTube', 'SoundCloud', 'Local', 'Spotify', 'LastFm'));");
                    if (repaired > 0) Log.Information("[DatabaseService] Migration 8: repaired {Count} misclassified Radio tracks", repaired);
                    v = 8;
                    _db.Execute("PRAGMA user_version = 8;");
                }


                Log.Information("[DatabaseService] Schema is at version {Version}", v);
            }
            catch (Exception ex) { Log.Warning(ex, "[DatabaseService] Schema migration check failed"); }
        }

        lock (_dbLock)
        {
            try
            {
                _db.RunInTransaction(() =>
                {
                    int ver = _db.ExecuteScalar<int>("PRAGMA user_version;");

                    if (ver < 9)
                    {
                        TokenizeStoredPaths();
                        _db.Execute("PRAGMA user_version = 9;");
                        ver = 9;
                        Log.Information("[DatabaseService] Migration 9: paths tokenized");
                    }

                    if (ver < 10)
                    {
                        int converted = 0;
                        foreach (var r in _db.Table<TrackRecord>().ToList())
                        {
                            if (!r.LastPlayed.HasValue) continue;
                            r.LastPlayed = LocalToUtc(r.LastPlayed.Value);
                            _db.Update(r);
                            converted++;
                        }
                        _db.Execute("PRAGMA user_version = 10;");
                        Log.Information("[DatabaseService] Migration 10: {Count} LastPlayed values local->UTC", converted);
                    }
                });
            }
            catch (Exception ex)
            {
                Log.Error(ex, "[DatabaseService] Data migration failed and was rolled back");
            }

            // Last: it moves user_version past 9 and 10, which would then be skipped.
            try
            {
                if (_db.ExecuteScalar<int>("PRAGMA user_version;") == 10)
                {
                    try { _db.Execute("ALTER TABLE Tracks ADD COLUMN IsOffline INTEGER DEFAULT 0;"); }
                    catch (SQLite.SQLiteException ex) when (ex.Message.Contains("duplicate column", StringComparison.OrdinalIgnoreCase)) { }
                    _db.Execute("PRAGMA user_version = 11;");
                }
            }
            catch (Exception ex) { Log.Warning(ex, "[DatabaseService] Schema migration 11 failed"); }

            // 0.6.5 took 0.6.4 libraries to 11 without step 9. Tokenizing again changes nothing where it already ran.
            // Their local-time LastPlayed values (step 10) stay: converting twice would shift the correct ones.
            try
            {
                if (_db.ExecuteScalar<int>("PRAGMA user_version;") == 11)
                    _db.RunInTransaction(() =>
                    {
                        TokenizeStoredPaths();
                        _db.Execute("PRAGMA user_version = 12;");
                    });
            }
            catch (Exception ex) { Log.Warning(ex, "[DatabaseService] Schema migration 12 failed"); }

            // 13: ContentHash, Fingerprint, AcoustId, MbRecordingId. CreateTable already added the columns and the index.
            try
            {
                if (_db.ExecuteScalar<int>("PRAGMA user_version;") == 12) _db.Execute("PRAGMA user_version = 13;");
            }
            catch (Exception ex) { Log.Warning(ex, "[DatabaseService] Schema migration 13 failed"); }
        }
    }

    private void TokenizeStoredPaths()
    {
        foreach (var r in _db.Table<TrackRecord>().ToList())
        {
            var f = PathHelper.Tokenize(r.FilePath);
            var a = PathHelper.Tokenize(r.AlbumArtPath);
            if (f == r.FilePath && a == r.AlbumArtPath) continue;
            r.FilePath = f;
            r.AlbumArtPath = a;
            SaveTrackRecord(r);
        }
        foreach (var p in _db.Table<PlaylistRecord>().ToList())
        {
            var art = PathHelper.Tokenize(p.CustomArtPath);
            if (art == p.CustomArtPath) continue;
            p.CustomArtPath = art;
            _db.InsertOrReplace(p);
        }
    }

    private static DateTime LocalToUtc(DateTime stored)
    {
        var local = DateTime.SpecifyKind(stored, DateTimeKind.Unspecified);
        if (TimeZoneInfo.Local.IsInvalidTime(local)) local = local.AddHours(1);
        return DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeToUtc(local, TimeZoneInfo.Local), DateTimeKind.Utc);
    }

    private int DetectCurrentVersion()
    {
        var trackCols = _db.Query<ColumnInfo>("PRAGMA table_info(Tracks);").Select(c => c.Name.ToLowerInvariant()).ToHashSet();
        var plCols = _db.Query<ColumnInfo>("PRAGMA table_info(Playlists);").Select(c => c.Name.ToLowerInvariant()).ToHashSet();
        var ptCols = _db.Query<ColumnInfo>("PRAGMA table_info(PlaylistTracks);").Select(c => c.Name.ToLowerInvariant()).ToHashSet();

        int version = 0;
        if (plCols.Contains("customartpath")) version = 1;
        if (trackCols.Contains("durationms")) version = 2;
        if (trackCols.Contains("mediatype")) version = 3;
        if (trackCols.Contains("playbackpositionticks")) version = 4;
        if (trackCols.Contains("album")) version = 5;
        if (trackCols.Contains("tracknumber")) version = 6;
        if (ptCols.Contains("dateadded")) version = 7;
        return version;
    }
    
    private class ColumnInfo
    {
        public string Name { get; set; } = "";
    }
}