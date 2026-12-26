using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace NullWave.Services.Sync;

/// <summary>Who knows more about one thing. Both: each device changed it without knowing of the other's change.</summary>
public enum SyncOrder { Same, Ours, Theirs, Both }

/// <summary>Counters per device as text, "a1b2:4,c3d4:9", in the order of the names. Compared without any clock (docs/guides/14-library-sync.md).</summary>
public static class SyncVersions
{
    private const int MaxDevices = 64;

    private static Dictionary<string, long> Read(string versions) => versions.Length == 0 ? [] : versions.Split(',')
        .Select(p => p.Split(':')).ToDictionary(p => p[0], p => long.Parse(p[1], NumberStyles.None, CultureInfo.InvariantCulture), StringComparer.Ordinal);

    private static string Write(Dictionary<string, long> counters) =>
        string.Join(',', counters.OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => string.Create(CultureInfo.InvariantCulture, $"{c.Key}:{c.Value}")));

    public static SyncOrder Compare(string ours, string theirs)
    {
        if (ours == theirs) return SyncOrder.Same;
        var (a, b) = (Read(ours), Read(theirs));
        var weKnowMore = a.Any(c => c.Value > b.GetValueOrDefault(c.Key));
        var theyKnowMore = b.Any(c => c.Value > a.GetValueOrDefault(c.Key));
        return (weKnowMore, theyKnowMore) switch { (true, true) => SyncOrder.Both, (true, false) => SyncOrder.Ours, (false, true) => SyncOrder.Theirs, _ => SyncOrder.Same };
    }

    /// <summary>Knows everything that both know.</summary>
    public static string Merge(string a, string b)
    {
        if (a == b) return a;
        var all = Read(a);
        foreach (var (device, count) in Read(b)) all[device] = Math.Max(count, all.GetValueOrDefault(device));
        return Write(all);
    }

    /// <summary>One more change by this device.</summary>
    public static string Raise(string versions, string device, long count)
    {
        var all = Read(versions);
        all[device] = count;
        return Write(all);
    }

    public static long CountOf(string versions, string device) => versions.Contains(device, StringComparison.Ordinal) ? Read(versions).GetValueOrDefault(device) : 0;

    /// <summary>True for text that the other methods can read. For everything that comes from another device.</summary>
    public static bool IsValid(string? versions)
    {
        if (string.IsNullOrEmpty(versions) || versions.Length > MaxDevices * 40) return false;
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var part in versions.Split(','))
        {
            var colon = part.IndexOf(':');
            if (!IsName(colon < 0 ? "" : part[..colon]) || !names.Add(part[..colon]) || part.Length - colon - 1 is < 1 or > 15 || !part.AsSpan(colon + 1).ContainsOnlyDigits()) return false;
        }
        return names.Count <= MaxDevices;
    }

    /// <summary>A device id: 4 to 24 small letters and digits.</summary>
    public static bool IsName(string? id) => id is { Length: >= 4 and <= 24 } && id.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9');

    private static bool ContainsOnlyDigits(this ReadOnlySpan<char> text)
    {
        foreach (var c in text) if (c is < '0' or > '9') return false;
        return true;
    }
}
