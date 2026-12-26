using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using Serilog;
using SkiaSharp;

namespace NullWave.Services;

/// <summary>
/// Covers picked by hand. The image is stored as art/custom_{id}_{ticks}.jpg (automatic refreshes skip
/// that prefix) and embedded in the audio file. The automatic cover is kept as art/orig_{id} so Reset
/// can bring it back.
/// </summary>
public partial class LibraryService
{
    internal const int MaxCoverWidth = 1200;

    /// <summary>Re-encodes any image SkiaSharp reads (jpg/png/webp/…) to a JPEG at most 1200px wide.</summary>
    internal static byte[] EncodeCoverJpeg(string imagePath)
    {
        using var src = ImageLoad.Upright(imagePath, SKColors.White)
            ?? throw new InvalidDataException($"Not a readable image: {Path.GetFileName(imagePath)}");
        return ToJpeg(src, MaxCoverWidth);
    }

    private static byte[] ToJpeg(SKBitmap src, int maxWidth)
    {
        using var scaled = src.Width > maxWidth
            ? src.Resize(new SKImageInfo(maxWidth, Math.Max(1, src.Height * maxWidth / src.Width)), SKSamplingOptions.Default)
            : null;
        using var data = (scaled ?? src).Encode(SKEncodedImageFormat.Jpeg, 90);
        return data.ToArray();
    }

    /// <summary>The picture to put inside a file for the "Cover inside audio files" setting; null = none.
    /// Returns <paramref name="picture"/> itself when there is nothing to change.</summary>
    internal static byte[]? FitCover(byte[] picture, int size)
    {
        if (size < 0) return null;
        if (size == 0) return picture;
        using var src = ImageLoad.Upright(picture, SKColors.White);
        return src == null || src.Width <= size ? picture : ToJpeg(src, size);
    }

    private readonly object _coverFileLock = new();

    /// <summary>Applies the setting to a file that was just downloaded. The library cover is read from the file
    /// first when the track has none yet, so it stays as it was.</summary>
    public async Task ApplyEmbeddedCoverSettingAsync(Track t)
    {
        var size = _prefs?.Current.EmbeddedCoverSize ?? 0;
        if (size == 0 || _metadata == null || string.IsNullOrEmpty(t.FilePath) || !File.Exists(t.FilePath) || !CanWriteTags(t.FilePath)) return;
        try
        {
            if (string.IsNullOrEmpty(t.AlbumArtPath) && await _metadata.ExtractAlbumArtAsync(t.FilePath) is { Length: > 0 } art)
            {
                t.AlbumArtPath = art;
                Update(t);
            }

            var path = t.FilePath;
            await Task.Run(() =>
            {
                lock (_coverFileLock) // a playlist import and the player can both finish the same download
                {
                    byte[]? picture;
                    using (var file = TagLib.File.Create(path))
                        picture = file.Tag.Pictures.FirstOrDefault()?.Data?.Data;
                    if (picture == null) return;
                    var fitted = FitCover(picture, size);
                    if (!ReferenceEquals(fitted, picture)) MetadataService.EmbedCover(path, fitted);
                }
            });
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[Covers] Could not apply the cover size to {Path}", t.FilePath);
        }
    }

    /// <summary>Gives every track the image at <paramref name="imagePath"/>. Throws if the image cannot be read.</summary>
    public int SetCustomArt(IReadOnlyList<Track> tracks, string imagePath)
    {
        var jpeg = EncodeCoverJpeg(imagePath);
        Directory.CreateDirectory(NullWavePaths.ArtCacheDir);
        var ticks = DateTime.UtcNow.Ticks; // new name each time: the image cache is keyed by path

        foreach (var t in tracks) GiveCustomArt(t, jpeg, ".jpg", jpeg, ticks);

        StateVersion++;
        OnLibraryChanged();
        Log.Information("[Covers] Custom cover set on {Count} track(s)", tracks.Count);
        return tracks.Count;
    }

    private void GiveCustomArt(Track t, byte[] picture, string extension, byte[] jpeg, long ticks)
    {
        var old = t.AlbumArtPath;
        // A cut or split part shares its source's cover; the source's original becomes the part's too.
        if (NullWavePaths.IsCustomArt(old) && FindOriginalArt(t) == null && FindOriginal(OwnerId(old!)) is { } sourceOrig)
            CopyArt(sourceOrig, $"orig_{t.Id:N}{Path.GetExtension(sourceOrig)}");
        if (!NullWavePaths.IsUserArt(old) && !string.IsNullOrEmpty(old) && File.Exists(old) && FindOriginalArt(t) == null)
            CopyArt(old, $"orig_{t.Id:N}{Path.GetExtension(old)}");

        var dest = Path.Combine(NullWavePaths.ArtCacheDir, $"custom_{t.Id:N}_{ticks}{extension}");
        File.WriteAllBytes(dest, picture);
        t.AlbumArtPath = dest;
        if (NullWavePaths.IsCustomArt(old) && !ArtInUse(old!)) DeleteArtFile(old!);

        EmbedIfAllowed(t, jpeg);
        _db.Update(t);
    }

    /// <summary>Puts the automatic cover back on tracks that have a custom one.</summary>
    public int ResetArt(IReadOnlyList<Track> tracks)
    {
        int reset = 0;
        bool needsRefetch = false;
        foreach (var t in tracks.Where(t => NullWavePaths.IsCustomArt(t.AlbumArtPath)))
        {
            var custom = t.AlbumArtPath!;
            var owner = OwnerId(custom);
            var orig = FindOriginalArt(t) ?? FindOriginal(owner);
            if (orig != null)
            {
                // Leave the orig_ name behind so automatic refreshes may replace it again.
                var restored = Path.Combine(NullWavePaths.ArtCacheDir, $"auto_{t.Id:N}_{DateTime.UtcNow.Ticks}{Path.GetExtension(orig)}");
                // Another song with a cover made from the same original still needs it. The file goes in
                // place before the track is told: the screen loads it as soon as the path changes.
                var name = Path.GetFileNameWithoutExtension(orig)["orig_".Length..];
                if (OriginalNeeded(name, except: t)) File.Copy(orig, restored);
                else File.Move(orig, restored);
                t.AlbumArtPath = restored;
                byte[]? jpeg = null;
                try { jpeg = EncodeCoverJpeg(restored); } catch (Exception ex) { Log.Warning(ex, "[Covers] Could not re-encode {Path}", restored); }
                EmbedIfAllowed(t, jpeg);
            }
            else
            {
                t.AlbumArtPath = null;
                EmbedIfAllowed(t, null);
                needsRefetch = true;
            }
            if (!ArtInUse(custom)) DeleteArtFile(custom);
            DeleteEditFiles(t);
            _db.Update(t);
            reset++;
        }

        if (reset == 0) return 0;
        StateVersion++;
        OnLibraryChanged();
        if (needsRefetch) RebackfillThumbnails();
        Log.Information("[Covers] Cover reset on {Count} track(s)", reset);
        return reset;
    }

    /// <summary>
    /// Deletes hand-picked cover files nothing uses any more: custom_/auto_ files no track points at,
    /// and orig_ backups whose track is gone or no longer has a custom cover. Runs at startup, after the
    /// in-session Undo window for deleted tracks has closed.
    /// </summary>
    internal int SweepUnusedUserArt()
    {
        var dir = NullWavePaths.ArtCacheDir;
        // An unread or just-restored (older) library would make covers it does not know about look unused.
        if (_db.LoadFailed || _db.RecentlyReplaced || !Directory.Exists(dir)) return 0;
        lock (_tracksLock) if (_tracks.Count == 0) return 0; // an empty library would make every cover look unused
        // Files first, tracks second: a cover saved while this runs is either not listed or already in use.
        var files = Directory.GetFiles(dir);
        HashSet<string> inUse;
        HashSet<string> keepOrig;
        HashSet<string> keepEdit;
        lock (_tracksLock)
        {
            inUse = _tracks.Where(t => !string.IsNullOrEmpty(t.AlbumArtPath))
                .Select(t => Path.GetFileName(t.AlbumArtPath!)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            keepEdit = _tracks.Where(t => NullWavePaths.IsCustomArt(t.AlbumArtPath))
                .SelectMany(t => new[] { $"src_{t.Id:N}", $"edit_{t.Id:N}" })
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            keepOrig = _tracks.Where(t => NullWavePaths.IsCustomArt(t.AlbumArtPath))
                .SelectMany(t => new[] { $"orig_{t.Id:N}", $"orig_{OwnerId(t.AlbumArtPath!)}" })
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        int deleted = 0;
        foreach (var path in files)
        {
            var name = Path.GetFileName(path);
            bool unused =
                (name.StartsWith("custom_", StringComparison.OrdinalIgnoreCase) || name.StartsWith("auto_", StringComparison.OrdinalIgnoreCase))
                    ? !inUse.Contains(name)
                : name.StartsWith("orig_", StringComparison.OrdinalIgnoreCase) ? !keepOrig.Contains(Path.GetFileNameWithoutExtension(name))
                : (name.StartsWith("src_", StringComparison.OrdinalIgnoreCase) || name.StartsWith("edit_", StringComparison.OrdinalIgnoreCase))
                    && !keepEdit.Contains(Path.GetFileNameWithoutExtension(name));
            if (!unused) continue;
            DeleteArtFile(path);
            deleted++;
        }
        if (deleted > 0) Log.Information("[Covers] Removed {Count} unused cover file(s)", deleted);
        return deleted;
    }

    /// <summary>Covers saved before the border trim keep dark lines, or the whole 16:9 frame around a square picture.
    /// Runs at startup; a second run changes nothing.</summary>
    /// <summary>The start-up pass: only covers newer than the last one are read. Rename the mark when the trim rules change.</summary>
    internal int SquareNewCovers()
    {
        var mark = Path.Combine(NullWavePaths.DataDir, "covers-squared");
        var started = DateTime.UtcNow;
        var squared = SquareSavedCovers(File.Exists(mark) ? File.GetLastWriteTimeUtc(mark) : default);
        // A library that could not be read, or is empty, has not been looked at.
        lock (_tracksLock) if (_db.LoadFailed || _db.RecentlyReplaced || _tracks.Count == 0) return squared;
        try
        {
            File.WriteAllText(mark, "");
            File.SetLastWriteTimeUtc(mark, started);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Debug(ex, "[Covers] The next start looks at all covers again"); }
        return squared;
    }

    internal int SquareSavedCovers(DateTime since = default)
    {
        List<string> covers;
        lock (_tracksLock) covers = _tracks.Select(t => t.AlbumArtPath).Where(p => !string.IsNullOrEmpty(p) && !NullWavePaths.IsUserArt(p))
            .Select(p => p!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        int squared = 0;
        foreach (var path in covers)
        {
            // Only the header is read of a square or tall cover. A file that only looks like one of NullWave's
            // (someone's own picture beside their music) is never touched.
            if (!path.StartsWith(NullWavePaths.ArtCacheDir, StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) continue;
            if (File.GetLastWriteTimeUtc(path) <= since && File.GetCreationTimeUtc(path) <= since) continue;
            bool wide;
            using (var codec = SkiaSharp.SKCodec.Create(path))
            {
                if (codec == null) continue;
                int off = codec.Info.Width - codec.Info.Height;
                wide = off > codec.Info.Height / 50;
                if (off == 0 || (!wide && Math.Abs(off) > Math.Min(codec.Info.Width, codec.Info.Height) / 50)) continue;
            }
            // A wide cover changes only when a square picture is inside it: real 16:9 art is never cut.
            if (!ThumbnailCropper.TrimLetterboxInPlace(path, onlyToSquare: wide)) continue;
            ThumbSidecar.DeleteFor(path);
            squared++;
        }
        if (squared > 0) Log.Information("[Covers] Made {Count} cover(s) square", squared);
        return squared;
    }

    private static string? FindOriginalArt(Track t) => FindOriginal(t.Id.ToString("N"));

    private static string? FindOriginal(string id)
    {
        var dir = NullWavePaths.ArtCacheDir;
        return id.Length > 0 && Directory.Exists(dir) ? Directory.EnumerateFiles(dir, $"orig_{id}.*").FirstOrDefault() : null;
    }

    /// <summary>The song a "custom_{id}_{ticks}" cover was first made for; empty for any other name.</summary>
    private static string OwnerId(string art)
    {
        var parts = Path.GetFileNameWithoutExtension(art).Split('_');
        return parts.Length == 3 && Guid.TryParseExact(parts[1], "N", out _) ? parts[1] : "";
    }

    private bool ArtInUse(string path)
    {
        lock (_tracksLock) return _tracks.Any(t => string.Equals(t.AlbumArtPath, path, StringComparison.OrdinalIgnoreCase));
    }

    private bool OriginalNeeded(string id, Track except)
    {
        lock (_tracksLock)
            return _tracks.Any(t => t.Id != except.Id && NullWavePaths.IsCustomArt(t.AlbumArtPath)
                && (t.Id.ToString("N") == id || OwnerId(t.AlbumArtPath!) == id));
    }

    private static void CopyArt(string from, string name)
    {
        try { File.Copy(from, Path.Combine(NullWavePaths.ArtCacheDir, name), overwrite: true); }
        catch (Exception ex) { Log.Warning(ex, "[Covers] Could not copy {Path}", from); }
    }

    private static void DeleteArtFile(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch (Exception ex) { Log.Debug(ex, "[Covers] delete failed {Path}", path); }
        BitmapCacheService.InvalidatePath(path);
    }

    private void EmbedIfAllowed(Track t, byte[]? jpeg)
    {
        if (_metadata == null || string.IsNullOrEmpty(t.FilePath) || !File.Exists(t.FilePath)) return;
        if (!CanWriteTags(t.FilePath)) { Log.Debug("[Covers] TagWriteMode denied cover write for {Path}", t.FilePath); return; }
        MetadataService.EmbedCover(t.FilePath, jpeg == null ? null : FitCover(jpeg, _prefs?.Current.EmbeddedCoverSize ?? 0));
    }
}
