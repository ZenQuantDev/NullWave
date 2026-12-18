using System;
using System.Collections.Generic;
using NullWave.Helpers;
using NullWave.Models;

namespace NullWave.Services;

public enum FileHealth { Ok, Missing, Changed }

/// <summary>Result of comparing the files on disk with the hashes NullWave stored when it wrote them.</summary>
public sealed record IntegrityReport(int Checked, IReadOnlyList<Track> Missing, IReadOnlyList<Track> Changed)
{
    public bool HasProblems => Missing.Count > 0 || Changed.Count > 0;

    /// <summary>Missing when the file is gone, Ok when its hash matches the stored one, otherwise Changed. The current hash is only computed when the file exists.</summary>
    public static FileHealth Classify(bool exists, string storedHash, Func<string> currentHash)
        => !exists ? FileHealth.Missing
         : string.Equals(storedHash, currentHash(), StringComparison.OrdinalIgnoreCase) ? FileHealth.Ok : FileHealth.Changed;

    /// <summary>
    /// A file can be fetched again when it came from a link yt-dlp can read. A chapter of a split mix is not one of them:
    /// its link points into the full video, which would bring back the whole mix as one file.
    /// </summary>
    public static bool CanRedownload(Track t)
        => !string.IsNullOrEmpty(t.Url) && SourceDetector.IsYtDlpSource(t.Source) && !t.Url.Contains("&t=", StringComparison.Ordinal);
}
