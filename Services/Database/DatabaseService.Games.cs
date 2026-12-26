using System;
using System.Collections.Generic;
using System.Linq;
using NullWave.Models;
using Serilog;

namespace NullWave.Services;

public partial class DatabaseService
{
    /// <summary>The games NullWave has seen, the last one first.</summary>
    public List<GameRecord> GetGames() => ReadGames<GameRecord>("SELECT * FROM Games ORDER BY LastSeenUtcMs DESC");

    public GameRecord? GetGame(string id) => ReadGames<GameRecord>("SELECT * FROM Games WHERE Id = ?", id).FirstOrDefault();

    public void SaveGame(GameRecord game)
    {
        try { lock (_dbLock) _db.InsertOrReplace(game); }
        catch (Exception ex) { Log.Warning("[DatabaseService] Could not save a game: {Error}", ex.GetType().Name); }
    }

    /// <summary>What was played during a game: each song with its plays, and the number of different days. Music only.</summary>
    public (IReadOnlyList<(Guid TrackId, int Plays)> Songs, int Days) GetGamePlays(string gameId)
    {
        const string During = "FROM Plays WHERE Kind = 'Music' AND GameId = ?";
        var songs = ReadGames<PlayCount>($"SELECT TrackId, COUNT(*) AS Plays {During} GROUP BY TrackId", gameId);
        var days = ReadGames<PlayCount>($"SELECT COUNT(DISTINCT DayKey) AS Days {During}", gameId);
        return (songs.Where(s => Guid.TryParse(s.TrackId, out _)).Select(s => (Guid.Parse(s.TrackId), s.Plays)).ToList(), days.FirstOrDefault()?.Days ?? 0);
    }

    /// <summary>Forgets the game and the choices for it. The plays stay in the history, without the game.</summary>
    public void ForgetGame(string gameId) => RunInTransaction(() =>
    {
        _db.Execute("UPDATE Plays SET GameId = NULL WHERE GameId = ?", gameId);
        _db.Execute("DELETE FROM Games WHERE Id = ?", gameId);
    });

    private List<T> ReadGames<T>(string sql, params object[] args) where T : new()
    {
        try { lock (_dbLock) return _db.Query<T>(sql, args); }
        catch (Exception ex) { Log.Warning("[DatabaseService] Could not read the games: {Error}", ex.GetType().Name); return new(); }
    }
}
