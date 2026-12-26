using System;
using System.Collections.Generic;
using System.Linq;
using NullWave.Models;

namespace NullWave.Services;

/// <summary>What was true when a copy was made, to see later whether the song or the copy changed.</summary>
public sealed record PhoneCopy(long SourceBytes, long SourceWriteUtcMs, string Tags, long CopyBytes, long CopyWriteUtcMs)
{
    private const long TimeGapMs = 2000; // FAT and exFAT round times
    private const long HourMs = 3_600_000; // FAT keeps local time: after the clock change Windows reads every file an hour off

    private static bool SameTime(long a, long b) => Math.Abs(a - b) is <= TimeGapMs or (>= HourMs - TimeGapMs and <= HourMs + TimeGapMs);

    public bool SameSource((long Bytes, long WriteUtcMs) file) => file.Bytes == SourceBytes && SameTime(file.WriteUtcMs, SourceWriteUtcMs);
    /// <summary>The copy is still the file NullWave wrote. Only then may it be replaced or deleted.</summary>
    public bool Untouched((long Bytes, long WriteUtcMs) file) => file.Bytes == CopyBytes && SameTime(file.WriteUtcMs, CopyWriteUtcMs);
}

/// <summary>What has to happen in a phone folder so that it matches the wanted songs. Decides only; <see cref="ExportService"/> carries it out.</summary>
/// <param name="Copy">Songs without a copy.</param>
/// <param name="Refresh">Songs whose file or names changed since the copy was made.</param>
/// <param name="Remove">Ids of songs that are not wanted any more.</param>
public sealed record PhoneFolderPlan(IReadOnlyList<Track> Copy, IReadOnlyList<Track> Refresh, IReadOnlyList<string> Remove, bool AskBeforeRemoving)
{
    /// <summary>More songs than this never leave without a question.</summary>
    public const int AskAbove = 10;
    /// <summary>Keys of <c>.nullwave-export.json</c> that belong to a playlist, not to a song.</summary>
    public const string PlaylistKey = "playlist:";

    /// <param name="paths">.nullwave-export.json: song id to path.</param>
    /// <param name="probe">Size and time of a file, null when it is not there.</param>
    /// <param name="isSongFile">The library itself plays this file: it is no copy any more ("Import folder" can link one).</param>
    public static PhoneFolderPlan Make(IReadOnlyList<Track> wanted, IReadOnlyDictionary<string, string> paths,
        IReadOnlyDictionary<string, PhoneCopy> copies, Func<string, (long Bytes, long WriteUtcMs)?> probe, bool albumFolders, Func<string, bool>? isSongFile = null)
    {
        List<Track> copy = [], refresh = [];
        if (wanted.Count == 0) return new([], [], [], false); // an empty library must not empty the phone

        foreach (var t in wanted)
        {
            if (string.IsNullOrEmpty(t.FilePath) || probe(t.FilePath) is not { } source) continue; // out of reach: its copy stays as it is
            var id = t.Id.ToString();
            if (!paths.TryGetValue(id, out var path) || probe(path) is not { } there) copy.Add(t);
            else if (copies.TryGetValue(id, out var facts) && facts.Untouched(there) && isSongFile?.Invoke(path) != true && (!facts.SameSource(source) || facts.Tags != TagText(t, albumFolders))) refresh.Add(t);
        }

        var ids = wanted.Select(t => t.Id.ToString()).ToHashSet();
        var ours = paths.Where(p => !p.Key.StartsWith(PlaylistKey, StringComparison.Ordinal) && copies.TryGetValue(p.Key, out var facts) && probe(p.Value) is { } there && facts.Untouched(there) && isSongFile?.Invoke(p.Value) != true)
            .Select(p => p.Key).ToList();
        var remove = ours.Where(id => !ids.Contains(id)).ToList();
        return new(copy, refresh, remove, remove.Count > AskAbove || remove.Count * 2 > ours.Count);
    }

    /// <summary>What the copy's names and tags are made of; a change means that the copy is out of date.</summary>
    public static string TagText(Track t, bool albumFolders) =>
        string.Join('\n', t.Title, t.Artist, TrackCollections.MainArtist(t.Artist), t.Album, albumFolders ? "albums" : "");
}
