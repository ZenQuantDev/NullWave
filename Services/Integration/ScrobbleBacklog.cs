using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;
using NullWave.Services.Plugins;
using Serilog;

namespace NullWave.Services;

/// <summary>
/// Sends a scrobble and keeps the ones that fail (offline, service down) in a small file. They are sent again
/// after the next scrobble that goes through, so a rejected one cannot hold up the others.
/// </summary>
/// <remarks>shortcut: retried only when something else is scrobbled; add a timer if users expect it sooner.</remarks>
public sealed class ScrobbleBacklog(string path, Func<DateTime>? utcNow = null)
{
    private const int MaxEntries = 500, MaxAttempts = 5, MaxPerFlush = 20;
    private static readonly TimeSpan MaxAge = TimeSpan.FromDays(14); // Last.fm refuses older scrobbles

    private readonly Func<DateTime> _utcNow = utcNow ?? (() => DateTime.UtcNow);
    private readonly SemaphoreSlim _gate = new(1);

    private sealed record Entry(string Service, string Title, string Artist, DateTime PlayedAtUtc, int Attempts);

    /// <returns>False when the scrobble failed now and was saved for later.</returns>
    public async Task<bool> SendAsync(IScrobbleProvider scrobbler, TrackInfo track, DateTime playedAtUtc)
    {
        await _gate.WaitAsync();
        try
        {
            var service = scrobbler.Descriptor.Id;
            if (!await TrySendAsync(scrobbler, track, playedAtUtc))
            {
                // A track without a real artist is refused by the services themselves: retrying cannot help.
                if (!string.IsNullOrWhiteSpace(track.Title) && !string.IsNullOrWhiteSpace(track.Artist) &&
                    !track.Artist.Equals("Unknown", StringComparison.OrdinalIgnoreCase) &&
                    !track.Artist.Equals("Unknown Artist", StringComparison.OrdinalIgnoreCase))
                    Save([.. Load(), new Entry(service, track.Title, track.Artist, playedAtUtc, 0)]);
                return false;
            }

            var pending = Load();
            if (pending.Count == 0) return true;
            foreach (var old in pending.Where(e => e.Service == service).Take(MaxPerFlush).ToList())
            {
                var i = pending.IndexOf(old);
                if (await TrySendAsync(scrobbler, new TrackInfo(old.Title, old.Artist), old.PlayedAtUtc)) pending.RemoveAt(i);
                else if (old.Attempts + 1 >= MaxAttempts) pending.RemoveAt(i);
                else pending[i] = old with { Attempts = old.Attempts + 1 };
            }
            Save(pending);
            return true;
        }
        finally { _gate.Release(); }
    }

    private static Task<bool> TrySendAsync(IScrobbleProvider scrobbler, TrackInfo track, DateTime playedAtUtc) =>
        ProviderCaller.CallAsync(scrobbler, t => scrobbler.ScrobbleAsync(track, playedAtUtc, t), fallback: false);

    private List<Entry> Load()
    {
        try
        {
            if (!File.Exists(path)) return [];
            return (JsonSerializer.Deserialize<List<Entry>>(File.ReadAllText(path)) ?? [])
                .Where(e => _utcNow() - e.PlayedAtUtc < MaxAge).ToList();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            Log.Warning(ex, "[ScrobbleBacklog] Could not read the saved scrobbles");
            return [];
        }
    }

    private void Save(List<Entry> entries)
    {
        try
        {
            if (entries.Count == 0) { File.Delete(path); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(entries.TakeLast(MaxEntries)));
            File.Move(path + ".tmp", path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warning(ex, "[ScrobbleBacklog] Could not save scrobbles for later");
        }
    }
}
