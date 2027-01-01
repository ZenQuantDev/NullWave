using System;
using System.Collections.Generic;
using NullWave.Models;
using Serilog;

namespace NullWave.Services;

public partial class DatabaseService
{
    /// <summary>Saves one counted play. False when it failed; that is only logged, because history must never stop the music.</summary>
    public bool SavePlay(PlayRecord play)
    {
        try { lock (_dbLock) _db.Insert(play); return true; }
        catch (Exception ex) { Log.Warning(ex, "[DatabaseService] Could not save a play"); return false; }
    }

    /// <summary>Corrects how long a play was heard. An UPDATE, so a row cleared in the meantime does not come back.</summary>
    public void UpdatePlaySeconds(string playId, double seconds) =>
        ChangePlays("UPDATE Plays SET Seconds = ? WHERE Id = ?", seconds, playId);

    /// <summary>Notes the game that ran during a play.</summary>
    public void SetPlayGame(string playId, string gameId) =>
        ChangePlays("UPDATE Plays SET GameId = ? WHERE Id = ?", gameId, playId);

    /// <summary>Gives the plays of one song to another one (duplicates were merged).</summary>
    public void MovePlays(Guid from, Guid to) =>
        ChangePlays("UPDATE Plays SET TrackId = ? WHERE TrackId = ?", to.ToString(), from.ToString());

    /// <summary>Deletes the whole song history. False when that failed.</summary>
    public bool ClearPlays() => ChangePlays("DELETE FROM Plays");

    /// <summary>The plays that began between two moments (the start included, the end not), oldest first.</summary>
    public List<PlayRecord> GetPlays(DateTime fromUtc, DateTime toUtc)
    {
        try
        {
            lock (_dbLock)
                return _db.Query<PlayRecord>("SELECT * FROM Plays WHERE StartUtcMs >= ? AND StartUtcMs < ? ORDER BY StartUtcMs", UnixMs(fromUtc), UnixMs(toUtc));
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[DatabaseService] Could not read the song history");
            return new();
        }
    }

    private sealed class PlayCount
    {
        public string TrackId { get; set; } = "";
        public int Plays { get; set; }
        public int Days { get; set; }
    }

    /// <summary>How often and on how many days each song was played between two moments (the start included, the end not). Music only.</summary>
    public Dictionary<Guid, (int Plays, int Days)> CountPlays(DateTime fromUtc, DateTime toUtc)
    {
        var counts = new Dictionary<Guid, (int, int)>();
        try
        {
            List<PlayCount> rows;
            lock (_dbLock)
                rows = _db.Query<PlayCount>("SELECT TrackId, COUNT(*) AS Plays, COUNT(DISTINCT DayKey) AS Days FROM Plays WHERE Kind = 'Music' AND StartUtcMs >= ? AND StartUtcMs < ? GROUP BY TrackId",
                    UnixMs(fromUtc), UnixMs(toUtc));
            foreach (var row in rows)
                if (Guid.TryParse(row.TrackId, out var id)) counts[id] = (row.Plays, row.Days);
        }
        catch (Exception ex) { Log.Warning(ex, "[DatabaseService] Could not count the song history"); }
        return counts;
    }

    private bool ChangePlays(string sql, params object[] args)
    {
        try { lock (_dbLock) _db.Execute(sql, args); return true; }
        catch (Exception ex) { Log.Warning(ex, "[DatabaseService] Could not change the song history"); return false; }
    }

    private static long UnixMs(DateTime utc) => new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToUnixTimeMilliseconds();
}
