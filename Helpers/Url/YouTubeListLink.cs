using System;

namespace NullWave.Helpers;

public enum YouTubeListKind { None, Mix, Playlist, Private }

public static class YouTubeListLink
{
    /// <summary>A YouTube auto-generated Mix (endless radio), on a watch page or a playlist page.</summary>
    public static bool IsMix(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var u)) return false;
        var q = System.Web.HttpUtility.ParseQueryString(u.Query);
        return IsMixList(q["list"], q["start_radio"]);
    }

    private static bool IsMixList(string? list, string? startRadio)
        => list?.StartsWith("RD", StringComparison.Ordinal) == true || startRadio == "1";

    /// <summary>For a link to one video that also names a list: what kind of list it is. Private means Liked or Watch later. None for every other link.</summary>
    public static YouTubeListKind Classify(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var u))
            return YouTubeListKind.None;
        var host = u.Host.ToLowerInvariant();
        var isShort = host == "youtu.be";
        if (!isShort && host != "youtube.com" && !host.EndsWith(".youtube.com")) return YouTubeListKind.None;

        var q = System.Web.HttpUtility.ParseQueryString(u.Query);
        var list = q["list"];
        if (string.IsNullOrEmpty(list)) return YouTubeListKind.None;

        var hasVideo = isShort
            ? u.AbsolutePath.Length > 1
            : u.AbsolutePath.Equals("/watch", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(q["v"]);
        if (!hasVideo) return YouTubeListKind.None;

        if (list is "LL" or "WL") return YouTubeListKind.Private;
        if (IsMixList(list, q["start_radio"])) return YouTubeListKind.Mix;
        return YouTubeListKind.Playlist;
    }
}