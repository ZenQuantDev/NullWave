using System;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Serilog;

namespace NullWave.Helpers;

/// <summary>
/// Station playlists (.pls, .m3u): small text files that name the real stream. LibVLC reads one as a list, so playing its
/// address directly ends at once with no sound. .m3u8 is left alone: that is HLS, which LibVLC plays itself.
/// </summary>
public static class StationPlaylist
{
    // The size limit also stops a server that sends an endless stream under a playlist name.
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 64 * 1024 };

    /// <summary>True for a web address that ends in .pls or .m3u.</summary>
    public static bool IsPlaylist(string url) =>
        IsWeb(url) && new Uri(url).AbsolutePath is var file &&
        (file.EndsWith(".pls", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".m3u", StringComparison.OrdinalIgnoreCase));

    /// <summary>The first stream the playlist at this address names, or null when it cannot be read or names none.</summary>
    public static async Task<string?> FetchFirstStreamAsync(string url)
    {
        try { return FirstStream(await Http.GetStringAsync(url).ConfigureAwait(false)); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            Log.Warning("[Radio] Station playlist {Url} could not be read: {Reason}", url.Split('?')[0], ex.Message);
            return null;
        }
    }

    /// <summary>"File1=address" lines (.pls) or bare lines (.m3u). Only web addresses count: a server must not make the player open a local file.</summary>
    internal static string? FirstStream(string text) =>
        text.Split('\n').Select(line => line.Trim())
            .Select(line => line.StartsWith("File", StringComparison.OrdinalIgnoreCase) && line.IndexOf('=') is > 0 and var eq ? line[(eq + 1)..].Trim() : line)
            .FirstOrDefault(IsWeb);

    private static bool IsWeb(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
