using System;
using System.IO;
using System.Linq;
using NullWave.Helpers;
using NullWave.Plugins.Contracts;
using Serilog;

namespace NullWave.Services;

/// <summary>Timed lyrics as a .lrc file beside the song, for other players, car radios and home servers such as Jellyfin.</summary>
public static class LyricsFile
{
    /// <summary>First line of every file NullWave writes. A file without it belongs to the user and is never replaced.</summary>
    private const string Ours = "[re:NullWave]";

    private static string PathFor(string song) => Path.ChangeExtension(song, ".lrc");

    /// <summary>Writes the lyrics. Lyrics without times are left out: a player would have nothing to follow.</summary>
    /// <param name="sooner">The user's own correction of the timing.</param>
    public static void Save(string song, Lyrics lyrics, TimeSpan sooner)
    {
        if (lyrics.Kind != LyricsKind.Synced || !File.Exists(song)) return;
        try
        {
            var path = PathFor(song);
            var old = File.Exists(path) ? File.ReadAllText(path) : null;
            if (old?.StartsWith(Ours, StringComparison.Ordinal) == false) return;
            var text = Ours + "\n" + FileLyrics.Stamped(lyrics.Lines.Select(l => l with { Time = l.Time > sooner ? l.Time - sooner : TimeSpan.Zero })) + "\n";
            if (text != old) AtomicFile.Write(path, text, flush: false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Debug("[Lyrics] could not save them beside the song: {Error}", ex.GetType().Name); }
    }

    /// <summary>The song was moved or renamed: its lyrics go with it, unless there are some already.</summary>
    public static void Follow(string from, string to)
    {
        try { if (File.Exists(PathFor(from)) && !File.Exists(PathFor(to))) File.Move(PathFor(from), PathFor(to)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Debug("[Lyrics] could not move them with the song: {Error}", ex.GetType().Name); }
    }

    /// <summary>The song went to the recycle bin: the file NullWave wrote for it goes too.</summary>
    public static void Remove(string song)
    {
        try { if (File.Exists(PathFor(song)) && File.ReadAllText(PathFor(song)).StartsWith(Ours, StringComparison.Ordinal)) RecycleBin.SendToRecycleBin(PathFor(song)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Debug("[Lyrics] could not remove them with the song: {Error}", ex.GetType().Name); }
    }
}
