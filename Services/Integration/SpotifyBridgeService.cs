using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using Serilog;

namespace NullWave.Services;

public class SpotifyBridgeResult
{
    public string SpotifyTitle  { get; init; } = string.Empty;
    public string SpotifyArtist { get; init; } = string.Empty;
    public string YouTubeUrl    { get; init; } = string.Empty;
    public string YouTubeTitle  { get; init; } = string.Empty;
    /// <summary>The length of the song on Spotify; 0 when its page does not say.</summary>
    public int    Seconds       { get; init; }
    public bool   Found         { get; init; }
    /// <summary>The link leads to an album or a playlist, not to one song.</summary>
    public bool   IsList        { get; init; }
}

public class SpotifyBridgeService
{
    internal static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private readonly ConfigService _config;

    static SpotifyBridgeService()
    {
        Http.DefaultRequestHeaders.Add("User-Agent", AppVersionInfo.UserAgent); // under a browser's name Spotify sends a page without title and artist
    }

    public SpotifyBridgeService(ConfigService config)
    {
        _config = config;
    }

    /// <summary>Reads title and artist from a Spotify link's page and tries to find the same song on another source; Found is false when the page gives no title.</summary>
    public async Task<SpotifyBridgeResult> BridgeAsync(string spotifyUrl)
    {
        var page = await FetchSpotifyMetaAsync(spotifyUrl);
        if (page.IsList) return page;
        var (title, artist) = (page.SpotifyTitle, page.SpotifyArtist);
        if (string.IsNullOrEmpty(title))
        {
            Log.Warning("[SpotifyBridge] Could not extract metadata from {Url}", spotifyUrl);
            return new SpotifyBridgeResult { Found = false };
        }

        Log.Information("[SpotifyBridge] Spotify metadata: {Title} by {Artist}", title, artist);

        var (ytUrl, ytTitle) = await SearchYouTubeAsync(title, artist, page.Seconds);
        if (string.IsNullOrEmpty(ytUrl))
        {
            Log.Warning("[SpotifyBridge] No YouTube match for {Title} by {Artist}", title, artist);
            return new SpotifyBridgeResult { SpotifyTitle = title, SpotifyArtist = artist, Found = false };
        }

        Log.Information("[SpotifyBridge] YouTube match: {YtTitle} → {YtUrl}", ytTitle, ytUrl);
        return new SpotifyBridgeResult { SpotifyTitle = title, SpotifyArtist = artist, YouTubeUrl = ytUrl, YouTubeTitle = ytTitle, Found = true };
    }

    internal static SpotifyBridgeResult ReadPage(string html)
    {
        var page = SpotifyPageParser.Parse(html);
        return page.Kind is SpotifyPageKind.Album or SpotifyPageKind.Playlist ? new() { IsList = true } : new() { SpotifyTitle = page.Title, SpotifyArtist = page.Artist, Seconds = page.DurationSeconds };
    }

    private static async Task<SpotifyBridgeResult> FetchSpotifyMetaAsync(string spotifyUrl)
    {
        try
        {
            var cleanUrl = SpotifyPageParser.CleanUrl(spotifyUrl);
            return ReadPage(await Http.GetStringAsync(cleanUrl));
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[SpotifyBridge] Page fetch failed for {Url}", spotifyUrl);
            return new SpotifyBridgeResult();
        }
    }

    private async Task<(string Url, string Title)> SearchYouTubeAsync(string title, string artist, int seconds)
    {
        var ytDlpResult = await SearchViaYtDlpAsync(title, artist, seconds);
        if (!string.IsNullOrEmpty(ytDlpResult.Url)) return ytDlpResult;

        var apiKey = _config.GetYouTubeApiKey();
        if (!string.IsNullOrEmpty(apiKey))
        {
            var apiResult = await SearchViaApiAsync(title, artist, apiKey);
            if (!string.IsNullOrEmpty(apiResult.Url)) return apiResult;
        }

        return (string.Empty, string.Empty);
    }

    private async Task<(string Url, string Title)> SearchViaApiAsync(string title, string artist, string apiKey)
    {
        try
        {
            var query = Uri.EscapeDataString($"{title} {artist} official audio");
            var url   = $"https://www.googleapis.com/youtube/v3/search?part=snippet&q={query}&type=video&maxResults=1&key={apiKey}";
            var json = await Http.GetStringAsync(url);
            using var doc = JsonDocument.Parse(json);
            var items = doc.RootElement.GetProperty("items");
            if (items.GetArrayLength() == 0) return (string.Empty, string.Empty);

            var item     = items[0];
            var videoId  = item.GetProperty("id").GetProperty("videoId").GetString() ?? string.Empty;
            var vidTitle = item.GetProperty("snippet").GetProperty("title").GetString() ?? string.Empty;
            return ($"https://www.youtube.com/watch?v={videoId}", vidTitle);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[SpotifyBridge] YouTube API search failed");
            return (string.Empty, string.Empty);
        }
    }

    private static async Task<(string Url, string Title)> SearchViaYtDlpAsync(string title, string artist, int seconds)
    {
        try
        {
            var found = await OnlineSearch.RunAsync(TrackSource.YouTube, $"{title} {artist} official audio", CancellationToken.None);
            return BestMatch(found.Hits, seconds, title, artist) is { } hit ? (hit.Url, hit.Title) : (string.Empty, string.Empty);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[SpotifyBridge] yt-dlp search failed");
            return (string.Empty, string.Empty);
        }
    }

    /// <summary>The first result that is about as long as the song and the same version of it, else the closest one: the very first can be a long mix or a remix.</summary>
    internal static SearchHit? BestMatch(IReadOnlyList<SearchHit> hits, int seconds, string title, string artist) =>
        hits.MinBy(h => (seconds <= 0 ? 0 : Math.Max(30, Math.Abs(h.Duration.TotalSeconds - seconds))) + (IsOtherVersion(h.Title, title, artist) ? 60 : 0)); // another version counts like a minute too much

    private static bool IsOtherVersion(string hit, string title, string artist)
    {
        var (found, wanted) = (VersionPicker.VersionWords(hit), VersionPicker.VersionWords(title));
        return wanted.Except(found).Any() || found.Except(wanted).Except(VersionPicker.VersionWords(artist)).Any(); // a band can be called "Live"
    }
}
