using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using NullWave.Helpers;
using Serilog;

namespace NullWave.Services.Metadata;

public static class ThumbnailDownloader
{
    private static readonly HttpClient Http = UrlGuard.CreateImageClient();
    
    // Remembers URLs that returned 404 so we don't probe them again.
    private static readonly ConcurrentDictionary<string, bool> NegativeCache = new();

    // Disk sidecar so restarts after a purge don't re-walk the 4-URL ladder
    // for URLs already known to be dead.
    private static readonly string NegCachePath = Path.Combine(NullWavePaths.DataDir, "thumb-404-cache.json");
    private static long? _lastNegPersist; // Environment.TickCount64
    private const int NegCacheMaxEntries = 5000;
    private const int NegCachePersistIntervalSeconds = 30;

    static ThumbnailDownloader()
    {
        try
        {
            if (File.Exists(NegCachePath))
            {
                foreach (var line in File.ReadAllLines(NegCachePath))
                {
                    if (!string.IsNullOrWhiteSpace(line))
                        NegativeCache[line.Trim()] = true;
                }
                Log.Debug("[ThumbnailDownloader] Loaded {Count} negative-cache entries from disk.", NegativeCache.Count);
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[ThumbnailDownloader] Failed to load negative cache from disk; starting empty.");
        }
    }

    private static void PersistNegativeCache()
    {
        if (Environment.TickCount64 - _lastNegPersist < NegCachePersistIntervalSeconds * 1000) return;
        _lastNegPersist = Environment.TickCount64;
        try
        {
            // Bounded write: keep only the most-recently-added entries up to the cap.
            var snapshot = NegativeCache.Keys.Take(NegCacheMaxEntries).ToArray();
            File.WriteAllLines(NegCachePath, snapshot);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[ThumbnailDownloader] Failed to persist negative cache; will retry next interval.");
        }
    }

    /// <summary>Downloads a thumbnail into the art cache and returns its path; addresses that failed with 404 earlier are skipped.</summary>
    public static async Task<string?> FetchAsync(string url, string cacheKey)
    {
        var ext = Path.GetExtension(url.Split('?')[0]);
        if (ext.ToLowerInvariant() is not (".jpg" or ".jpeg" or ".png" or ".webp")) ext = ".jpg";
        var artPath = ArtPath(cacheKey, ext);
        return File.Exists(artPath) || await SaveAsync(url, artPath) ? artPath : null;
    }

    /// <summary>Tries each address in turn and returns the first thumbnail that downloads; an already cached file is returned directly.</summary>
    public static async Task<string?> FetchWithFallbackAsync(IEnumerable<string> urls, string cacheKey)
    {
        var artPath = ArtPath(cacheKey, ".jpg");
        if (File.Exists(artPath)) return artPath;
        foreach (var url in urls)
            if (await SaveAsync(url, artPath)) return artPath;
        return null;
    }

    private static string ArtPath(string cacheKey, string ext) =>
        Path.Combine(NullWavePaths.ArtCacheDir, cacheKey + ThumbnailEncoder.Extension(PreferencesService.Shared.Current.ThumbnailFormat, ext));

    internal static bool IsPicture(byte[] bytes)
    {
        using var codec = SkiaSharp.SKCodec.Create(new MemoryStream(bytes));
        return ImageLoad.Fits(codec);
    }

    /// <summary>Downloads one address to this path, trimmed and in the chosen format; false when there is no usable picture.</summary>
    private static async Task<bool> SaveAsync(string url, string artPath)
    {
        if (NegativeCache.ContainsKey(url))
        {
            Log.Debug("Skipping known 404 URL: {Url}", url);
            return false;
        }

        string? part = null;
        try
        {
            var bytes = await UrlGuard.GetPublicBytesAsync(Http, url);
            if (bytes == null) { Log.Debug("Refusing non-public thumbnail URL"); return false; }
            if (bytes.Length < 2048)
            {
                Log.Debug("Thumbnail too small (placeholder?), skipping: {Url}", url);
                return false;
            }

            if (!IsPicture(bytes)) { Log.Debug("Not a picture (a login or error page?), skipping: {Url}", url); return false; }

            // Under another name until it is complete: whatever is at artPath counts as the cover from then on. The ending stays, it decides the format.
            part = Path.ChangeExtension(artPath, null) + $".{Guid.NewGuid():N}.part" + Path.GetExtension(artPath);
            await File.WriteAllBytesAsync(part, bytes);
            ThumbnailCropper.TrimLetterboxInPlace(part);
            ThumbnailEncoder.Apply(part, PreferencesService.Shared.Current.ThumbnailMaxSide);
            File.Move(part, artPath, overwrite: true);
            Log.Information("Thumbnail saved: {Path}", artPath);
            return true;
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            NegativeCache.TryAdd(url, true);
            PersistNegativeCache();
            Log.Debug("Thumbnail not found at {Url} (cached as 404)", url);
        }
        catch (Exception ex)
        {
            Log.Warning("Thumbnail download failed for {Url}: {Error}", url, ex.Message);
        }
        finally
        {
            if (part != null) try { File.Delete(part); } catch { } // left over only when a step failed
        }
        return false;
    }
}
