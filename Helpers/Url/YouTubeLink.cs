using System;
using System.Text.RegularExpressions;

namespace NullWave.Helpers;

/// <summary>The one place that reads the video id of a YouTube address.</summary>
public static partial class YouTubeLink
{
    // Letters, digits, "-" and "_"; anything else must not reach a file name or the API address.
    [GeneratedRegex(@"^[A-Za-z0-9_-]+\z")]
    private static partial Regex SafeId();

    /// <summary>The video id of a watch, short, live, embed or youtu.be link (also without https://). Null for playlists, channels and every other address.</summary>
    public static string? IdOf(string? url)
    {
        var text = (url ?? "").Trim();
        if (!text.Contains("://")) text = "https://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var u)) return null;

        var parts = u.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        string? id;
        if (u.Host == "youtu.be") id = parts is [var only] ? only : null;
        else if (u.Host != "youtube.com" && !u.Host.EndsWith(".youtube.com", StringComparison.Ordinal)) return null;
        else if (parts is ["watch"]) id = System.Web.HttpUtility.ParseQueryString(u.Query)["v"];
        else id = parts is ["shorts" or "live" or "embed", var second] ? second : null;

        return id != null && IsId(id) ? id : null;
    }

    public static bool IsId(string id) => SafeId().IsMatch(id);
}
