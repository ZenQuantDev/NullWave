using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace NullWave.Services;

/// <summary>One image of a wallpaper manifest. Url, Sha256, Bytes and the preview are used by downloaded catalog entries only; there, Theme is "dark", "bright" or "oled".</summary>
/// <param name="PreviewFile">A small picture beside <paramref name="Url"/>.</param>
public sealed record WallpaperImage(
    string Id, string File, int Width, int Height, string Theme,
    string Title, string Author, string Year, string Licence, string SourceUrl,
    string? Url = null, string? Sha256 = null, long Bytes = 0, string? PreviewFile = null, string? PreviewSha256 = null);

public sealed record WallpaperManifest(int Schema, IReadOnlyList<WallpaperImage> Images)
{
    /// <summary>What the list is for; the downloadable one says "wallpapers", so that another signed list cannot stand in for it.</summary>
    public string? Kind { get; init; }
    /// <summary>Grows with every published list: an older one is refused.</summary>
    public long Serial { get; init; }

    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };
    private static readonly Lazy<WallpaperManifest> _bundled = new(() =>
    {
        using var stream = typeof(WallpaperManifest).Assembly.GetManifestResourceStream("NullWave.Assets.Wallpapers.manifest.json")!;
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    });

    /// <summary>Licence and attribution data of the paintings shipped with the app.</summary>
    public static WallpaperManifest Bundled => _bundled.Value;

    /// <summary>Reads the picture list; throws when it is of another version.</summary>
    public static WallpaperManifest Parse(string json)
    {
        var manifest = JsonSerializer.Deserialize<WallpaperManifest>(json, Options);
        return manifest is { Schema: 1, Images: not null }
            ? manifest
            : throw new InvalidDataException("Unsupported wallpaper manifest");
    }

    public WallpaperImage? Find(string? id) =>
        Images.FirstOrDefault(image => string.Equals(image.Id, id, StringComparison.OrdinalIgnoreCase));
}
