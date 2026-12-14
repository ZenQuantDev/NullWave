using System;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;

namespace NullWave.Services.Integration;

/// <summary>
/// Keyless artist biography from Wikipedia, used when no metadata provider has one (a refused Last.fm key, for example).
/// One search call returns the intro text of the best pages; <see cref="Pick"/> takes the page only when its title is the
/// artist's name and its text talks about music, so "NF" does not give the page of a football league.
/// </summary>
public static partial class WikipediaBio
{
    private static readonly HttpClient Http = NewClient();

    private static HttpClient NewClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("NullWave/0.6 (open-source music player)"); // Wikimedia asks for a descriptive agent
        return c;
    }

    [GeneratedRegex(@"\b(singer|rapper|musician|band|vocalist|songwriter|composer|producer|DJ|duo|group|artist|pianist|guitarist|певец|певица|рэпер|музыкант|группа|композитор|исполнитель|дуэт|диджей|продюсер)\b", RegexOptions.IgnoreCase)]
    private static partial Regex MusicWords();

    [GeneratedRegex(@"\s*\([^)]*\)\s*$")]
    private static partial Regex Parenthetical();

    private static bool HasCyrillic(string s) => s.Any(c => c is >= 'Ѐ' and <= 'ӿ');

    /// <summary>The intro paragraph of the artist's Wikipedia page, or null when there is no clear match or the call fails.</summary>
    public static async Task<string?> FetchAsync(string artist, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(artist)) return null;
        var lang = HasCyrillic(artist) ? "ru" : "en";
        // Exact titles, not a search: a search ranks albums and discographies above the artist's own page.
        var titles = string.Join("|", new[] { "", " (band)", " (singer)", " (rapper)", " (musician)", " (musical group)", " (duo)" }.Select(s => artist.Trim() + s));
        var url = $"https://{lang}.wikipedia.org/w/api.php?action=query&format=json&redirects=1&titles={Uri.EscapeDataString(titles)}"
            + "&prop=extracts&exintro=1&explaintext=1&exsentences=4&exlimit=max";
        try
        {
            using var response = await Http.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode) return null;
            var bio = Pick(await response.Content.ReadAsStringAsync(ct), artist);
            return bio == null ? null : $"{bio}\n\n(Wikipedia)";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException) { return null; }
    }

    /// <summary>Takes the page whose title (without a "(singer)" tail) is the artist and whose text mentions music.</summary>
    internal static string? Pick(string json, string artist)
    {
        var wanted = TrackNormalizer.NormalizeForCompare(artist);
        if (wanted.Length == 0) return null;
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("query", out var q) || !q.TryGetProperty("pages", out var pages)) return null;
        string? best = null;
        var bestRank = int.MaxValue;
        foreach (var page in pages.EnumerateObject().Select(p => p.Value))
        {
            var title = page.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";
            var extract = page.TryGetProperty("extract", out var e) ? e.GetString()?.Trim() ?? "" : "";
            if (extract.Length == 0 || TrackNormalizer.NormalizeForCompare(Parenthetical().Replace(title, "")) != wanted) continue;
            if (!MusicWords().IsMatch(extract) || extract.Contains("may refer to", StringComparison.OrdinalIgnoreCase)) continue;
            var rank = Parenthetical().IsMatch(title) ? 1 : 0; // the plain title is the main page when it is about music
            if (rank >= bestRank) continue;
            bestRank = rank;
            best = extract.Length > 900 ? extract[..900].TrimEnd() + "…" : extract;
        }
        return best;
    }
}
