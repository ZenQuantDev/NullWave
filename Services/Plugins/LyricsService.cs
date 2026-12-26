using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;
using Serilog;

namespace NullWave.Services.Plugins;

/// <summary>Lyrics for the playing track: from the song file, or from the providers. Every enabled lyrics provider is asked at once, the best answer wins
/// (synced over plain over instrumental, then the one with more lines), and found lyrics are cached on disk.</summary>
public sealed class LyricsService(ProviderRegistry registry, string cacheDir)
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(8);

    /// <summary>True when at least one lyrics provider is on.</summary>
    public bool IsAvailable => registry.GetAllActive(ProviderKind.Lyrics).OfType<ILyricsProvider>().Any();

    /// <param name="cacheKey">Stable id of the track, e.g. its file path.</param>
    /// <param name="filePath">The song file, for lyrics stored in it; null for a stream.</param>
    /// <param name="preferFile">True: lyrics in the file win and nothing is sent. False: they are used only when no provider has any.</param>
    public async Task<Lyrics?> GetAsync(TrackInfo track, string cacheKey, string? filePath = null, bool preferFile = true, CancellationToken ct = default)
    {
        if (preferFile && await Task.Run(() => FileLyrics.Read(filePath), ct) is { } own) return own;
        return await AskProvidersAsync(track, cacheKey, ct)
               ?? (preferFile ? null : await Task.Run(() => FileLyrics.Read(filePath), ct));
    }

    private async Task<Lyrics?> AskProvidersAsync(TrackInfo track, string cacheKey, CancellationToken ct)
    {
        var cachePath = Path.Combine(cacheDir, CacheName(cacheKey));
        if (ReadCache(cachePath) is { } cached) return cached;

        var providers = registry.GetAllActive(ProviderKind.Lyrics).OfType<ILyricsProvider>().ToList();
        if (providers.Count == 0) return null;
        var answers = await Task.WhenAll(providers.Select(p => ProviderCaller.CallAsync(p, t => p.GetLyricsAsync(track, t), Timeout, ct)));
        var best = Best(answers);
        // shortcut: misses are not cached, so a track without lyrics is asked again each time it plays; cache misses if providers complain.
        if (best != null) WriteCache(cachePath, best);
        return best;
    }

    /// <summary>Drops the cached lyrics of a track, so the next request asks the providers again.</summary>
    public void Forget(string cacheKey)
    {
        try { File.Delete(Path.Combine(cacheDir, CacheName(cacheKey))); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Debug(ex, "[Lyrics] could not drop cache entry"); }
    }

    /// <summary>How much sooner this song's lines are shown; negative is later. The user's own correction, so reloading keeps it.</summary>
    public TimeSpan Offset(string cacheKey)
    {
        try
        {
            var path = OffsetPath(cacheKey);
            return File.Exists(path) && int.TryParse(File.ReadAllText(path), out var ms) ? TimeSpan.FromMilliseconds(ms) : TimeSpan.Zero;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return TimeSpan.Zero; }
    }

    /// <summary>Saves the correction; zero removes it.</summary>
    public void SetOffset(string cacheKey, TimeSpan offset)
    {
        try
        {
            if (offset == TimeSpan.Zero) { File.Delete(OffsetPath(cacheKey)); return; }
            Directory.CreateDirectory(cacheDir);
            File.WriteAllText(OffsetPath(cacheKey), ((int)offset.TotalMilliseconds).ToString());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Debug(ex, "[Lyrics] could not save the timing"); }
    }

    private string OffsetPath(string cacheKey) => Path.Combine(cacheDir, Path.ChangeExtension(CacheName(cacheKey), ".offset"));

    /// <summary>Picks the best lyrics: the better kind first (synced beats unsynced), then the one with more lines; null if there are none.</summary>
    internal static Lyrics? Best(params Lyrics?[] answers) =>
        answers.Where(a => a != null).OrderByDescending(a => a!.Kind).ThenByDescending(a => a!.Lines.Count).FirstOrDefault();

    /// <summary>Index of the line being sung at <paramref name="position"/>; -1 before the first line or for unsynced lyrics.</summary>
    public static int CurrentLine(Lyrics lyrics, TimeSpan position)
    {
        if (lyrics.Kind != LyricsKind.Synced) return -1;
        var index = -1;
        for (var i = 0; i < lyrics.Lines.Count && lyrics.Lines[i].Time <= position; i++) index = i;
        return index;
    }

    /// <summary>The cache file name for a lyrics key: a short hash of the lower-cased key plus ".json".</summary>
    internal static string CacheName(string key) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key.ToLowerInvariant())))[..16].ToLowerInvariant() + ".json";

    private static Lyrics? ReadCache(string path)
    {
        try { return File.Exists(path) ? JsonSerializer.Deserialize<Lyrics>(File.ReadAllText(path)) : null; }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException or NotSupportedException)
        {
            Log.Debug(ex, "[Lyrics] cache entry unreadable, asking providers again");
            return null;
        }
    }

    private void WriteCache(string path, Lyrics lyrics)
    {
        try
        {
            Directory.CreateDirectory(cacheDir);
            File.WriteAllText(path, JsonSerializer.Serialize(lyrics));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Debug(ex, "[Lyrics] could not cache lyrics");
        }
    }
}

public static class TrackInfoExtensions
{
    /// <summary>A library track as plugins see it; a zero length means unknown.</summary>
    public static TrackInfo ToInfo(this NullWave.Models.Track t) =>
        new(t.Title, t.Artist, t.Album, t.Duration > TimeSpan.Zero ? t.Duration : null);
}
