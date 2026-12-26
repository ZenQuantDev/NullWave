using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using NullWave.Helpers;

namespace NullWave.Services;

/// <summary>Decides whether a song's file is a longer version (the music video) of its album version, and which search results can be the album version.</summary>
public static partial class VersionPicker
{
    public static readonly TimeSpan MinExtra = TimeSpan.FromSeconds(15), LengthGap = TimeSpan.FromSeconds(3);

    [GeneratedRegex(@"\b(?:live|remix|mix|edit|version|karaoke|cover|instrumental|acoustic|sped[\s-]*up|slowed|reverb|nightcore|8d|extended|demo|reprise|mashup|bootleg|ремикс|кавер|караоке|концерт)\b", RegexOptions.IgnoreCase)]
    private static partial Regex VersionWord();

    [GeneratedRegex(@"\b(?:album|original|single|studio)\s+(?:version|mix)\b", RegexOptions.IgnoreCase)]
    private static partial Regex SameVersion();

    // Brackets, or what follows a dash: elsewhere such a word belongs to the title ("Live Forever").
    [GeneratedRegex(@"[\(\[（【][^\)\]）】]*[\)\]）】]?|\s[-–—]\s.*$")]
    private static partial Regex Addition();

    /// <summary>True for "Song (Live)" or "Song - Remix": the user has exactly this version on purpose.</summary>
    public static bool NamesVersion(string title) => Additions(title).Any(a => Words(a) > 0);

    /// <summary>The parts of a title in brackets and after a dash.</summary>
    internal static IEnumerable<string> Additions(string title) => Addition().Matches(title).Select(m => m.Value);

    private static int Words(string text) => VersionWord().Count(SameVersion().Replace(text, ""));

    /// <summary>The words in a title that can name another version, in lower case.</summary>
    internal static HashSet<string> VersionWords(string text) => [.. VersionWord().Matches(SameVersion().Replace(text, "")).Select(m => m.Value.ToLowerInvariant())];

    [GeneratedRegex(@"\s*[\(\[]?\b(?:feat|ft|featuring)\b\.?\s[^\)\]]*[\)\]]?", RegexOptions.IgnoreCase)]
    private static partial Regex Guest();

    private static string Bare(string title) => TrackNormalizer.NormalizeForCompare(TrackNormalizer.CleanTitle(Guest().Replace(title, "")));

    /// <summary>A search answers with the closest hit, not with "nothing": title and artist must be the same.</summary>
    internal static bool IsSameSong(Track song, TrackDetails? found)
    {
        if (found == null || Bare(song.Title) is not { Length: > 0 } title || Bare(found.Title) != title) return false;
        static string Main(string artist) => TrackNormalizer.NormalizeForCompare(TrackCollections.MainArtist(TrackNormalizer.ArtistOfChannel(artist)));
        return Main(song.Artist) is { Length: > 0 } artist && Main(found.Artist) == artist;
    }

    /// <summary>The album version's length when this song's file is a longer version of it, else null.</summary>
    public static TimeSpan? AlbumLength(Track song, TrackDetails? found) =>
        found?.Duration is { } length && length > TimeSpan.Zero && song.Duration - length >= MinExtra && !NamesVersion(song.Title) && IsSameSong(song, found) ? length : null;

    /// <summary>Hits that can be the album version, best first.</summary>
    public static IReadOnlyList<SearchHit> Candidates(Track song, TimeSpan albumLength, IEnumerable<SearchHit> hits)
    {
        var title = Bare(song.Title);
        var own = Words(song.Title);
        var artist = song.Artist ?? "";
        var artistWords = VersionWords(artist); // a band can be called "Live"
        return hits
            .Where(h => (h.Duration - albumLength).Duration() <= LengthGap && Words(h.Title) <= own
                && TrackNormalizer.NormalizeForCompare(h.Title).Contains(title) && !IsLinkOf(song, h)
                && !VersionWords(h.Uploader).Except(artistWords).Any()) // "Someone Acoustic"
            .OrderByDescending(h => h.Uploader.EndsWith(" - Topic", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(h => SongFinder.IsTheirs(h, artist))
            .ThenByDescending(h => h.Title.Contains("official audio", StringComparison.OrdinalIgnoreCase))
            .ThenBy(h => (h.Duration - albumLength).Duration())
            .ToList();
    }

    // One video has several addresses (youtu.be/…, watch?v=…&list=…): compare its id.
    private static bool IsLinkOf(Track song, SearchHit hit) =>
        song.Url == hit.Url || (hit.Url.Split("v=") is [_, var id] && song.Url?.Contains(id, StringComparison.Ordinal) == true);

    /// <summary>The songs worth asking about: a file from YouTube whose title names no version.</summary>
    public static bool CanCheck(Track song) => song is { IsMusic: true, Source: TrackSource.YouTube } && song.Duration > TimeSpan.Zero && !NamesVersion(song.Title);

    /// <summary>Counts the songs whose file is longer than their album version, and those the source does not know.</summary>
    public static async Task<(int Videos, int Unknown)> CountAsync(IReadOnlyList<Track> songs, Func<string, string, CancellationToken, Task<TrackDetails?>> ask, IProgress<int>? progress, CancellationToken ct)
    {
        int videos = 0, unknown = 0, done = 0;
        foreach (var song in songs.Where(CanCheck))
        {
            ct.ThrowIfCancellationRequested();
            var found = await ask(song.Title, song.Artist, ct);
            if (found?.Duration == null || !IsSameSong(song, found)) unknown++;
            else if (AlbumLength(song, found) != null) videos++;
            done++;
            progress?.Report(done);
        }
        return (videos, unknown);
    }
}
