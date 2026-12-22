using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace NullWave.Services;

/// <summary>The images of a slideshow folder and which one comes next. Only this folder (not its sub-folders), only formats the wallpaper import accepts, only files under its size limit.</summary>
public static class WallpaperSlideshow
{
    public const int MaxFiles = 2000;
    private static readonly string[] Extensions = [".png", ".jpg", ".jpeg", ".webp"];

    /// <summary>Usable images in name order (at most <see cref="MaxFiles"/>); empty when the folder is missing or unreadable.</summary>
    public static List<string> Images(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return [];
        try
        {
            // DirectoryInfo: on Windows the sizes come with the listing, not with one more disk read per file.
            return new DirectoryInfo(folder).EnumerateFiles()
                .Where(f => Extensions.Contains(f.Extension, StringComparer.OrdinalIgnoreCase))
                .Where(f => f.Length is > 0 and <= WallpaperImport.MaxBytes)
                .Select(f => f.FullName)
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .Take(MaxFiles)
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return []; }
    }

    /// <summary>The image after <paramref name="current"/> (wrapping round); the first one when current is not in the folder; null when the folder has no images.</summary>
    public static string? Next(string? folder, string? current)
    {
        var images = Images(folder);
        if (images.Count == 0) return null;
        var index = images.FindIndex(f => string.Equals(f, current, StringComparison.OrdinalIgnoreCase));
        return images[(index + 1) % images.Count];
    }
}
