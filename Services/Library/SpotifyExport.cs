using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NullWave.Services;

/// <param name="Name">Empty for the liked songs: the window names them.</param>
/// <param name="Skipped">Podcasts, local files and broken entries.</param>
public sealed record SpotifyList(string Name, IReadOnlyList<M3uEntry> Songs, int Skipped, bool IsLiked = false);

/// <summary>
/// Reads the playlists and liked songs from the copy of the account data that Spotify gives everybody. The ZIP also
/// holds payments, addresses and messages: only the playlist files are opened, and nothing is unpacked to the disk.
/// </summary>
public static partial class SpotifyExport
{
    /// <summary>For all files together, counted while reading: the sizes written in a ZIP cannot be trusted.</summary>
    public const long MaxFileBytes = 50 * 1024 * 1024;

    [GeneratedRegex(@"^(?:Playlist(\d{0,9})|YourLibrary)\.json$", RegexOptions.IgnoreCase)]
    private static partial Regex WantedFile();

    /// <summary>Reads the ZIP, or one JSON file out of it. <see cref="InvalidDataException"/> when there are no playlists in it.</summary>
    public static IReadOnlyList<SpotifyList> Read(string path)
    {
        var lists = new List<SpotifyList>();
        using var file = File.OpenRead(path);
        var left = MaxFileBytes;
        if (file.ReadByte() == 'P' && file.ReadByte() == 'K')
        {
            file.Position = 0;
            using var zip = new ZipArchive(file, ZipArchiveMode.Read);
            var wanted = zip.Entries.Select(e => (Entry: e, Match: WantedFile().Match(e.Name))).Where(f => f.Match.Success)
                .OrderBy(f => f.Match.Groups[1].Success ? 0 : 1).ThenBy(f => int.TryParse(f.Match.Groups[1].Value, out var n) ? n : 0);
            foreach (var (entry, _) in wanted)
            {
                using var stream = entry.Open();
                lists.AddRange(Parse(ReadAll(stream, ref left)));
            }
        }
        else
        {
            file.Position = 0;
            lists.AddRange(Parse(ReadAll(file, ref left)));
        }
        return lists.Count > 0 ? lists : throw new InvalidDataException("There are no playlists in this file.");
    }

    private static MemoryStream ReadAll(Stream from, ref long left)
    {
        var all = new MemoryStream();
        var buffer = new byte[81920];
        while (from.Read(buffer) is > 0 and var read)
        {
            if ((left -= read) < 0) throw new InvalidDataException("The playlist file is too large.");
            all.Write(buffer, 0, read);
        }
        all.Position = 0;
        return all;
    }

    private static List<SpotifyList> Parse(MemoryStream json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json); // from a stream: skips a byte-order mark
            var lists = Items(doc.RootElement, "playlists").Where(p => p.ValueKind == JsonValueKind.Object)
                .Select(p => List(Text(p, "name") ?? "Spotify", Items(p, "items").Select(i => Child(i, "track")), "trackName", "artistName", "albumName")).ToList();
            var liked = List("", Items(doc.RootElement, "tracks"), "track", "artist", "album") with { IsLiked = true };
            if (liked.Songs.Count > 0) lists.Add(liked);
            return lists;
        }
        catch (JsonException ex) { throw new InvalidDataException("The playlist file is damaged.", ex); }
    }

    private static SpotifyList List(string name, IEnumerable<JsonElement> items, string title, string artist, string album)
    {
        var songs = new List<M3uEntry>();
        var skipped = 0;
        foreach (var item in items)
        {
            if (Text(item, title) is { } t && Text(item, artist) is { } a) songs.Add(new M3uEntry("", false, PlainTitle(t), a, null) { Album = Text(item, album) });
            else skipped++;
        }
        return new SpotifyList(name, songs, skipped);
    }

    private static JsonElement Child(JsonElement el, string name) => el.ValueKind == JsonValueKind.Object && el.TryGetProperty(name, out var v) ? v : default;

    private static IEnumerable<JsonElement> Items(JsonElement el, string name) => Child(el, name) is { ValueKind: JsonValueKind.Array } list ? list.EnumerateArray() : [];

    private static string? Text(JsonElement el, string name)
    {
        if (Child(el, name) is not { ValueKind: JsonValueKind.String } v) return null;
        try { return v.GetString()?.Trim() is { Length: > 0 } text ? text : null; }
        catch (InvalidOperationException) { return null; } // half a character: "\ud800"
    }

    private const string Same = @"(?:(?:\d{4}\s+)?(?:digital(?:ly)?\s+)?remaster(?:ed)?(?:\s+version)?(?:\s+\d{4})?|radio edit|single version|album version|from\s+[""“].*)";

    // Spotify writes the version after a dash. "with" only in lower case: "Dancing (With Myself)" is a title.
    [GeneratedRegex(@"\s+[-–—]\s+" + Same + @"$|\s*[\(\[](?:" + Same + @"|(?:feat|ft|featuring)\b.*|(?-i:with\s).*)[\)\]]$", RegexOptions.IgnoreCase)]
    private static partial Regex Addition();

    /// <summary>The title without guests and without what does not change the sound ("- Remastered 2011"). A live version or a remix stays one.</summary>
    internal static string PlainTitle(string title)
    {
        while (Addition().Replace(title, "").Trim() is { Length: > 0 } shorter && shorter != title) title = shorter;
        return title;
    }
}
