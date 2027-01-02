using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace NullWave.Taskbar;

/// <summary>A sung line that is too long for its place: cut into parts that fit, shown one after another while it is sung. Text that moves cannot be read in this time.</summary>
public static class SungParts
{
    private const double SecondsPerLetter = 0.1; // about as fast as people sing

    /// <summary>As few parts as possible and all of a similar length: a last part with one short word would be gone before it is read.</summary>
    public static List<string> Split(string text, Func<string, bool> fits)
    {
        var pieces = text.Split([' '], StringSplitOptions.RemoveEmptyEntries).SelectMany(word => Pieces(word, fits)).ToList();
        var fewest = Fill(pieces, fits);
        for (var longest = (text.Length + fewest.Count - 1) / fewest.Count; fewest.Count > 1 && longest < text.Length; longest++)
            if (Fill(pieces, part => part.Length <= longest && fits(part)) is var even && even.Count == fewest.Count) return even;
        return fewest;
    }

    /// <summary>How long the line is shown. gap: seconds until the next one, 0 = nothing follows. In a long pause the parts come as fast as they are sung.</summary>
    public static double Time(string text, double gap)
    {
        var sung = Math.Max(1, text.Length * SecondsPerLetter);
        return gap > 0 ? Math.Min(gap, sung) : sung;
    }

    /// <summary>The part to show this many seconds after the line began, and for how long still; 0 = until the next line.</summary>
    public static (int Part, double Left) At(IReadOnlyList<string> parts, double time, double since)
    {
        var (letters, end) = (Math.Max(1, parts.Sum(p => p.Length)), 0.0);
        for (var i = 0; i < parts.Count - 1; i++)
            if (since < (end += time * parts[i].Length / letters)) return (i, end - since);
        return (Math.Max(0, parts.Count - 1), 0);
    }

    /// <summary>A word with its space; one that is too long alone (Japanese has no spaces) in single letters.</summary>
    private static IEnumerable<string> Pieces(string word, Func<string, bool> fits)
    {
        if (fits(word)) return [word + " "];
        var starts = StringInfo.ParseCombiningCharacters(word);
        return starts.Select((start, i) => i + 1 < starts.Length ? word.Substring(start, starts[i + 1] - start) : word.Substring(start) + " ");
    }

    private static List<string> Fill(List<string> pieces, Func<string, bool> fits)
    {
        var (parts, part) = (new List<string>(), "");
        foreach (var piece in pieces)
        {
            if (part != "" && !fits((part + piece).TrimEnd())) { parts.Add(part.TrimEnd()); part = ""; }
            part += piece;
        }
        parts.Add(part.TrimEnd());
        return parts;
    }
}
