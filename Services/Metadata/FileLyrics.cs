using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullWave.Plugins.Contracts;
using NullWave.Plugins.Lrclib;
using Serilog;

namespace NullWave.Services;

/// <summary>Lyrics stored in the song file itself: MP3 SYLT and USLT, FLAC/OGG LYRICS, M4A ©lyr.</summary>
public static class FileLyrics
{
    /// <summary>The file's lyrics, synced ones first; null when it has none or cannot be read.</summary>
    public static Lyrics? Read(string? path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            using var file = TagLib.File.Create(path);
            var source = LocalizationService.Instance["Lyrics_FromFile"];
            var timed = Timed(file);
            return timed != null ? new Lyrics(LyricsKind.Synced, timed, source) : LrcText.ToLyrics(file.Tag.Lyrics, source);
        }
        catch (Exception ex) // TagLib throws many types on damaged files; lyrics are optional
        {
            Log.Debug(ex, "[Lyrics] could not read lyrics from the file");
            return null;
        }
    }

    private static List<LyricsLine>? Timed(TagLib.File file) => (file.GetTag(TagLib.TagTypes.Id3v2) as TagLib.Id3v2.Tag)?
        .GetFrames<TagLib.Id3v2.SynchronisedLyricsFrame>()
        .Where(f => f.Type == TagLib.Id3v2.SynchedTextType.Lyrics && f.Format == TagLib.Id3v2.TimestampFormat.AbsoluteMilliseconds)
        .Select(f => Lines(f.Text))
        .FirstOrDefault(l => l.Count > 0);

    /// <summary>The file's lyrics as text that every format can hold; timed lines as "[mm:ss.xx] words".</summary>
    internal static string? AsText(TagLib.File file) => Timed(file) is { } lines
        ? Stamped(lines)
        : file.Tag.Lyrics;

    /// <summary>"[mm:ss.xx] words", one line each.</summary>
    internal static string Stamped(IEnumerable<LyricsLine> lines) => string.Join('\n', lines.Select(l => string.Create(System.Globalization.CultureInfo.InvariantCulture,
        $"[{(int)l.Time.TotalMinutes:00}:{l.Time.Seconds:00}.{l.Time.Milliseconds / 10:00}] {l.Text}")));

    // SYLT holds one entry per line, or one per word with a line break where a new line starts.
    private static List<LyricsLine> Lines(TagLib.Id3v2.SynchedText[] entries)
    {
        var perWord = entries.Any(e => e.Text.Contains('\n'));
        var lines = new List<LyricsLine>();
        var open = false; // the last line still takes more words
        foreach (var e in entries.OrderBy(e => e.Time))
        {
            var parts = e.Text.Replace("\r", "").Split('\n');
            for (var i = 0; i < parts.Length; i++)
            {
                if (i > 0 || !perWord) open = false;
                if (parts[i].Length == 0) continue;
                if (open) lines[^1] = lines[^1] with { Text = lines[^1].Text + parts[i] };
                else lines.Add(new LyricsLine(TimeSpan.FromMilliseconds(e.Time), parts[i]));
                open = true;
            }
        }
        return lines.ConvertAll(l => l with { Text = l.Text.Trim() });
    }
}
