using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Plugins.Contracts;
using Serilog;

namespace NullWave.Services.Integration;

/// <summary>
/// Keyless artist biography and photo from Wikipedia, used when no metadata provider has them (a refused Last.fm key, for example).
/// One call returns the intro text and picture of the possible pages; <see cref="Pick"/> takes the page only when its title is the
/// artist's name and it is about music, so "NF" does not give the page of a football league. A photo comes only with its author and licence.
/// </summary>
public static partial class WikipediaBio
{
    private static readonly HttpClient Http = NewClient();

    private static HttpClient NewClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd(AppVersionInfo.UserAgent); // Wikimedia allows 200 requests a minute with an address in it, else 10
        return c;
    }

    [GeneratedRegex(@"\b(singer|rapper|musician|band|vocalist|songwriter|composer|producer|DJ|duo|group|artist|pianist|guitarist|певец|певица|рэпер|музыкант|группа|композитор|исполнитель|дуэт|диджей|продюсер)\b", RegexOptions.IgnoreCase)]
    private static partial Regex MusicWords();

    [GeneratedRegex(@"\s*\([^)]*\)\s*$")]
    private static partial Regex Parenthetical();

    // A logo or a signature is not a photo; svg and gif are drawings.
    [GeneratedRegex(@"\.(svg|gif)$|logo|signature|wordmark|[_\s-]sig\b", RegexOptions.IgnoreCase)]
    private static partial Regex Drawing();

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex HtmlTag();

    private static readonly string[] English = ["", " (band)", " (singer)", " (rapper)", " (musician)", " (musical group)", " (duo)"];
    private static readonly string[] Russian = ["", " (группа)", " (певец)", " (певица)", " (рэпер)", " (музыкант)"];
    private const int MaxAuthor = 80;

    internal sealed record WikiPage(string Bio, string? PhotoFile, string? PhotoUrl);

    private static bool HasCyrillic(string s) => s.Any(c => c is >= 'Ѐ' and <= 'ӿ');

    /// <summary>The intro paragraph and the photo of the artist's Wikipedia page, or null when there is no clear match or the call fails.</summary>
    public static async Task<ArtistDetails?> FetchAsync(string artist, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(artist)) return null;
        var (lang, tails) = HasCyrillic(artist) ? ("ru", Russian) : ("en", English);
        // Exact titles, not a search: a search ranks albums and discographies above the artist's own page.
        var titles = string.Join("|", tails.Select(s => artist.Trim() + s));
        var url = $"https://{lang}.wikipedia.org/w/api.php?action=query&format=json&redirects=1&titles={Uri.EscapeDataString(titles)}"
            + "&prop=extracts%7Cpageimages&exintro=1&explaintext=1&exsentences=4&exlimit=max"
            + "&piprop=name%7Cthumbnail&pithumbsize=500&pilicense=free&pilimit=max";
        try
        {
            using var response = await Http.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode) return null;
            if (Pick(await response.Content.ReadAsStringAsync(ct), artist) is not { } page) return null;
            var found = new ArtistDetails(artist) { Bio = $"{page.Bio}\n\n(Wikipedia)" };
            return page.PhotoFile is { } file && await FetchCreditAsync(file, ct) is { } credit
                ? found with { ImageUrl = page.PhotoUrl, ImageCredit = credit.Credit, ImagePage = credit.Page }
                : found;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            if (!ct.IsCancellationRequested) Log.Debug("[Wikipedia] No answer: {Error}", ex.GetType().Name);
            return null;
        }
    }

    // Its own time limit and errors: the text must not wait long for the credit, or be lost with it.
    private static async Task<(string Credit, string Page)?> FetchCreditAsync(string file, CancellationToken ct)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromSeconds(4));
        try
        {
            using var response = await Http.GetAsync("https://commons.wikimedia.org/w/api.php?action=query&format=json&prop=imageinfo&iiprop=extmetadata%7Curl"
                + $"&iiextmetadatafilter=Artist%7CLicenseShortName&titles={Uri.EscapeDataString("File:" + file)}", limit.Token);
            return response.IsSuccessStatusCode ? ReadCredit(await response.Content.ReadAsStringAsync(limit.Token)) : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            if (!ct.IsCancellationRequested) Log.Debug("[Wikipedia] No answer: {Error}", ex.GetType().Name);
            return null;
        }
    }

    /// <summary>"Jane Doe, CC BY-SA 4.0" and the photo's page; null without a licence.</summary>
    internal static (string Credit, string Page)? ReadCredit(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("query", out var q) || !q.TryGetProperty("pages", out var pages)) return null;
        foreach (var page in pages.EnumerateObject().Select(p => p.Value))
        {
            if (!page.TryGetProperty("imageinfo", out var infos) || infos.GetArrayLength() == 0 || !infos[0].TryGetProperty("extmetadata", out var meta)) continue;
            string Text(string name) => meta.TryGetProperty(name, out var m) && m.TryGetProperty("value", out var v) && v.ValueKind == JsonValueKind.String
                ? string.Join(' ', WebUtility.HtmlDecode(HtmlTag().Replace(v.GetString()!, " ")).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)) : "";
            var address = infos[0].TryGetProperty("descriptionurl", out var d) ? d.GetString() : null;
            var (author, licence) = (Text("Artist"), Text("LicenseShortName"));
            if (licence.Length == 0 || address?.StartsWith("https://commons.wikimedia.org/", StringComparison.Ordinal) != true) return null;
            if (author.Length > MaxAuthor) author = author[..MaxAuthor] + "…";
            return (author.Length == 0 ? licence : $"{author}, {licence}", address);
        }
        return null;
    }

    /// <summary>Takes the page whose title (without a "(singer)" tail) is the artist and whose title or text mentions music.</summary>
    internal static WikiPage? Pick(string json, string artist)
    {
        var wanted = TrackNormalizer.NormalizeForCompare(artist);
        if (wanted.Length == 0) return null;
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("query", out var q) || !q.TryGetProperty("pages", out var pages)) return null;
        WikiPage? best = null;
        var bestRank = int.MaxValue;
        foreach (var page in pages.EnumerateObject().Select(p => p.Value))
        {
            var title = page.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";
            var extract = page.TryGetProperty("extract", out var e) ? e.GetString()?.Trim() ?? "" : "";
            if (extract.Length == 0 || TrackNormalizer.NormalizeForCompare(Parenthetical().Replace(title, "")) != wanted) continue;
            if (!(MusicWords().IsMatch(title) || MusicWords().IsMatch(extract)) || extract.Contains("may refer to", StringComparison.OrdinalIgnoreCase)) continue;
            var rank = Parenthetical().IsMatch(title) ? 1 : 0; // the plain title is the main page when it is about music
            if (rank >= bestRank) continue;
            bestRank = rank;
            var file = page.TryGetProperty("pageimage", out var f) ? f.GetString() : null;
            var photo = page.TryGetProperty("thumbnail", out var th) && th.TryGetProperty("source", out var s) ? s.GetString()?.Split('?')[0] : null; // the rest only counts visits
            var isPhoto = file != null && photo != null && !Drawing().IsMatch(file);
            best = new WikiPage(extract.Length > 900 ? extract[..900].TrimEnd() + "…" : extract, isPhoto ? file : null, isPhoto ? photo : null);
        }
        return best;
    }
}
