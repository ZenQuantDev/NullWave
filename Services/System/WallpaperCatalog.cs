using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;

namespace NullWave.Services;

/// <summary>
/// Core of the downloadable wallpaper catalog (decision D3). No catalog repository exists yet, so the URL is a
/// placeholder, nothing is fetched and no caller downloads anything.
/// shortcut: no cache cap or LRU pruning, add it when a real catalog is wired up.
/// </summary>
public static partial class WallpaperCatalog
{
    public const string CatalogUrl = "https://catalog.invalid/wallpapers.json";
    public const long MaxImageBytes = 8 * 1024 * 1024;

    public static bool IsAvailable => !new Uri(CatalogUrl).Host.EndsWith(".invalid", StringComparison.Ordinal);

    public static string CacheDir => Path.Combine(NullWavePaths.DataDir, "wallpaper-catalog");

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9_-]{0,63}\.(jpg|jpeg|png|webp)\z")]
    private static partial Regex SafeFileName();

    /// <summary>
    /// Downloads one catalog image into <paramref name="cacheDir"/> and returns its path. Only a file whose
    /// size and SHA-256 check out ever appears under its final name.
    /// </summary>
    public static async Task<string> DownloadAsync(HttpClient http, WallpaperImage image, string cacheDir, CancellationToken token = default)
    {
        if (!SafeFileName().IsMatch(image.File ?? string.Empty))
            throw new InvalidDataException("Unsafe wallpaper file name");
        if (!Uri.TryCreate(image.Url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidDataException("Wallpaper URL must be https");
        if (image.Sha256 is not { Length: 64 })
            throw new InvalidDataException("Wallpaper entry has no SHA-256");
        var limit = image.Bytes > 0 ? Math.Min(image.Bytes, MaxImageBytes) : MaxImageBytes;

        using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token);
        response.EnsureSuccessStatusCode();
        if (response.RequestMessage?.RequestUri is { } final && final.Scheme != Uri.UriSchemeHttps)
            throw new InvalidDataException("Wallpaper redirect left https");
        if (response.Content.Headers.ContentLength > limit)
            throw new InvalidDataException("Wallpaper is too large");

        // Read into memory (bounded by the limit) so nothing unverified touches the disk.
        using var buffer = new MemoryStream();
        await using (var source = await response.Content.ReadAsStreamAsync(token))
        {
            var chunk = new byte[81920];
            int read;
            while ((read = await source.ReadAsync(chunk, token)) > 0)
            {
                if (buffer.Length + read > limit) throw new InvalidDataException("Wallpaper is too large");
                buffer.Write(chunk, 0, read);
            }
        }

        var bytes = buffer.ToArray();
        if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(image.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Wallpaper SHA-256 mismatch");

        Directory.CreateDirectory(cacheDir);
        var target = Path.Combine(cacheDir, image.File!);
        var temp = target + ".part";
        await File.WriteAllBytesAsync(temp, bytes, token);
        File.Move(temp, target, overwrite: true);
        return target;
    }
}
