using System;
using System.Collections.Generic;
using System.Linq;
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
/// placeholder and nothing is fetched.
/// </summary>
public static partial class WallpaperCatalog
{
    public const string CatalogUrl = "https://catalog.invalid/wallpapers.json";
    public const long MaxImageBytes = 8 * 1024 * 1024;

    /// <summary>All downloaded pictures together.</summary>
    public const long MaxCacheBytes = 300 * 1024 * 1024;

    /// <summary>Removes the pictures that were not set for the longest time, until the rest fits.</summary>
    /// <param name="keep">Files that stay in any case.</param>
    public static void Prune(string dir, long maxBytes, IReadOnlySet<string> keep)
    {
        if (!Directory.Exists(dir)) return;
        var pictures = new DirectoryInfo(dir).EnumerateFiles().Where(f => SafeFileName().IsMatch(f.Name)).OrderBy(f => f.LastWriteTimeUtc).ToList();
        var total = pictures.Sum(f => f.Length);
        var kept = keep.Where(f => f.Length > 0).Select(Path.GetFullPath).ToHashSet(StringComparer.OrdinalIgnoreCase); // the settings may write a path another way
        foreach (var file in pictures.Where(f => !kept.Contains(f.FullName)))
        {
            if (total <= maxBytes) return;
            var length = file.Length;
            try { file.Delete(); total -= length; ThumbSidecar.DeleteFor(file.FullName); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // in use: next time
        }
    }

    public static bool IsAvailable => !new Uri(CatalogUrl).Host.EndsWith(".invalid", StringComparison.Ordinal);

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9_-]{0,63}\.(jpg|jpeg|png|webp)\z")]
    private static partial Regex SafeFileName();

    /// <summary>True when the entry has a safe file name, a https address and a hash.</summary>
    internal static bool IsUsable(string? file, string? url, string? sha256) =>
        SafeFileName().IsMatch(file ?? "") && Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && sha256 is { Length: 64 };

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
        try
        {
            await File.WriteAllBytesAsync(temp, bytes, token);
            File.Move(temp, target, overwrite: true);
        }
        catch
        {
            File.Delete(temp);
            throw;
        }
        return target;
    }
}
