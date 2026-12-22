using System;
using System.Security.Cryptography;
using System.Text;

namespace NullWave.Models;

/// <summary>The best key that names the same song on any PC. <see cref="Track.Id"/> only means something on this install.</summary>
public static class TrackKey
{
    /// <summary>MusicBrainz recording, else fingerprint, else file contents. Null when none is known.</summary>
    public static string? For(Track track)
    {
        if (!string.IsNullOrWhiteSpace(track.MbRecordingId)) return "mb:" + track.MbRecordingId.Trim().ToLowerInvariant();
        // The fingerprint itself is case-sensitive, so it is hashed as it is.
        if (!string.IsNullOrWhiteSpace(track.Fingerprint))
            return "fp:" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(track.Fingerprint)))[..32];
        return string.IsNullOrWhiteSpace(track.ContentHash) ? null : "sha:" + track.ContentHash.Trim().ToLowerInvariant();
    }
}
