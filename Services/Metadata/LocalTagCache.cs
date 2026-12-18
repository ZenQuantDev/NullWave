using System;
using System.Collections.Concurrent;
using System.IO;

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

    private readonly record struct Entry(long WriteTicks, long Length, (string Title, string Artist, TimeSpan Duration) Tags);

    /// <summary>Returns cached tags only if the file's modified time and size still match what was cached.</summary>
    public static bool TryGet(string path, out (string Title, string Artist, TimeSpan Duration) tags)
    {
        tags = default;
        if (!Cache.TryGetValue(path, out var entry) || !TryStamp(path, out var ticks, out var length)) return false;
        if (entry.WriteTicks != ticks || entry.Length != length) return false;
        tags = entry.Tags;
        return true;
    }

    /// <summary>Caches a file's tags with its modified time and size; the cache is cleared when it reaches its size limit.</summary>
    public static void Store(string path, (string Title, string Artist, TimeSpan Duration) tags)
    {
        if (!TryStamp(path, out var ticks, out var length)) return;
        if (Cache.Count >= MaxEntries) Cache.Clear(); // simple bound: the next passes refill what is still needed
        Cache[path] = new Entry(ticks, length, tags);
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
