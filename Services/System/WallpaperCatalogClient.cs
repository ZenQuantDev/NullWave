using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Services.Plugins;
using NullWave.Services.Plugins.Store;
using Serilog;

namespace NullWave.Services;

/// <summary>Reads the signed list of downloadable wallpapers and their small previews. The last good list stays on disk.</summary>
/// <param name="dir">Its own folder: the list, the downloaded pictures and, in "previews", the small ones.</param>
public sealed class WallpaperCatalogClient(HttpClient http, string dir, string listUrl, string publicKey)
{
    public const string Kind = "wallpapers";
    public const int MaxListBytes = 1024 * 1024, MaxSignatureBytes = 1024, MaxPreviewBytes = 256 * 1024;

    /// <summary>The list from the network, or the last good one; null when there is neither.</summary>
    public async Task<WallpaperManifest?> LoadAsync(CancellationToken ct)
    {
        var saved = Saved();
        try
        {
            var json = await ReadAsync(listUrl, MaxListBytes, ct);
            var signature = Encoding.UTF8.GetString(await ReadAsync(listUrl + ".sig", MaxSignatureBytes, ct)).Trim();
            if (Check(json, signature) is { } list && !StoreSafety.IsRollback(saved?.Serial, list.Serial))
            {
                Directory.CreateDirectory(dir);
                await File.WriteAllBytesAsync(ListFile, json, ct);
                await File.WriteAllTextAsync(ListFile + ".sig", signature, ct);
                return list;
            }
            Log.Warning("[Wallpaper] The list of downloadable wallpapers is not signed for this, or older than the last one: not used");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException or OperationCanceledException && !ct.IsCancellationRequested)
        {
            Log.Information("[Wallpaper] The list of downloadable wallpapers could not be loaded: {Error}", ex.GetType().Name);
        }
        return saved;
    }

    private string ListFile => Path.Combine(dir, "wallpapers.json");

    private WallpaperManifest? Check(byte[] json, string signature)
    {
        if (!StoreSignature.Verify(json, signature, publicKey)) return null;
        try
        {
            var list = WallpaperManifest.Parse(Encoding.UTF8.GetString(json));
            return list.Kind != Kind ? null : list with
            {
                Images = list.Images.Where(i => i is not null && WallpaperCatalog.IsUsable(i.File, i.Url, i.Sha256) && WallpaperCatalog.IsUsable(i.PreviewFile, i.Url, i.PreviewSha256)
                        && new[] { i.Id, i.Title, i.Author, i.Year, i.Licence }.All(t => !string.IsNullOrWhiteSpace(t)) && i.SourceUrl?.StartsWith("https://", StringComparison.Ordinal) == true)
                    .DistinctBy(i => i.File, StringComparer.OrdinalIgnoreCase).ToList()
            };
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException) { return null; }
    }

    private async Task<byte[]> ReadAsync(string url, int limit, CancellationToken ct)
    {
        using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        var buffer = new byte[limit + 1];
        var read = await stream.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, ct);
        return read <= limit ? buffer[..read] : throw new InvalidDataException("The answer is too long");
    }
    /// <summary>The last good list on disk.</summary>
    public WallpaperManifest? Saved()
    {
        try { return File.Exists(ListFile + ".sig") ? Check(File.ReadAllBytes(ListFile), File.ReadAllText(ListFile + ".sig").Trim()) : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }
    /// <summary>The file of the small picture; null when it could not be loaded.</summary>
    public async Task<string?> PreviewAsync(WallpaperImage image, CancellationToken ct)
    {
        var small = image with { File = image.PreviewFile!, Url = new Uri(new Uri(image.Url!), image.PreviewFile).ToString(), Sha256 = image.PreviewSha256, Bytes = MaxPreviewBytes };
        try { return await GetAsync(small, Path.Combine(dir, "previews"), ct); }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException or OperationCanceledException && !ct.IsCancellationRequested)
        {
            Log.Debug("[Wallpaper] No preview: {Error}", ex.GetType().Name);
            return null;
        }
    }
    /// <summary>Where the picture is, or will be.</summary>
    public string FileOf(WallpaperImage image) => Path.Combine(dir, image.File);
    /// <summary>Downloads the picture unless it is there already.</summary>
    public Task<string> GetAsync(WallpaperImage image, CancellationToken ct) => GetAsync(image, dir, ct);

    /// <summary>Removes the pictures that do not fit any more.</summary>
    public void Prune(long maxBytes, IReadOnlySet<string> keep) => WallpaperCatalog.Prune(dir, maxBytes, keep);

    private async Task<string> GetAsync(WallpaperImage image, string folder, CancellationToken ct)
    {
        var file = Path.Combine(folder, image.File);
        if (File.Exists(file) && string.Equals(Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(file, ct))), image.Sha256, StringComparison.OrdinalIgnoreCase)) return file;
        return await WallpaperCatalog.DownloadAsync(http, image, folder, ct);
    }
}
