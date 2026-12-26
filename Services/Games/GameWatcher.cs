using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NullWave.Helpers;
using NullWave.Models;
using Serilog;

namespace NullWave.Services;

/// <summary>Music for a game that just started. PlaylistId: the user's own choice, which comes first. Mix: the learned one, empty while there is none.</summary>
public sealed record GameOffer(string GameId, string GameName, Guid? PlaylistId, IReadOnlyList<Track> Mix, bool Start);

/// <summary>Looks every 30 seconds which game runs and offers its music once per start. Off or hidden: no timer and nothing is read.</summary>
public sealed class GameWatcher(IGameDetector detector, DatabaseService db, LibraryService library, PreferencesService prefs, Func<bool> isPlaying, TimeProvider clock) : IDisposable
{
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(30);
    /// <summary>So many looks without the game, and it has ended. Fewer are a launcher or a restart.</summary>
    private const int EndedAfter = 4;

    private readonly object _lock = new();
    private ITimer? _timer;
    private string? _running;   // the game an offer was thought about
    private string? _new;       // seen once; the second look makes it the running one
    private int _missing;

    /// <summary>Raised on a background thread.</summary>
    public event Action<GameOffer>? Offered;

    private bool IsOn => DevMode.ShowFutureFeatures && prefs.Current.GameMusic;

    /// <summary>Starts or stops the looks after the setting changed.</summary>
    public void Update()
    {
        lock (_lock)
        {
            if (IsOn == (_timer != null)) return;
            _timer?.Dispose();
            _timer = IsOn ? clock.CreateTimer(_ => Look(), null, Pause, Pause) : null;
            (_running, _new, _missing) = (null, null, 0);
        }
    }

    public void Dispose()
    {
        lock (_lock) { _timer?.Dispose(); _timer = null; }
    }

    /// <summary>The id of the game that runs now, for the song history. Asked when a play counts, so a play after the game never belongs to it.</summary>
    public string? CurrentId() => IsOn ? Detect()?.Id : null;

    private RunningGame? Detect()
    {
        try { return detector.Current(); }
        catch (Exception ex) { Log.Debug("[Games] Could not look: {Error}", ex.GetType().Name); return null; }
    }

    private void Look()
    {
        GameOffer? offer;
        lock (_lock)
        {
            if (_timer == null || !IsOn) return;
            var game = Detect();
            if (game != null && game.Id == _running) { (_new, _missing) = (null, 0); return; }
            if (_running != null && ++_missing >= EndedAfter) (_running, _missing) = (null, 0);
            if (game == null || game.Id != _new) { _new = game?.Id; return; }
            (_running, _new, _missing) = (game.Id, null, 0);
            offer = Started(game);
        }
        if (offer != null) Offered?.Invoke(offer);
    }

    private GameOffer? Started(RunningGame game)
    {
        var record = db.GetGame(game.Id) ?? new GameRecord { Id = game.Id };
        record.Name = game.Name;
        record.LastSeenUtcMs = clock.GetUtcNow().ToUnixTimeMilliseconds();
        db.SaveGame(record);
        if (record.Never || isPlaying()) return null;
        var (songs, days) = db.GetGamePlays(game.Id);
        var byId = library.GetAll().ToDictionary(t => t.Id);
        var mix = GameMix.Make(songs, days, id => byId.GetValueOrDefault(id), (int)clock.GetUtcNow().ToUnixTimeSeconds());
        Guid? chosen = Guid.TryParse(record.PlaylistId, out var playlist) ? playlist : null;
        return mix == null && chosen == null ? null : new(game.Id, game.Name, chosen, mix ?? [], record.StartByItself);
    }
}
