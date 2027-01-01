using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;

namespace NullWave.Services;

public partial class LibraryService
{
    public void SaveListeningSegment(ListeningSegmentRecord segment) => _db.SaveListeningSegment(segment);

    /// <summary>Seconds of listening per calendar day.</summary>
    public Dictionary<DateOnly, double> GetListeningDays() => _db.GetListeningDays(DateTime.UtcNow);

    /// <summary>How many days in a row music was played, up to today.</summary>
    public ListeningStreaks.Result GetListeningStreak() => ListeningStreaks.Compute(GetListeningDays(), DateTime.UtcNow);

    /// <summary>The id of the game that runs now. Null: nobody looks for games.</summary>
    public Func<string?>? CurrentGame { get; set; }

    private string? SavePlay(Track track, DateTime startUtc, double seconds)
    {
        if (_prefs?.Current.SongHistoryEnabled == false) return null;
        var play = new PlayRecord
        {
            Id = Guid.NewGuid().ToString(),
            TrackId = track.Id.ToString(),
            Title = track.Title,
            Artist = track.Artist,
            StartUtcMs = new DateTimeOffset(startUtc).ToUnixTimeMilliseconds(),
            Seconds = seconds,
            DayKey = ListeningStreaks.DayKey(startUtc, TimeZoneInfo.Local).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Kind = track.MediaType.ToString(),
        };
        if (!_db.SavePlay(play)) return null;
        // Beside the player: on Linux this reads the list of all running programs.
        if (CurrentGame is { } game) GameNoted = Task.Run(() => { if (game() is { } id) _db.SetPlayGame(play.Id, id); });
        return play.Id;
    }

    /// <summary>Done when the last saved play knows its game.</summary>
    internal Task GameNoted { get; private set; } = Task.CompletedTask;

    /// <summary>Corrects how long a saved play was heard, once the song has ended.</summary>
    public void UpdatePlaySeconds(string playId, double seconds) => _db.UpdatePlaySeconds(playId, seconds);

    /// <summary>How often and on how many days each song was played between two moments (the start included, the end not). Music only.</summary>
    public IReadOnlyDictionary<Guid, (int Plays, int Days)> CountPlays(DateTime fromUtc, DateTime toUtc) => _db.CountPlays(fromUtc, toUtc);

    /// <summary>The whole song history, oldest first.</summary>
    public List<PlayRecord> GetPlays() => _db.GetPlays(DateTime.UnixEpoch, DateTime.MaxValue);

    /// <summary>Deletes the song history; songs and their play counts stay. False when that failed.</summary>
    public bool ClearPlays() => _db.ClearPlays();
}
