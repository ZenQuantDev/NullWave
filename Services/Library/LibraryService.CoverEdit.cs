using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using NullWave.Helpers;
using NullWave.Models;
using Serilog;
using SkiaSharp;

namespace NullWave.Services;

/// <summary>
/// Saved cover edits. The untouched picture is art/src_{id} and the settings art/edit_{id}.json; the result
/// is a new custom_ cover, so "Reset cover" works on it as on a picked one. The settings name the result they
/// made: once the track has another cover they no longer apply and the next edit starts from that cover.
/// </summary>
public partial class LibraryService
{
    private sealed record SavedEdit(string Result, CoverEdit Edit);

    /// <summary>The picture to edit and the settings to start from; no picture when the track has no local cover.</summary>
    public (string? Source, CoverEdit Edit) LoadCoverEdit(Track t)
    {
        var art = t.AlbumArtPath;
        if (string.IsNullOrEmpty(art) || !File.Exists(art)) return (null, new CoverEdit());
        try
        {
            var record = EditRecordPath(t);
            if (NullWavePaths.IsCustomArt(art) && File.Exists(record)
                && JsonSerializer.Deserialize<SavedEdit>(File.ReadAllText(record)) is { } saved
                && saved.Result == Path.GetFileName(art) && FindEditSource(t) is { } source)
                return (source, saved.Edit);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            Log.Warning(ex, "[Covers] Could not read the saved edit of {Title}", t.Title);
        }
        return (art, new CoverEdit());
    }

    /// <summary>Renders the edit from the untouched picture and makes it the track's cover. Throws if the picture cannot be read.</summary>
    public void SaveCoverEdit(Track t, CoverEdit edit)
    {
        var (source, _) = LoadCoverEdit(t);
        using var picture = source == null ? null : ImageLoad.Upright(source);
        if (picture == null) throw new InvalidDataException($"No readable cover for {t.Title}");

        using var rendered = edit.Render(picture);
        var bytes = edit.Encode(rendered);
        var jpeg = edit.Extension == ".jpg" ? bytes : (edit with { Format = ThumbnailEncoder.Jpeg }).Encode(rendered);

        Directory.CreateDirectory(NullWavePaths.ArtCacheDir);
        if (source == t.AlbumArtPath) // a new edit: keep what it starts from
        {
            var kept = File.ReadAllBytes(source!);
            DeleteEditFiles(t);
            File.WriteAllBytes(Path.Combine(NullWavePaths.ArtCacheDir, $"src_{t.Id:N}{Path.GetExtension(source)}"), kept);
        }
        GiveCustomArt(t, bytes, edit.Extension, jpeg, DateTime.UtcNow.Ticks);
        File.WriteAllText(EditRecordPath(t), JsonSerializer.Serialize(new SavedEdit(Path.GetFileName(t.AlbumArtPath!), edit)));

        StateVersion++;
        OnLibraryChanged();
        Log.Information("[Covers] Cover of {Title} edited", t.Title);
    }

    /// <summary>Cuts the flat dark bars off the covers that have them; returns how many changed.</summary>
    public int RemoveCoverBorders(IReadOnlyList<Track> tracks)
    {
        var changed = 0;
        foreach (var t in tracks)
        {
            try
            {
                var (source, edit) = LoadCoverEdit(t);
                using var picture = source == null ? null : ImageLoad.Upright(source);
                if (picture == null) continue;
                using var oriented = edit.Orient(picture);
                // Look inside the current crop, so a second run finds only what is still there.
                var area = edit.Pixels(oriented.Width, oriented.Height);
                using var current = new SKBitmap();
                if (!oriented.ExtractSubset(current, area)) continue;
                using var copy = current.Copy();
                var inner = CoverEdit.FindBorders(copy);
                if (inner == CropRect.Full) continue;

                var crop = new CropRect(edit.Crop.Left + inner.Left * edit.Crop.Width, edit.Crop.Top + inner.Top * edit.Crop.Height,
                    inner.Width * edit.Crop.Width, inner.Height * edit.Crop.Height);
                SaveCoverEdit(t, edit with { Crop = crop });
                changed++;
            }
            catch (Exception ex) { Log.Warning(ex, "[Covers] Could not remove the borders of {Title}", t.Title); }
        }
        return changed;
    }

    /// <summary>Saves the covers in another format and size, keeping each one's crop. Covers that are like this already are left alone; returns how many changed.</summary>
    public int ConvertCovers(IReadOnlyList<Track> tracks, string format, int maxSide, int quality)
    {
        var changed = 0;
        foreach (var t in tracks)
        {
            try
            {
                var (source, edit) = LoadCoverEdit(t);
                if (source == null) continue;
                var wanted = edit with { Format = format, MaxSide = maxSide, Quality = quality };
                if (source != t.AlbumArtPath && wanted == edit) continue;
                SaveCoverEdit(t, wanted);
                changed++;
            }
            catch (Exception ex) { Log.Warning(ex, "[Covers] Could not convert the cover of {Title}", t.Title); }
        }
        return changed;
    }

    private static string EditRecordPath(Track t) => Path.Combine(NullWavePaths.ArtCacheDir, $"edit_{t.Id:N}.json");

    private static string? FindEditSource(Track t) => Directory.Exists(NullWavePaths.ArtCacheDir)
        ? Directory.EnumerateFiles(NullWavePaths.ArtCacheDir, $"src_{t.Id:N}.*").FirstOrDefault()
        : null;

    private static void DeleteEditFiles(Track t)
    {
        if (!Directory.Exists(NullWavePaths.ArtCacheDir)) return;
        foreach (var f in Directory.GetFiles(NullWavePaths.ArtCacheDir, $"src_{t.Id:N}.*")) DeleteArtFile(f);
        DeleteArtFile(EditRecordPath(t));
    }
}
