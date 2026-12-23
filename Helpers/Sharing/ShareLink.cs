using System;
using System.Text.RegularExpressions;

namespace NullWave.Helpers;

/// <summary>
/// Foundation for future P2P track sharing + local-first profile sharing.
/// Track URIs embed the owner's Install ID (peer address) + track GUID:
///   nullwave://{installId}/track/{trackId}
/// Profile URIs embed a compressed, self-contained share payload:
///   nullwave://p/NW2.{base64url}.{signature}   (NW1. = legacy, unsigned)
/// When P2P lands, NullWave registers as the OS handler for this scheme.
/// </summary>
public static class ShareLink
{
    public const string Scheme = "nullwave";
    private const string ProfileHost = "p";

    /// <summary>True for a pasted share code that starts with NW1. or NW2. (no link around it).</summary>
    public static bool IsBarePayload(string s) =>
        s.StartsWith("NW1.", StringComparison.OrdinalIgnoreCase) || s.StartsWith("NW2.", StringComparison.OrdinalIgnoreCase);

    /// <summary>Builds a track link from the installation id and track id.</summary>
    public static string Track(string installId, Guid trackId) =>
        $"{Scheme}://{installId}/track/{trackId:N}";

    /// <summary>Reads a track link back into its installation id and track id; false if the scheme or path shape is wrong.</summary>
    public static bool TryParseTrack(string? uri, out string installId, out Guid trackId)
    {
        installId = string.Empty;
        trackId = Guid.Empty;
        if (!Uri.TryCreate(uri ?? "", UriKind.Absolute, out var u) ||
            !string.Equals(u.Scheme, Scheme, StringComparison.OrdinalIgnoreCase))
            return false;

        var parts = u.AbsolutePath.Trim('/').Split('/');
        if (parts.Length != 2 || !string.Equals(parts[0], "track", StringComparison.OrdinalIgnoreCase))
            return false;

        installId = u.Host;
        return Guid.TryParse(parts[1], out trackId);
    }

    /// <summary>
    /// Builds a profile deep-link from an encoded payload, tolerating payloads
    /// that already carry the scheme.
    /// </summary>
    public static string ProfileUri(string encodedPayload) =>
        encodedPayload.StartsWith(Scheme + ":", StringComparison.OrdinalIgnoreCase)
            ? encodedPayload
            : $"{Scheme}://{ProfileHost}/{encodedPayload}";

    /// <summary>
    /// Accepts either a full nullwave://p/... URI, any nullwave://p URI parsed
    /// loosely, or a bare "NW1...." payload string (manual entry from a card)
    /// and returns the encoded payload for ProfileShareService.Decode.
    /// </summary>
    public static bool TryParseProfile(string? input, out string encodedPayload)
    {
        encodedPayload = string.Empty;
        var raw = (input ?? "").Trim();
        if (raw.Length == 0) return false;

        // Full URI, prefix form
        var prefix = $"{Scheme}://{ProfileHost}/";
        if (raw.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            encodedPayload = raw[prefix.Length..].Trim();
            return encodedPayload.Length > 0;
        }

        // Full URI, parsed form (covers case/variations)
        if (Uri.TryCreate(raw, UriKind.Absolute, out var uri) &&
            string.Equals(uri.Scheme, Scheme, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(uri.Host, ProfileHost, StringComparison.OrdinalIgnoreCase))
        {
            encodedPayload = uri.AbsolutePath.Trim('/');
            return encodedPayload.Length > 0;
        }

        // Bare payload typed manually from a printed/shared card
        if (IsBarePayload(raw))
        {
            encodedPayload = raw;
            return true;
        }

        return false;
    }

    /// <summary>The website's "Install in NullWave" link: nullwave://plugin/install?id=&lt;plugin id&gt;, nothing else after it. The id is
    /// only looked up in the signed plugin list, so a web page cannot point the app at a file or address of its own.</summary>
    public static bool TryParsePluginInstall(string? uri, out string pluginId)
    {
        var match = Regex.Match(uri ?? "", @"^nullwave://plugin/install/?\?id=([a-z0-9][a-z0-9._-]{0,63})\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        pluginId = match.Groups[1].Value.ToLowerInvariant();
        return match.Success;
    }

    /// <summary>Any nullwave: link. A web page can open one, so it is never treated as an address to fetch.</summary>
    public static bool IsNullWaveLink(string? input) =>
        (input ?? "").Trim().TrimStart('<', '"', '\'').StartsWith(Scheme + ":", StringComparison.OrdinalIgnoreCase);

    /// <summary>True when the text is a valid profile link.</summary>
    public static bool IsProfileLink(string? input) => TryParseProfile(input, out _);
}