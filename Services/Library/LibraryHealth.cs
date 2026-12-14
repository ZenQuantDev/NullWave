using System;
using System.Collections.Generic;
using System.Linq;
using NullWave.Models;

namespace NullWave.Services;

/// <summary>How many problems the library has, and one number for it: the share of songs with none.</summary>
public sealed record LibraryHealth(int Total, int Healthy, int MissingFiles, int NoCover, int NoArtist, int NoLength)
{
    /// <summary>0-100. An empty library scores 100: nothing is wrong. Never 100 while a song has a problem.</summary>
    public int Score => Total == 0 ? 100 : Math.Min(Healthy == Total ? 100 : 99, (int)Math.Round(100.0 * Healthy / Total));

    /// <summary>Songs and audiobooks only; radio streams have no file, cover or length to judge.</summary>
    public static LibraryHealth Compute(IEnumerable<Track> tracks, Func<string, bool> fileExists)
    {
        int total = 0, healthy = 0, missing = 0, noCover = 0, noArtist = 0, noLength = 0;
        foreach (var t in tracks.Where(t => !t.IsRadio))
        {
            total++;
            var gone = !string.IsNullOrEmpty(t.FilePath) && !fileExists(t.FilePath);
            var cover = string.IsNullOrEmpty(t.AlbumArtPath);
            var artist = string.IsNullOrWhiteSpace(t.Artist) || t.Artist.Equals("Unknown", StringComparison.OrdinalIgnoreCase)
                         || t.Artist.Equals("Unknown Artist", StringComparison.OrdinalIgnoreCase);
            var length = t.Duration <= TimeSpan.Zero;
            if (gone) missing++;
            if (cover) noCover++;
            if (artist) noArtist++;
            if (length) noLength++;
            if (!gone && !cover && !artist && !length) healthy++;
        }
        return new LibraryHealth(total, healthy, missing, noCover, noArtist, noLength);
    }
}
