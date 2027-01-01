using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using NullWave.Helpers;
using NullWave.Models;
using SkiaSharp;

namespace NullWave.Services.P2P;

/// <summary>One song of a list for another person: what it is and where to find it on the web. Never a file or its path.</summary>
public sealed record SharedSong(string Title, string Artist)
{
    public string? Album { get; init; }
    public int Number { get; init; }
    public int Seconds { get; init; }
    public string[]? Tags { get; init; }
    public string? Url { get; init; }
    public string? RecordingId { get; init; }
    /// <summary>The sender's own words and favorite mark; shown as theirs, never saved as the receiver's.</summary>
    public string? Note { get; init; }
    public bool Favorite { get; init; }
    public bool HasCover { get; init; }
}

/// <summary>A list of songs that one device sends to another (docs/PAIRING.md, step 5a). Everything that arrives is cleaned in <see cref="Decode"/>.</summary>
public sealed record SharedList(string Name, IReadOnlyList<SharedSong> Songs)
{
    public const int MaxSongs = 2000;
    public const int MaxBytes = 4 * 1024 * 1024;        // compressed, as sent
    private const int MaxPlainBytes = 16 * 1024 * 1024; // a small file that unpacks to gigabytes stops here
    public const int CoverSide = 256;
    public const int MaxCoverBytes = 40 * 1024;

    public string? Description { get; init; }

    private static readonly JsonSerializerOptions Json = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault };

    /// <summary>The songs that can be sent. Covers are asked for by position, so the list and its covers must both come from this.</summary>
    public static IEnumerable<Track> Sendable(IEnumerable<Track> tracks) => tracks.Where(t => !t.IsRadio && !string.IsNullOrWhiteSpace(t.Title)).Take(MaxSongs);

    /// <summary>What another person may see of these songs. Radio stations are left out; notes, favorite marks and covers only when asked for.</summary>
    public static SharedList From(string name, string? description, IEnumerable<Track> tracks, bool notes, bool favorites, bool covers) =>
        new(name, Sendable(tracks).Select(t => new SharedSong(t.Title, t.Artist)
        {
            Album = t.Album,
            Number = t.TrackNumber,
            Seconds = (int)t.Duration.TotalSeconds,
            Tags = t.Tags.Count > 0 ? [.. t.Tags] : null,
            Url = UrlGuard.IsPublicHttp(t.Url) ? t.Url : null,
            RecordingId = t.MbRecordingId,
            Note = notes ? t.Notes : null,
            Favorite = favorites && t.IsFavorite,
            HasCover = covers && File.Exists(t.AlbumArtPath),
        }).ToList()) { Description = description };

    public byte[] Encode()
    {
        using var packed = new MemoryStream();
        using (var zip = new GZipStream(packed, CompressionLevel.Optimal, leaveOpen: true)) JsonSerializer.Serialize(zip, this, Json);
        return packed.Length <= MaxBytes ? packed.ToArray() : throw new InvalidDataException("The list is too large to send.");
    }

    /// <summary>Reads a list from another device. Texts are shortened and cleaned, links must be public web addresses. Throws InvalidDataException for anything else.</summary>
    public static SharedList Decode(byte[] packed)
    {
        SharedList? list;
        try
        {
            using var zip = new GZipStream(new MemoryStream(packed), CompressionMode.Decompress);
            using var plain = new MemoryStream();
            var buffer = new byte[81920];
            for (int n; (n = zip.Read(buffer)) > 0;)
            {
                if (plain.Length + n > MaxPlainBytes) throw new InvalidDataException("The list is too large.");
                plain.Write(buffer, 0, n);
            }
            list = JsonSerializer.Deserialize<SharedList>(plain.ToArray(), Json);
        }
        catch (JsonException) { throw new InvalidDataException("Malformed list."); }
        if (list?.Songs is not { Count: > 0 and <= MaxSongs }) throw new InvalidDataException("Malformed list.");

        var songs = list.Songs.Where(s => !string.IsNullOrWhiteSpace(s?.Title)).Select(s => s with
        {
            Title = Clean(s.Title, 300) ?? "?",
            Artist = Clean(s.Artist, 300) ?? "Unknown",
            Album = Clean(s.Album, 300),
            Number = Math.Clamp(s.Number, 0, 9999),
            Seconds = Math.Clamp(s.Seconds, 0, 7 * 24 * 3600),
            Tags = s.Tags?.Take(10).Select(t => Clean(t, 40)).OfType<string>().ToArray(),
            Url = s.Url is { Length: <= 2000 } && UrlGuard.IsPublicHttp(s.Url) ? s.Url : null,
            RecordingId = Guid.TryParse(s.RecordingId, out var id) ? id.ToString() : null,
            Note = Clean(s.Note, 1000),
        }).ToList();
        return new SharedList(Clean(list.Name, 100) ?? "NullWave", songs) { Description = Clean(list.Description, 1000) };
    }

    /// <summary>No control or invisible direction characters, one line, bounded; null when nothing is left.</summary>
    internal static string? Clean(string? text, int max)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var clean = string.Concat(text.Take(max * 2).Select(c => char.IsControl(c) ? ' ' : c)
            .Where(c => char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format)).Trim();
        if (clean.Length > max) clean = clean[..(char.IsHighSurrogate(clean[max - 1]) ? max - 1 : max)];
        return clean.Length == 0 ? null : clean;
    }

    /// <summary>A small picture of a cover for sending; null when the file is not a picture.</summary>
    public static byte[]? SmallCover(string? path)
    {
        try
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            using var picture = ImageLoad.Upright(path, SKColors.White);
            return picture == null ? null : Small(picture);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>A received picture, decoded and saved again, so nothing hidden in the file survives; null for anything that is not a small picture.</summary>
    public static byte[]? CleanCover(byte[] received)
    {
        if (received.Length > MaxCoverBytes) return null;
        using (var data = SKData.CreateCopy(received))
        using (var codec = SKCodec.Create(data))
            if (codec == null || codec.Info.Width > 2 * CoverSide || codec.Info.Height > 2 * CoverSide) return null; // checked before it is unpacked
        using var picture = ImageLoad.Upright(received, SKColors.White);
        return picture == null ? null : Small(picture);
    }

    private static byte[]? Small(SKBitmap picture)
    {
        var scale = Math.Min(1.0, (double)CoverSide / Math.Max(picture.Width, picture.Height));
        using var small = picture.Resize(new SKImageInfo(Math.Max(1, (int)(picture.Width * scale)), Math.Max(1, (int)(picture.Height * scale))), new SKSamplingOptions(SKCubicResampler.Mitchell));
        foreach (var quality in (int[])[85, 60, 30])
        {
            using var jpeg = (small ?? picture).Encode(SKEncodedImageFormat.Jpeg, quality);
            if (jpeg?.Size <= MaxCoverBytes) return jpeg.ToArray();
        }
        return null;
    }
}
