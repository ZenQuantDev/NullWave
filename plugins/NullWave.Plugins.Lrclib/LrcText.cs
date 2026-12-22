using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using NullWave.Plugins.Contracts;

namespace NullWave.Plugins.Lrclib;

/// <summary>Reads lyrics text, with or without LRC time stamps. The app compiles this file too (see NullWave.csproj), for lyrics inside song files.</summary>
internal static partial class LrcText
{
    /// <summary>Synced when any line has a time stamp, plain otherwise; null for empty text.</summary>
    internal static Lyrics? ToLyrics(string? text, string source)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        text = text.Replace("\r\n", "\n").Replace('\r', '\n').Trim('\n', '\0');
        return Parse(text) is { Count: > 0 } synced
            ? new Lyrics(LyricsKind.Synced, synced, source)
            : new Lyrics(LyricsKind.Plain, text.Split('\n').Select(l => new LyricsLine(TimeSpan.Zero, l)).ToList(), source);
    }

    [GeneratedRegex(@"^\[(\d{1,3}):(\d{2}(?:[.:]\d{1,3})?)\]")]
    private static partial Regex Stamp();

    /// <summary>LRC lines "[mm:ss.xx] text", sorted by time. A line with several stamps repeats; tag lines ([ar:…]) are skipped.</summary>
    private static List<LyricsLine> Parse(string lrc)
    {
        var lines = new List<LyricsLine>();
        foreach (var raw in lrc.Split('\n'))
        {
            var rest = raw.Trim();
            var times = new List<TimeSpan>();
            for (var m = Stamp().Match(rest); m.Success; m = Stamp().Match(rest))
            {
                var seconds = double.Parse(m.Groups[2].Value.Replace(':', '.'), CultureInfo.InvariantCulture);
                times.Add(TimeSpan.FromMinutes(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)) + TimeSpan.FromSeconds(seconds));
                rest = rest[m.Length..];
            }
            foreach (var t in times) lines.Add(new LyricsLine(t, rest.Trim()));
        }
        return lines.OrderBy(l => l.Time).ToList();
    }
}
