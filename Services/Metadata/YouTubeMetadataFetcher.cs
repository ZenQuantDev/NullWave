using System;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml;
using NullWave.Helpers;
using Serilog;

namespace NullWave.Services.Metadata;

public partial class YouTubeMetadataFetcher
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(8) };
    private readonly Func<string> _getApiKey; // asked each time: the key can be saved while NullWave runs

    public YouTubeMetadataFetcher(Func<string> getApiKey) { _getApiKey = getApiKey; }

    /// <summary>Title, channel, cover and length of one YouTube video. A playlist link gives empty values.</summary>
    public async Task<(string Title, string Artist, string? ThumbnailPath, TimeSpan Duration)> FetchAsync(string url)
    {
        if (url.Contains("list=") || url.Contains("/playlist?"))
        {
            Log.Warning("Skipped single-track metadata fetch for playlist URL: {Url}", url);
            return (string.Empty, string.Empty, null, TimeSpan.Zero);
        }

        if (url.Contains("youtu.be/"))
        {
            try
            {
                var uri = new Uri(url);
                var videoId = uri.AbsolutePath.TrimStart('/');
                if (!string.IsNullOrEmpty(videoId)) url = $"https://www.youtube.com/watch?v={videoId}";
            }
            catch (UriFormatException) { }
        }

        var id = ExtractYouTubeId(url);
        if (string.IsNullOrEmpty(id)) return ($"YouTube track ({id})", "Unknown", null, TimeSpan.Zero);

        string? thumbnailPath = await FetchThumbnailAsync(id);

        var apiKey = _getApiKey();
        if (string.IsNullOrEmpty(apiKey))
        {
            Log.Warning("YouTube API key not configured");
            return ($"YouTube track ({id})", "Unknown", thumbnailPath, TimeSpan.Zero);
        }

        try
        {
            var requestUrl = $"https://www.googleapis.com/youtube/v3/videos?part=snippet,contentDetails&id={id}&key={apiKey}";
            using var response = await CircuitBreakerRegistry.Get("YouTube Data API").ExecuteHttpAsync(() => _http.GetAsync(requestUrl));
            if (response == null)
                return ("Unknown Title", "Unknown Artist", thumbnailPath, TimeSpan.Zero);
            if (!response.IsSuccessStatusCode)
            {
                Log.Warning("YouTube API returned {StatusCode} for {Url}", response.StatusCode, url);
                return ("Unknown Title", "Unknown Artist", thumbnailPath, TimeSpan.Zero);
            }

            var json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var items = doc.RootElement.GetProperty("items");
            if (items.GetArrayLength() == 0) return ("Unknown Title", "Unknown Artist", thumbnailPath, TimeSpan.Zero);

            var snippet = items[0].GetProperty("snippet");
            var title = snippet.GetProperty("title").GetString() ?? "Unknown Title";
            var artist = snippet.GetProperty("channelTitle").GetString() ?? "Unknown Artist";

            var duration = TimeSpan.Zero;
            if (items[0].TryGetProperty("contentDetails", out var contentDetails) &&
                contentDetails.TryGetProperty("duration", out var durationElement))
            {
                var iso = durationElement.GetString();
                if (!string.IsNullOrEmpty(iso))
                {
                    try { duration = XmlConvert.ToTimeSpan(iso); } catch { duration = TimeSpan.Zero; }
                }
            }

            Log.Information("YouTube metadata fetched: {Title} by {Artist}", title, artist);
            return (title, artist, thumbnailPath, duration);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "YouTube metadata fetch failed for {Url}", url);
            return ("Unknown Title", "Unknown Artist", thumbnailPath, TimeSpan.Zero);
        }
    }

    /// <summary>True when YouTube says no to this key (wrong, restricted or out of quota). False when it could not be asked.</summary>
    internal static async Task<bool> IsKeyRefusedAsync(HttpClient http, string apiKey)
    {
        try
        {
            using var response = await http.GetAsync($"https://www.googleapis.com/youtube/v3/videos?part=id&id=jNQXAC9IVRw&key={Uri.EscapeDataString(apiKey)}");
            return response.StatusCode is System.Net.HttpStatusCode.BadRequest or System.Net.HttpStatusCode.Forbidden;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { return false; }
    }

    /// <summary>Downloads the best available YouTube thumbnail (highest quality first, WebP or JPG); null when the id is not safe to use as a file name or nothing downloads.</summary>
    public static async Task<string?> FetchThumbnailAsync(string videoId)
    {
        if (!SafeIdRegex().IsMatch(videoId)) return null; // it becomes a file name

        // Probe from highest quality (1080p) down to standard definition.
        // Includes both WebP and JPG formats. SkiaSharp handles decoding both.
        var urls = new[]
        {
            $"https://i.ytimg.com/vi_webp/{videoId}/maxresdefault.webp", // 1920x1080 WebP
            $"https://img.youtube.com/vi/{videoId}/maxresdefault.jpg",   // 1920x1080 JPG
            $"https://i.ytimg.com/vi_webp/{videoId}/sddefault.webp",     // 640x480 WebP
            $"https://img.youtube.com/vi/{videoId}/sddefault.jpg",       // 640x480 JPG
            $"https://img.youtube.com/vi/{videoId}/hqdefault.jpg",       // 480x360 JPG (has letterbox)
            $"https://img.youtube.com/vi/{videoId}/mqdefault.jpg"        // 320x180 JPG (fallback)
        };

        return await ThumbnailDownloader.FetchWithFallbackAsync(urls, $"yt_{videoId}");
    }

    [GeneratedRegex(@"(?:youtube\.com\/watch\?v=|youtu\.be\/)([^&\s\?#]+)", RegexOptions.IgnoreCase)]
    private static partial Regex YouTubeIdRegex();

    // YouTube ids are letters, digits, "-" and "_"; anything else must not reach a file name or the API address.
    [GeneratedRegex(@"^[A-Za-z0-9_-]+\z")]
    private static partial Regex SafeIdRegex();

    /// <summary>Gets the video id from a YouTube address, or null if it isn't a valid id.</summary>
    public static string? ExtractYouTubeId(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        var match = YouTubeIdRegex().Match(url);
        return match.Success && SafeIdRegex().IsMatch(match.Groups[1].Value) ? match.Groups[1].Value : null;
    }
}