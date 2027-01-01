using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using Serilog;

namespace NullWave.Services;

/// <param name="Found">By <see cref="SongFinder.Key"/>.</param>
/// <param name="Blocked">YouTube stopped answering; the rest was not searched.</param>
public sealed record SongFinds(IReadOnlyDictionary<string, SearchHit> Found, bool Blocked);

/// <summary>Finds songs of which only title and artist are known on YouTube. A missing song is better than a wrong one: a result with any word that is not explained is not taken.</summary>
public static partial class SongFinder
{
    private const int AtOnce = 3, FailuresInARow = 5;

    // Words that say nothing about the sound.
    [GeneratedRegex(@"\b(?:official|officiel|oficial|music|lyrics?|video|audio|hd|hq|uhd|4k|full|remaster(?:ed)?|upgrade|visuali[sz]er|explicit|clip|mv|m/v|\d{4}|(?:1080|720)p)\b|официальн\w*|клип|видео|аудио|текст|премьера", RegexOptions.IgnoreCase)]
    private static partial Regex Filler();

    [GeneratedRegex(@"[\(\[（【][^\)\]）】]*[\)\]）】]")]
    private static partial Regex Bracket();

    // Up to the next bracket or dash. "with" only as "(with Somebody)": elsewhere it belongs to the title.
    [GeneratedRegex(@"[\(\[]?\b(?:feat|ft|featuring)\b\.?\s.*?(?=\s[-–—|]\s|[\(\[\)\]]|$)|[\(\[](?-i:with\s)[^\)\]]*", RegexOptions.IgnoreCase)]
    private static partial Regex Guest();

    [GeneratedRegex(@"^(?:the|official)?|(?:real|official|music|band|vevo|channel|tv)*$")]
    private static partial Regex ChannelNoise();

    /// <summary>The same for a song in several playlists, whatever album they name.</summary>
    internal static string Key(M3uEntry song) => Plain(song.Artist ?? "") + "|" + Plain(song.Title ?? "");

    private static string Plain(string text) => TrackNormalizer.NormalizeForCompare(text);

    /// <summary>The hit comes from the artist's own channel.</summary>
    internal static bool IsTheirs(SearchHit hit, string artist)
    {
        string by = Plain(artist), channel = Plain(TrackNormalizer.ArtistOfChannel(hit.Uploader));
        return channel == by || (ChannelNoise().Replace(channel, "") is { Length: > 0 } name && name == ChannelNoise().Replace(by, ""));
    }

    /// <summary>The best result that is this very song, or null.</summary>
    internal static SearchHit? Best(string title, string artist, IEnumerable<SearchHit> hits)
    {
        title = SpotifyExport.PlainTitle(title);
        string song = Plain(title), by = Plain(artist);
        if (song.Length == 0 || by.Length == 0) return null;
        var versions = VersionPicker.VersionWords(title);
        var artistWords = VersionPicker.VersionWords(artist); // a band can be called "Live"
        var ownFiller = Filler().Matches($"{title} {artist}").Select(m => m.Value).ToHashSet(StringComparer.OrdinalIgnoreCase); // "1979"

        bool IsSong(SearchHit hit)
        {
            if (hit.Duration.TotalSeconds is < 45 or > 900) return false;
            var text = hit.Title.Normalize(NormalizationForm.FormKC); // fancy letters
            if (!VersionPicker.VersionWords(text).Except(artistWords).ToHashSet().SetEquals(versions.Except(artistWords))
                || VersionPicker.VersionWords(hit.Uploader).Except(artistWords).Any()) return false;
            text = Bracket().Replace(Guest().Replace(text, " "), m => Filler().Replace(m.Value, " "));
            var name = Plain(Filler().Replace(text, m => ownFiller.Contains(m.Value) ? m.Value : " "));
            return name == by + song || name == song + by || (name == song && IsTheirs(hit, artist));
        }

        return hits.Where(IsSong)
            .OrderByDescending(h => h.Uploader.EndsWith(" - Topic", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(h => IsTheirs(h, artist))
            .ThenByDescending(h => h.Title.Contains("audio", StringComparison.OrdinalIgnoreCase))
            .FirstOrDefault();
    }

    /// <summary>Searches every song once. Never throws for a cancel: what was found until then is the answer.</summary>
    public static async Task<SongFinds> FindAsync(IReadOnlyList<M3uEntry> songs, Func<string, CancellationToken, Task<SearchOutcome>> search, IProgress<int>? progress, CancellationToken ct)
    {
        var found = new ConcurrentDictionary<string, SearchHit>();
        int done = 0, failures = 0;
        var blocked = false;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        try
        {
            await Parallel.ForEachAsync(songs.DistinctBy(Key), new ParallelOptions { MaxDegreeOfParallelism = AtOnce, CancellationToken = stop.Token }, async (song, token) =>
            {
                if (stop.IsCancellationRequested) return; // the loop hears of a stop a moment later and starts more
                SearchOutcome outcome;
                try { outcome = await search($"{song.Artist} {song.Title}", token); }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    Log.Warning("[SongFinder] A search failed: {Error}", ex.GetType().Name);
                    outcome = new SearchOutcome([], true);
                }
                if (token.IsCancellationRequested) return;

                if (!outcome.Failed) Volatile.Write(ref failures, 0);
                else if (Interlocked.Increment(ref failures) >= FailuresInARow)
                {
                    blocked = true;
                    stop.Cancel();
                }
                if (Best(song.Title ?? "", song.Artist ?? "", outcome.Hits) is { } hit) found[Key(song)] = hit;
                progress?.Report(Interlocked.Increment(ref done));
            });
        }
        catch (OperationCanceledException) { }
        return new SongFinds(found, blocked);
    }
}
