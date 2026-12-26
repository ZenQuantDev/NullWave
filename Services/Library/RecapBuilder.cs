using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NullWave.Helpers;
using NullWave.Models;

namespace NullWave.Services;

public sealed record RecapSong(string Title, string Artist, Guid? TrackId, int Plays, double Seconds);
public sealed record RecapArtist(string Name, int Plays, double Seconds, int Songs);

/// <summary>A year of music. <paramref name="TopSongs"/> holds up to 50, for the playlist; the page and the picture show the first five.</summary>
public sealed record Recap(int Year, DateOnly CountsFrom, double Seconds, int Days, IReadOnlyList<RecapSong> TopSongs, IReadOnlyList<RecapArtist> TopArtists,
    IReadOnlyDictionary<int, RecapSong> SongOfMonth, (DateOnly Day, double Seconds)? BusiestDay, int LongestStreak, RecapSong? Discovery, RecapSong? Comeback);

/// <summary>Turns the song history into the yearly recap. Only music counts.</summary>
public static class RecapBuilder
{
    public const int MinPlays = 50;
    private const int MonthPlays = 3, QuietDays = 90;

    private sealed record Play(DateOnly Day, string Song, double Seconds);
    private sealed record Song(string Title, string Artist, Track? Track);

    /// <summary>How many plays of music the year has.</summary>
    public static int CountMusic(int year, IReadOnlyList<PlayRecord> plays) => plays.Count(p => p.Kind == nameof(MediaType.Music) && p.DayKey.StartsWith($"{year}-", StringComparison.Ordinal));

    /// <param name="plays">All saved plays, also of earlier years: a comeback needs them.</param>
    /// <param name="streakDays">Seconds of listening per day; gives only the longest streak.</param>
    /// <returns>Null when the year has too few plays.</returns>
    public static Recap? Build(int year, IReadOnlyList<PlayRecord> plays, IReadOnlyDictionary<DateOnly, double> streakDays, Func<Guid, Track?> find)
    {
        // A song that still exists goes by its name of today, a removed one by its saved name; the same name is the same song.
        var songs = new Dictionary<string, Song>();
        var all = new List<Play>(plays.Count);
        foreach (var p in plays)
        {
            if (p.Kind != nameof(MediaType.Music) || !DateOnly.TryParseExact(p.DayKey, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)) continue;
            var track = Guid.TryParse(p.TrackId, out var id) ? find(id) : null;
            var song = new Song(track?.Title ?? p.Title, track?.Artist ?? p.Artist, track);
            var key = TrackNormalizer.IdentityKey(song.Title, song.Artist);
            if (!songs.TryGetValue(key, out var known) || (known.Track == null && track != null)) songs[key] = song;
            all.Add(new(day, key, p.Seconds));
        }

        var ofYear = all.Where(p => p.Day.Year == year).ToList();
        if (ofYear.Count < MinPlays) return null;

        RecapSong Sum(string key, IReadOnlyCollection<Play> of) => new(songs[key].Title, songs[key].Artist, songs[key].Track?.Id, of.Count, of.Sum(p => p.Seconds));
        List<RecapSong> Rank(IEnumerable<Play> of) => of.GroupBy(p => p.Song).Select(g => Sum(g.Key, g.ToList())).OrderByDescending(s => s.Plays).ThenByDescending(s => s.Seconds).ToList();

        var ranked = Rank(ofYear);
        var artists = ranked.Select(s => (Name: TrackCollections.MainArtist(s.Artist), Song: s)).Where(a => a.Name.Length > 0)
            .GroupBy(a => TrackNormalizer.NormalizeArtistKey(a.Name))
            .Select(g => new RecapArtist(g.First().Name, g.Sum(a => a.Song.Plays), g.Sum(a => a.Song.Seconds), g.Count()))
            .OrderByDescending(a => a.Plays).ThenByDescending(a => a.Seconds).Take(5).ToList();
        var months = ofYear.GroupBy(p => p.Day.Month).Select(g => (Month: g.Key, Best: Rank(g)[0])).Where(m => m.Best.Plays >= MonthPlays).ToDictionary(m => m.Month, m => m.Best);
        var days = ofYear.GroupBy(p => p.Day).Select(g => (Day: g.Key, Seconds: g.Sum(p => p.Seconds))).ToList();

        var first = all.Min(p => p.Day);
        var newYear = new DateOnly(year, 1, 1);
        return new Recap(year, first > newYear ? first : newYear, ofYear.Sum(p => p.Seconds), days.Count, ranked.Take(50).ToList(), artists, months,
            days.MaxBy(d => d.Seconds), LongestStreak(year, streakDays),
            ranked.FirstOrDefault(s => s.TrackId is { } id && find(id) is { } t && UtcTime.AsUtc(t.DateAdded).ToLocalTime().Year == year),
            Comeback(year, all, Sum));
    }

    // The song with the most plays after at least 90 days without one.
    private static RecapSong? Comeback(int year, List<Play> all, Func<string, IReadOnlyCollection<Play>, RecapSong> sum) =>
        all.GroupBy(p => p.Song).Select(g =>
        {
            var days = g.Select(p => p.Day).Distinct().Order().ToList();
            var back = days.Zip(days.Skip(1)).Where(d => d.Second.Year == year && d.Second.DayNumber - d.First.DayNumber >= QuietDays).Select(d => (DateOnly?)d.Second).FirstOrDefault();
            return back is { } day ? sum(g.Key, g.Where(p => p.Day >= day && p.Day.Year == year).ToList()) : null;
        }).OfType<RecapSong>().OrderByDescending(s => s.Plays).ThenByDescending(s => s.Seconds).FirstOrDefault();

    private static int LongestStreak(int year, IReadOnlyDictionary<DateOnly, double> streakDays)
    {
        var days = streakDays.Where(d => d.Key.Year == year).ToDictionary(d => d.Key, d => d.Value);
        return days.Count == 0 ? 0 : ListeningStreaks.Compute(days, days.Keys.Max().ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc), TimeZoneInfo.Utc).Longest;
    }
}
