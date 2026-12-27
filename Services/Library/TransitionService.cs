using System;
using System.Collections.Generic;
using System.Linq;
using NullWave.Helpers;
using NullWave.Models;

namespace NullWave.Services;

/// <summary>How a song goes into the next one.</summary>
/// <param name="FromEnd">The moment in the first song where it is silent.</param>
/// <param name="ToStart">Where the next song starts.</param>
/// <param name="Fade">How long both are heard, before <paramref name="FromEnd"/>.</param>
public sealed record Transition(TimeSpan FromEnd, TimeSpan ToStart, TimeSpan Fade);

/// <summary>The transitions the user set between two songs. Kept in memory: the player asks several times a second.</summary>
public sealed class TransitionService
{
    public const double MinFadeSeconds = AudioSettings.GaplessSeconds, MaxFadeSeconds = 12;
    private const double SameLengthSeconds = 1;

    private readonly DatabaseService _db;
    private readonly object _lock = new();
    private readonly Dictionary<(Guid From, Guid To), TransitionRecord> _pairs;
    private readonly Dictionary<(Guid From, Guid To), TransitionRecord> _removed = []; // with a song, for Undo

    /// <summary>A transition was set, removed, or went to another song. Can come on any thread.</summary>
    public event Action? Changed;

    public TransitionService(DatabaseService db, LibraryService library)
    {
        _db = db;
        _pairs = db.GetTransitions().ToDictionary(r => (Guid.Parse(r.FromId), Guid.Parse(r.ToId)));
        library.TrackMerged += (old, kept) => Replace(old, kept.Id);
        library.TrackRemovedFromLibrary += (_, id) => Replace(id, null);
        library.TracksRestored += _ => BringBack(library);
    }

    /// <summary>Null when there is none, one of the files changed since, or the feature is hidden.</summary>
    public Transition? Find(Track from, Track to) =>
        DevMode.ShowFutureFeatures && Saved(from, to) is { } r && Fits(r, from, to) ? new(Ms(r.FromEndMs), Ms(r.ToStartMs), Ms(r.FadeMs)) : null;

    /// <summary>There is one, but a file has another length now, so it is not used.</summary>
    public bool IsOutdated(Track from, Track to) => Saved(from, to) is { } r && !Fits(r, from, to);

    /// <summary>The song goes into some other song in the user's own way.</summary>
    public bool StartsAt(Track from)
    {
        if (!DevMode.ShowFutureFeatures) return false;
        lock (_lock) return _pairs.Keys.Any(k => k.From == from.Id);
    }

    public void Save(Track from, Track to, Transition t)
    {
        t = Limit(t, from.Duration, to.Duration);
        var record = Record(from.Id, to.Id, new TransitionRecord
        {
            FromEndMs = Ms(t.FromEnd), ToStartMs = Ms(t.ToStart), FadeMs = Ms(t.Fade),
            FromLengthMs = Ms(from.Duration), ToLengthMs = Ms(to.Duration),
        });
        lock (_lock)
        {
            _db.ChangeTransitions([], [record]);
            _pairs[(from.Id, to.Id)] = record;
        }
        Changed?.Invoke();
    }

    public void Remove(Track from, Track to)
    {
        lock (_lock)
        {
            if (!_pairs.TryGetValue((from.Id, to.Id), out var record)) return;
            _db.ChangeTransitions([record.Key], []);
            _pairs.Remove((from.Id, to.Id));
        }
        Changed?.Invoke();
    }

    /// <summary>Values the player can keep: both songs are there for the whole overlap, and the second one is still heard after it.</summary>
    public static Transition Limit(Transition t, TimeSpan from, TimeSpan to)
    {
        var fade = Math.Clamp(t.Fade.TotalSeconds, MinFadeSeconds, Math.Max(MinFadeSeconds, Math.Min(MaxFadeSeconds, Math.Min(from.TotalSeconds, to.TotalSeconds) / 2)));
        var end = Math.Clamp(t.FromEnd.TotalSeconds, fade, Math.Max(fade, from.TotalSeconds));
        var start = Math.Clamp(t.ToStart.TotalSeconds, 0, Math.Max(0, to.TotalSeconds - 2 * fade));
        return new(TimeSpan.FromSeconds(end), TimeSpan.FromSeconds(start), TimeSpan.FromSeconds(fade));
    }

    // A song left the library (kept null) or was merged into another one, whose own transitions win.
    private void Replace(Guid old, Guid? kept)
    {
        lock (_lock)
        {
            var gone = _pairs.Where(p => p.Key.From == old || p.Key.To == old).ToList();
            if (gone.Count == 0) return;
            foreach (var (pair, _) in gone) _pairs.Remove(pair);
            var moved = new List<TransitionRecord>();
            foreach (var (pair, record) in gone)
            {
                if (kept is not { } id) { _removed[pair] = record; continue; }
                var (from, to) = (pair.From == old ? id : pair.From, pair.To == old ? id : pair.To);
                var copy = Record(from, to, record);
                if (from != to && _pairs.TryAdd((from, to), copy)) moved.Add(copy);
            }
            _db.ChangeTransitions(gone.Select(p => p.Value.Key).ToList(), moved);
        }
        Changed?.Invoke();
    }

    private void BringBack(LibraryService library)
    {
        lock (_lock)
        {
            var have = library.GetAll().Select(t => t.Id).ToHashSet();
            var back = _removed.Where(p => have.Contains(p.Key.From) && have.Contains(p.Key.To)).ToList();
            if (back.Count == 0) return;
            foreach (var (pair, _) in back) _removed.Remove(pair);
            var added = back.Where(p => _pairs.TryAdd(p.Key, p.Value)).Select(p => p.Value).ToList();
            _db.ChangeTransitions([], added);
        }
        Changed?.Invoke();
    }

    private TransitionRecord? Saved(Track from, Track to) { lock (_lock) return _pairs.GetValueOrDefault((from.Id, to.Id)); }

    private static bool Fits(TransitionRecord r, Track from, Track to) =>
        Math.Abs(from.Duration.TotalMilliseconds - r.FromLengthMs) <= SameLengthSeconds * 1000
        && Math.Abs(to.Duration.TotalMilliseconds - r.ToLengthMs) <= SameLengthSeconds * 1000;

    private static TransitionRecord Record(Guid from, Guid to, TransitionRecord values) => new()
    {
        Key = $"{from}>{to}", FromId = from.ToString(), ToId = to.ToString(),
        FromEndMs = values.FromEndMs, ToStartMs = values.ToStartMs, FadeMs = values.FadeMs,
        FromLengthMs = values.FromLengthMs, ToLengthMs = values.ToLengthMs,
    };

    private static TimeSpan Ms(long ms) => TimeSpan.FromMilliseconds(ms);
    private static long Ms(TimeSpan t) => (long)Math.Round(t.TotalMilliseconds);
}
