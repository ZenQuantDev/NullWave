using System;
using NullWave.Models;

namespace NullWave.Services;

public class UrlParserService
{
    /// <summary>True for an absolute http or https address.</summary>
    public bool IsValidUrl(string url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var result)
            && (result.Scheme == Uri.UriSchemeHttp || result.Scheme == Uri.UriSchemeHttps);
    }

    /// <summary>Gets the video id from a youtube.com or youtu.be link, or null if it isn't one.</summary>
    public string? ExtractYouTubeId(string url)
    {
        if (!url.Contains("youtube.com") && !url.Contains("youtu.be")) return null;

        if (url.Contains("youtu.be/"))
            return url.Split("youtu.be/")[1].Split('?')[0];

        if (url.Contains("v="))
            return url.Split("v=")[1].Split('&')[0];

        return null;
    }

    /// <summary>Gets the track id from a Spotify track link, or null.</summary>
    public string? ExtractSpotifyId(string url)
    {
        if (!url.Contains("spotify.com/track/")) return null;
        return url.Split("spotify.com/track/")[1].Split('?')[0];
    }

    /// <summary>True when a file exists at this path.</summary>
    public bool IsLocalFile(string path)
    {
        return System.IO.File.Exists(path);
    }

    /// <summary>The file extension in lower case, with the dot.</summary>
    public string? GetFileExtension(string path)
    {
        return System.IO.Path.GetExtension(path)?.ToLower();
    }

    /// <summary>True when the extension is a supported audio format.</summary>
    public bool IsSupportedAudioFile(string path) => NullWave.Helpers.AudioFiles.IsAudio(path);

    /// <summary>Reads artist and title from a Last.fm music link, or null if it isn't one.</summary>
    public (string Title, string Artist)? ExtractLastFmTrack(string url)
    {
        if (!url.Contains("last.fm/music/")) return null;

        try
        {
            var uri = new Uri(url);
            var segments = uri.AbsolutePath.Trim('/').Split('/');
            if (segments.Length >= 4 && segments[0] == "music" && segments[2] == "_")
            {
                var artist = Uri.UnescapeDataString(segments[1]).Replace("+", " ");
                var title = Uri.UnescapeDataString(segments[3]).Replace("+", " ");
                return (title, artist);
            }
        }
        catch { }

        return null;
    }
}