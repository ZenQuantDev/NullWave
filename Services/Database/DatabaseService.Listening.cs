using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NullWave.Models;
using Serilog;

namespace NullWave.Services;

public partial class DatabaseService
{
    // Segments dated further ahead than this are held back (the clock was ahead when they were written).
    private static readonly TimeSpan FutureTolerance = TimeSpan.FromMinutes(5);

    /// <summary>Saves one stretch of listening. A failure is only logged: statistics must never stop the music.</summary>
    public void SaveListeningSegment(ListeningSegmentRecord segment)
    {
        try { lock (_dbLock) _db.InsertOrReplace(segment); }
        catch (Exception ex) { Log.Warning(ex, "[DatabaseService] Could not save a listening segment"); }
    }

    /// <summary>Measured seconds per day key. Future-dated segments stay stored but count for nothing.</summary>
    public Dictionary<DateOnly, double> GetListeningDays(DateTime nowUtc)
    {
        var limit = new DateTimeOffset(nowUtc + FutureTolerance, TimeSpan.Zero).ToUnixTimeMilliseconds();
        try
        {
            lock (_dbLock)
                return _db.Query<DayTotal>("SELECT DayKey, SUM(Seconds) AS Seconds FROM ListeningSegments WHERE StartUtcMs <= ? GROUP BY DayKey", limit)
                    .ToDictionary(r => DateOnly.ParseExact(r.DayKey, "yyyy-MM-dd", CultureInfo.InvariantCulture), r => r.Seconds);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[DatabaseService] Could not read listening days");
            return new();
        }
    }

    private class DayTotal
    {
        public string DayKey { get; set; } = "";
        public double Seconds { get; set; }
    }
}
