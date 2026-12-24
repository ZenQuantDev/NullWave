using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services.Metadata;
using Serilog;
using SkiaSharp;

namespace NullWave.Services;

public class MetadataService
{
    private readonly YouTubeMetadataFetcher _youTube;
    private readonly YtDlpMetadataFetcher _soundCloud = new("SoundCloud");
    private readonly LocalMetadataFetcher _local;
    private readonly Integration.MetadataLookup _metadata;
    private readonly UrlParserService _urlParser = new();
    private readonly YtDlpMetadataFetcher _ytDlpFallback = new("YouTube");
    
    // NEW: Generic fetchers for yt-dlp-supported sources
    private readonly YtDlpMetadataFetcher _bandcamp;
    private readonly YtDlpMetadataFetcher _audiomack;
    private readonly YtDlpMetadataFetcher _archiveOrg;
    private readonly YtDlpMetadataFetcher _mixcloud;

    public MetadataService(ConfigService config, Integration.MetadataLookup metadata)
    {
        _youTube    = new YouTubeMetadataFetcher(config.GetYouTubeApiKey);
        _local      = new LocalMetadataFetcher();
        _metadata   = metadata;
        
        // NEW: Initialize generic fetchers
        _bandcamp   = new YtDlpMetadataFetcher("Bandcamp");
        _audiomack  = new YtDlpMetadataFetcher("Audiomack");
        _archiveOrg = new YtDlpMetadataFetcher("Archive.org");
        _mixcloud   = new YtDlpMetadataFetcher("Mixcloud");
    }

    /// <summary>Title, artist, cover and length for a link, asked from the site it belongs to. An unknown site gives placeholder texts.</summary>
    public async Task<(string Title, string Artist, string? ThumbnailPath, TimeSpan Duration)> FetchFromUrlAsync(string url)
    {
        var source = SourceDetector.Detect(url);
        return source switch
        {
            TrackSource.YouTube    => await FetchYouTubeWithFallbackAsync(url),
            TrackSource.SoundCloud => await _soundCloud.FetchAsync(url),
            TrackSource.Spotify    => await FetchSpotifyMetadataAsync(url),
            TrackSource.LastFm     => await FetchLastFmUrlAsync(url),
            // NEW: Route to generic yt-dlp fetcher
            TrackSource.Bandcamp   => await _bandcamp.FetchAsync(url),
            TrackSource.Audiomack  => await _audiomack.FetchAsync(url),
            TrackSource.ArchiveOrg => await _archiveOrg.FetchAsync(url),
            TrackSource.Mixcloud   => await _mixcloud.FetchAsync(url),
            _                      => ("Unknown Title", "Unknown Artist", null, TimeSpan.Zero)
        };
    }

    private async Task<(string Title, string Artist, string? ThumbnailPath, TimeSpan Duration)> FetchYouTubeWithFallbackAsync(string url)
    {
        try 
        {
            var result = await _youTube.FetchAsync(url);
            // If the API returns placeholders or fails, use our yt-dlp fallback
            // Without an API key there is no length and only a stand-in title, so yt-dlp is asked then too.
            var noData = result.Title == "Unknown Title" || string.IsNullOrWhiteSpace(result.Title);
            if (noData || result.Duration == TimeSpan.Zero)
            {
                Log.Information("[MetadataService] YouTube API returned no data, falling back to yt-dlp for {Url}", url);
                var fb = await _ytDlpFallback.FetchAsync(url);
                // Keep the API's thumbnail if yt-dlp didn't find one
                if (noData || fb.Duration > TimeSpan.Zero)
                    return (fb.Title, fb.Artist, fb.ThumbnailPath ?? result.ThumbnailPath, fb.Duration);
            }
            return result;
        }
        catch (Exception ex)
        {
            // FIX: Removed reference to out-of-scope 'result' variable
            Log.Warning(ex, "[MetadataService] YouTube API threw, falling back to yt-dlp for {Url}", url);
            return await _ytDlpFallback.FetchAsync(url);
        }
    }

    /// <summary>Album and track number from the tags of a file.</summary>
    public (string? Album, int TrackNumber) FetchAlbumAndTrackNumber(string filePath)
        => _local.FetchAlbumAndTrackNumber(filePath);

    /// <summary>Genre and year of a file as tags.</summary>
    public List<string> FetchTags(string filePath) => _local.FetchTags(filePath);

    /// <summary>Detects the media type of a local file.</summary>
    public MediaType DetectLocalMediaType(string filePath)
        => _local.DetectMediaType(filePath);

    /// <summary>Title, artist and length from the tags of a file, from the cache when it has not changed.</summary>
    public (string Title, string Artist, TimeSpan Duration) FetchFromLocalFile(string filePath)
    {
        if (LocalTagCache.TryGet(filePath, out var cached)) return cached;
        TagLib.File? file = null;
        
        // Retry loop to handle file locks from yt-dlp or LibVLC
        for (int attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                file = TagLib.File.Create(filePath);
                break; // Success, exit loop
            }
            catch (IOException) when (attempt < 2)
            {
                // File is locked by another process, wait a bit and try again
                System.Threading.Thread.Sleep(200 * (attempt + 1)); 
            }
            catch (Exception ex)
            {
                Log.Error(ex, "TagLib failed for {Path}, falling back to filename", filePath);
                return (Path.GetFileNameWithoutExtension(filePath), "Unknown", TimeSpan.Zero);
            }
        }

        if (file == null)
        {
            Log.Debug("TagLib file locked or unreadable after retries, falling back to filename: {Path}", filePath);
            return (Path.GetFileNameWithoutExtension(filePath), "Unknown", TimeSpan.Zero);
        }

        try
        {
            using (file) // Ensure proper disposal
            {
                var title = file.Tag.Title;
                var artist = file.Tag.FirstPerformer
                             ?? (file.Tag.Performers.Length > 0
                                 ? string.Join(", ", file.Tag.Performers)
                                 : null);
                // Where TagLib puts the artist of a WAV made by ffmpeg. Elsewhere it can be "Various Artists", and the name in the title is better.
                if (string.IsNullOrWhiteSpace(artist) && filePath.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)) artist = file.Tag.FirstAlbumArtist;
                var duration = file.Properties.Duration;
                if (filePath.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
                    duration = Helpers.Audio.Mp3Header.Prefer(duration, Helpers.Audio.Mp3Header.LengthFromFrameCount(filePath));

                if (string.IsNullOrWhiteSpace(title))
                    title = Path.GetFileNameWithoutExtension(filePath);
                if (string.IsNullOrWhiteSpace(artist))
                    artist = "Unknown";

                Log.Debug("Local file tags read: {Title} by {Artist}", title, artist);
                // Album, track number and media type come from the same read, so an import opens the file once for its tags.
                var (album, number) = LocalMetadataFetcher.AlbumOf(file.Tag);
                LocalTagCache.Store(filePath, (title, artist, duration), (album, number, LocalMetadataFetcher.MediaTypeOf(filePath, file.Tag), LocalMetadataFetcher.TagsOf(filePath, file.Tag)));
                return (title, artist, duration);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "TagLib read failed for {Path}, falling back to filename", filePath);
            return (Path.GetFileNameWithoutExtension(filePath), "Unknown", TimeSpan.Zero);
        }
    }

    private static readonly HttpClient _sharedHttp = new() { Timeout = TimeSpan.FromSeconds(10) };

    private async Task<(string Title, string Artist, string? ThumbnailPath, TimeSpan Duration)> FetchSpotifyMetadataAsync(string url)
    {
        try
        {
            var html = await _sharedHttp.GetStringAsync(SpotifyPageParser.CleanUrl(url));
            var page = SpotifyPageParser.Parse(html);

            if (page.Kind is SpotifyPageKind.Album or SpotifyPageKind.Playlist)
            {
                Log.Warning("[MetadataService] Spotify {Kind} links are not supported as single tracks.", page.Kind);
                return ("Unknown Title", "Unknown Artist", null, TimeSpan.Zero);
            }

            return (page.Title, page.Artist, null, TimeSpan.FromSeconds(page.DurationSeconds));
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[MetadataService] Spotify page fetch failed for {Url}", url);
            return ("Spotify track", "Unknown", null, TimeSpan.Zero);
        }
    }

    private async Task<(string Title, string Artist, string? ThumbnailPath, TimeSpan Duration)> FetchLastFmUrlAsync(string url)
    {
        var extracted = _urlParser.ExtractLastFmTrack(url);
        if (extracted == null) return ("Last.fm track (unknown)", "Unknown", null, TimeSpan.Zero);

        var (title, artist) = extracted.Value;
        Log.Information("Last.fm URL parsed: {Title} by {Artist}", title, artist);

        if (_metadata.IsAvailable)
        {
            var (t, a) = await _metadata.SearchTrackAsync(title, artist);
            return (t, a, null, TimeSpan.Zero);
        }
        return (title, artist, null, TimeSpan.Zero);
    }

    private static readonly object ArtLock = new();

    /// <summary>Saves the first embedded picture of an audio file to the art cache and returns its path; null if there is none or it fails.</summary>
    public async Task<string?> ExtractAlbumArtAsync(string filePath)
    {
        try
        {
            return await Task.Run(() =>
            {
                using var file = TagLib.File.Create(filePath);
                if (file.Tag.Pictures == null || file.Tag.Pictures.Length == 0) return null;

                var picture = file.Tag.Pictures[0];
                if (picture.Data == null || picture.Data.Count == 0) return null;

                // The picture counts too: another song can come to the same path, or the file can get a new cover.
                var hash = Convert.ToHexString(SHA256.HashData([.. Encoding.UTF8.GetBytes(filePath), .. picture.Data.Data]))[..16];
                var artPath = Path.Combine(NullWavePaths.ArtCacheDir, $"{hash}.jpg");

                lock (ArtLock) // the player and a playlist import can finish the same song at once
                if (!System.IO.File.Exists(artPath))
                {
                    var part = artPath + ".tmp"; // so a crash leaves no half picture that counts as the cover
                    System.IO.File.WriteAllBytes(part, picture.Data.Data);
                    // A picture that is not square is a video thumbnail with its frame still on. Square covers
                    // are left alone: a dark margin there is usually part of the artwork.
                    var isSquare = true;
                    using (var codec = SKCodec.Create(part))
                        if (codec != null) isSquare = Math.Abs(codec.Info.Width - codec.Info.Height) <= codec.Info.Width / 50;
                    if (!isSquare) ThumbnailCropper.TrimLetterboxInPlace(part);
                    System.IO.File.Move(part, artPath, overwrite: true);
                    Log.Information("Album art extracted: {Path}", artPath);
                }
                return artPath;
            });
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Album art extraction failed for {Path}", filePath);
            return null;
        }
    }

    /// <summary>Raised after NullWave has saved tags into a file, so the stored file hash can be refreshed.</summary>
    public static event Action<string>? FileTagsWritten;

    /// <summary>Sets the file's front cover to the given JPEG bytes, or removes all pictures when null.</summary>
    public static bool EmbedCover(string filePath, byte[]? jpeg)
    {
        if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return false;
        try
        {
            using var file = TagLib.File.Create(filePath);
            file.Tag.Pictures = jpeg == null
                ? Array.Empty<TagLib.IPicture>()
                : new TagLib.IPicture[] { new TagLib.Picture(new TagLib.ByteVector(jpeg)) { Type = TagLib.PictureType.FrontCover, MimeType = "image/jpeg" } };
            file.Save();
            FileTagsWritten?.Invoke(filePath);
            Log.Information("[MetadataService] {Action} embedded cover: {Path}", jpeg == null ? "Removed" : "Wrote", filePath);
            return true;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[MetadataService] Failed to embed cover in {Path}", filePath);
            return false;
        }
    }

    /// <param name="allowSwapped">The caller knows the file has title and artist the wrong way round and wants them fixed.</param>
    public bool WriteTagsToFile(string filePath, string? title, string? artist, bool allowSwapped = false)
    {
        if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return false;
        try
        {
            using var file = TagLib.File.Create(filePath);
            if (file == null) return false;

            var tag = file.Tag;
            var fileTitle = tag.Title ?? "";
            var fileArtist = string.Join(", ", tag.Performers ?? Array.Empty<string>());

            if (NullWave.Helpers.TrackNormalizer.LooselyMatch(title ?? "", fileTitle, artist ?? "", fileArtist)) return false;

            if (!allowSwapped && NullWave.Helpers.TrackNormalizer.LooselyMatch(title ?? "", fileArtist, artist ?? "", fileTitle))
            {
                Log.Warning("[MetadataService] Refusing to write swapped tags to {Path}", filePath);
                return false;
            }

            tag.Title = title;
            tag.Performers = NullWave.Helpers.TrackNormalizer.SplitArtistCredits(artist ?? "").ToArray();
            // A background reader (cover extraction right after Add) can hold the file for a moment; on Linux that makes Save throw.
            for (var attempt = 1; ; attempt++)
            {
                try { file.Save(); break; }
                catch (IOException) when (attempt < 4) { System.Threading.Thread.Sleep(150); }
            }
            FileTagsWritten?.Invoke(filePath);
            Log.Information("[MetadataService] Wrote embedded tags to file: {Path}", filePath);
            return true;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[MetadataService] Failed to write tags to {Path}", filePath);
            return false;
        }
    }
}