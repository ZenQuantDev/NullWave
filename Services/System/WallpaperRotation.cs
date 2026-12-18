using System;
using System.Collections.Generic;
using System.Linq;

namespace NullWave.Services;

/// <summary>Rotation of the bundled paintings. Preference values: "Off", "1", "5", "15", "60" (minutes), "Track".</summary>
public static class WallpaperRotation
{
    public const string Off = "Off";
    public const string Track = "Track";

    /// <summary>The rotation time for the options 1, 5, 15 or 60 minutes; null for anything else (off or per track).</summary>
    public static TimeSpan? Interval(string? option) =>
        option is "1" or "5" or "15" or "60" ? TimeSpan.FromMinutes(int.Parse(option, System.Globalization.CultureInfo.InvariantCulture)) : null;

    /// <summary>The painting after <paramref name="currentId"/> in gallery order; locked exclusives are never returned.</summary>
    public static string NextId(string? currentId, IEnumerable<string> unlocked)
    {
        var ids = WallpaperBuiltIns.Visible(unlocked).Select(definition => definition.Id).ToList();
        var index = ids.FindIndex(id => string.Equals(id, currentId, StringComparison.OrdinalIgnoreCase));
        return ids[(index + 1) % ids.Count];
    }
}
