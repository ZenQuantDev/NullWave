using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using NullWave.Models;

namespace NullWave.Services;

/// <summary>
/// Remembers the tags read from a local file for as long as the file is unchanged (same modified time and size).
/// Import, sync and the maintenance passes all ask for the same file within moments; without this each one opens
/// it with TagLib again. Only successful reads are stored, so a locked file is retried next time.
/// </summary>
internal static class LocalTagCache
{
    private const int MaxEntries = 4096;
    private static readonly ConcurrentDictionary<string, Entry> Cache = new(StringComparer.Ordinal);

    private readonly record struct Entry(long WriteTicks, long Length, (string Title, string Artist, TimeSpan Duration) Tags,
        (string? Album, int TrackNumber, MediaType MediaType, IReadOnlyList<string> Tags)? Details);

    /// <summary>Returns cached tags only if the file's modified time and size still match what was cached.</summary>
    public static bool TryGet(string path, out (string Title, string Artist, TimeSpan Duration) tags)
    {
        var found = Find(path);
        tags = found?.Tags ?? default;
        return found != null;
    }

    /// <summary>Album, track number, media type and genre tags from the same read, or null when the file was not read or has changed.</summary>
    public static (string? Album, int TrackNumber, MediaType MediaType, IReadOnlyList<string> Tags)? Details(string path) => Find(path)?.Details;

    private static Entry? Find(string path) =>
        Cache.TryGetValue(path, out var entry) && TryStamp(path, out var ticks, out var length)
        && entry.WriteTicks == ticks && entry.Length == length ? entry : null;

    /// <summary>Caches a file's tags with its modified time and size; the cache is cleared when it reaches its size limit.</summary>
    public static void Store(string path, (string Title, string Artist, TimeSpan Duration) tags,
        (string? Album, int TrackNumber, MediaType MediaType, IReadOnlyList<string> Tags)? details = null)
    {
        if (!TryStamp(path, out var ticks, out var length)) return;
        if (Cache.Count >= MaxEntries) Cache.Clear(); // simple bound: the next passes refill what is still needed
        Cache[path] = new Entry(ticks, length, tags, details);
    }

    private static bool TryStamp(string path, out long ticks, out long length)
    {
        ticks = length = 0;
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists) return false;
            ticks = info.LastWriteTimeUtc.Ticks;
            length = info.Length;
            return true;
        }
        catch (Exception) { return false; }
    }
}
