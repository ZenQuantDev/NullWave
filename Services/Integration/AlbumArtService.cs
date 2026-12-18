using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading.Tasks;
using NullWave.Models;
using NullWave.Services.Metadata;
using Serilog;

namespace NullWave.Services.Integration;

public class AlbumArtService
{
    private readonly MetadataLookup _metadata;
    private readonly Func<bool> _lookupsEnabled;
    private readonly ILogger _logger = Log.ForContext<AlbumArtService>();
    private static readonly ConcurrentDictionary<string, byte> ActiveFetches = new();

    public const string PlaceholderPath = "avares://NullWave/Assets/placeholder-art.png";

    public AlbumArtService(MetadataLookup metadata, Func<bool>? lookupsEnabled = null)
    {
        _metadata = metadata;
        _lookupsEnabled = lookupsEnabled ?? (() => true);
    }

    /// <summary>Finds the cover for a track and returns its file path. A second request for the same track while one is running just returns the current path.</summary>
    public async Task<string> GetArtPathAsync(Track track)
    {
        if (!ActiveFetches.TryAdd(track.Id.ToString(), 0))
        {
            _logger.Verbose("Artwork translation already processing for track {TrackId}. Skipping duplicate request pipeline cycle.", track.Id);
            return track.AlbumArtPath ?? string.Empty;
        }

        try
        {
            string? pathOrUrl = track.AlbumArtPath;

            if (string.IsNullOrEmpty(pathOrUrl))
            {
                pathOrUrl = track.Source switch
                {
                    TrackSource.YouTube    => await TryYouTubeAsync(track),
                    TrackSource.SoundCloud => await TrySoundCloudAsync(track),
                    _                      => null
                };

                pathOrUrl ??= await TryLastFmAsync(track);
            }

            if (!string.IsNullOrEmpty(pathOrUrl))
            {
                if (pathOrUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                    pathOrUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        _logger.Debug("Intercepted remote artwork URL for '{Title}', caching locally...", track.Title);

                        var localPath = await ThumbnailDownloader.FetchAsync(pathOrUrl, $"yt_{track.Id:N}");
                        if (!string.IsNullOrEmpty(localPath))
                        {
                            // FIX: no model mutation here. Callers assign the returned path
                            // so UI-thread ownership of PropertyChanged stays with the caller.
                            _logger.Information("Thumbnail saved successfully for track matching: {Title}", track.Title);
                            return localPath;
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.Error(ex, "Failed to download remote thumbnail for '{Title}'", track.Title);
                    }
                }
                else if (File.Exists(pathOrUrl))
                {
                    return pathOrUrl;
                }
            }

            return string.Empty;
        }
        finally
        {
            ActiveFetches.TryRemove(track.Id.ToString(), out _);
        }
    }

    private static async Task<string?> TryYouTubeAsync(Track track)
    {
        if (string.IsNullOrEmpty(track.Url)) return null;
        var id = YouTubeMetadataFetcher.ExtractYouTubeId(track.Url);
        if (string.IsNullOrEmpty(id)) return null;
        return await YouTubeMetadataFetcher.FetchThumbnailAsync(id);
    }

    private static async Task<string?> TrySoundCloudAsync(Track track)
    {
        if (string.IsNullOrEmpty(track.Url)) return null;
        var fetcher = new YtDlpMetadataFetcher("SoundCloud");
        var (_, _, thumbPath, _) = await fetcher.FetchAsync(track.Url);
        return thumbPath;
    }

    private async Task<string?> TryLastFmAsync(Track track)
    {
        if (!_lookupsEnabled() || !_metadata.IsAvailable) return null;
        var split = NullWave.Helpers.TrackNormalizer.TrySplit(track.Title);
var searchArtist = split?.Artist ?? string.Empty;
var searchTitle = split?.Title ?? track.Title;
        if (string.IsNullOrWhiteSpace(searchArtist) || searchArtist == "Unknown Artist" || searchArtist == "Unknown")
        {
            var parsed = NullWave.Helpers.TrackNormalizer.TrySplit(track.Title);
            if (parsed != null)
            {
                searchArtist = parsed.Value.Artist;
                searchTitle = parsed.Value.Title;
            }
        }
        var info = await _metadata.GetTrackInfoAsync(searchTitle, searchArtist);
        if (info == null && !string.IsNullOrWhiteSpace(searchArtist) && searchArtist != "Unknown Artist" && searchArtist != "Unknown")
        {
            info = await _metadata.GetTrackInfoAsync(searchArtist, searchTitle);
        }
        if (info == null || string.IsNullOrEmpty(info.AlbumArtUrl)) return null;
        return await ThumbnailDownloader.FetchAsync(info.AlbumArtUrl, $"lfm_{track.Id:N}");
    }
}