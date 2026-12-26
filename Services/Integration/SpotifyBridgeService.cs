using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using NullWave.Helpers;
using Serilog;

namespace NullWave.Services;

public class SpotifyBridgeResult
{
    public string SpotifyTitle  { get; init; } = string.Empty;
    public string SpotifyArtist { get; init; } = string.Empty;
    public string YouTubeUrl    { get; init; } = string.Empty;
    public string YouTubeTitle  { get; init; } = string.Empty;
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

        var (ytUrl, ytTitle) = await SearchYouTubeAsync(title, artist);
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
        return page.Kind is SpotifyPageKind.Album or SpotifyPageKind.Playlist ? new() { IsList = true } : new() { SpotifyTitle = page.Title, SpotifyArtist = page.Artist };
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

    private async Task<(string Url, string Title)> SearchYouTubeAsync(string title, string artist)
    {
        var ytDlpResult = await SearchViaYtDlpAsync(title, artist);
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

    private static async Task<(string Url, string Title)> SearchViaYtDlpAsync(string title, string artist)
    {
        try
        {
            var query = $"ytsearch1:{title} {artist} official audio";
            var args = new List<string> { "--no-download", "--print", "id", "--print", "title" };
            var proxyEnv = YtDlpArgs.AppendNetworkArgs(args, PreferencesService.Shared.Current);
            args.Add("--"); // the query is never read as an option
            args.Add(query);
            var result = await ProcessRunner.RunAsync(
                "yt-dlp",
                args,
                timeout: TimeSpan.FromSeconds(15),
                resolveViaPath: true,
                environment: proxyEnv);

            if (result.ExitCode != 0) return (string.Empty, string.Empty);

            var lines = result.StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (lines.Length >= 2)
                return ($"https://www.youtube.com/watch?v={lines[0]}", lines[1]);

            return (string.Empty, string.Empty);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[SpotifyBridge] yt-dlp search fallback failed");
            return (string.Empty, string.Empty);
        }
    }
}