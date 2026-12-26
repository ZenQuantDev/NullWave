using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;

namespace NullWave.Services;

public sealed record M3uImportMatch(
    M3uEntry Entry,
    Track? MatchedTrack,
    M3uMatchType MatchType
);

public enum M3uMatchType
{
    NotFound,
    PathMatch,
    UrlMatch,
    ArtistTitleMatch
}

public sealed record M3uImportPreview(
    IReadOnlyList<M3uImportMatch> Matches,
    int TotalEntries,
    int MatchedCount,
    int MissingCount,
    string? PlaylistName
);

public class M3uImporter
{
    private readonly LibraryService _library;

    public M3uImporter(LibraryService library)
    {
        _library = library;
    }

    /// <summary>Reads a playlist file and matches each entry to a library track (by path or address), without changing anything.</summary>
    public M3uImportPreview Preview(string m3uPath)
    {
        var bytes = File.ReadAllBytes(m3uPath);
        var baseDir = Path.GetDirectoryName(m3uPath);
        var parsed = M3uParser.ParseBytes(bytes, baseDir);

        if (!parsed.Ok)
            return new M3uImportPreview(Array.Empty<M3uImportMatch>(), 0, 0, 0, null);

        return Match(parsed.Entries, parsed.PlaylistName);
    }

    /// <summary>The same for songs that do not come from a file.</summary>
    public M3uImportPreview Match(IReadOnlyList<M3uEntry> entries, string? playlistName) => Match(entries, playlistName, new LibraryIndex(_library.GetAll()));

    /// <summary>The same for many playlists at once: the library is read only once.</summary>
    public IReadOnlyList<M3uImportPreview> MatchAll(IEnumerable<IReadOnlyList<M3uEntry>> lists)
    {
        var index = new LibraryIndex(_library.GetAll());
        return lists.Select(entries => Match(entries, null, index)).ToList();
    }

    private static M3uImportPreview Match(IReadOnlyList<M3uEntry> entries, string? playlistName, LibraryIndex index)
    {
        var matches = entries.Select(index.FindMatch).ToList();
        var matchedCount = matches.Count(m => m.MatchType != M3uMatchType.NotFound);
        return new M3uImportPreview(matches, entries.Count, matchedCount, entries.Count - matchedCount, playlistName);
    }

    /// <summary>
    /// Library lookups built once per preview. Matching every entry against every track
    /// (path normalization + text normalization per pair) froze the UI on big playlists.
    /// First track wins on ties, as before.
    /// </summary>
    private sealed class LibraryIndex
    {
        private readonly Dictionary<string, Track> _byExactPath = new(StringComparer.Ordinal);
        private readonly Dictionary<string, Track> _byPath = new(StringComparer.OrdinalIgnoreCase); // a list from Windows may spell it differently
        private readonly Dictionary<string, Track> _byUrl = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<(string Title, string Artist), Track> _byName = new();
        private readonly Dictionary<string, List<(string Artist, Track Track)>> _byPlainTitle = new(StringComparer.Ordinal);

        public LibraryIndex(IReadOnlyList<Track> tracks)
        {
            foreach (var t in tracks)
            {
                if (!string.IsNullOrEmpty(t.FilePath) && TryGetFullPath(t.FilePath) is { } path)
                {
                    _byExactPath.TryAdd(path, t);
                    _byPath.TryAdd(path, t);
                }
                if (!string.IsNullOrEmpty(t.Url))
                    _byUrl.TryAdd(NormalizeUrl(t.Url), t);
                var artist = TrackNormalizer.NormalizeForCompare(t.Artist);
                _byName.TryAdd((TrackNormalizer.NormalizeForCompare(t.Title), artist), t);
                var plain = PlainTitle(t.Title);
                if (!_byPlainTitle.TryGetValue(plain, out var same)) _byPlainTitle[plain] = same = [];
                same.Add((artist, t));
            }
        }

        /// <summary>Finds the library track for one playlist entry: a file path or address first, then exact artist and title, then the title without suffixes like "(Radio Edit)".</summary>
        public M3uImportMatch FindMatch(M3uEntry entry)
        {
            if (!string.IsNullOrEmpty(entry.Target))
            {
                if (!entry.IsUrl && TryGetFullPath(entry.Target) is { } path
                    && (_byExactPath.TryGetValue(path, out var byPath) || _byPath.TryGetValue(path, out byPath)))
                    return new M3uImportMatch(entry, byPath, M3uMatchType.PathMatch);
                if (entry.IsUrl && _byUrl.TryGetValue(NormalizeUrl(entry.Target), out var byUrl))
                    return new M3uImportMatch(entry, byUrl, M3uMatchType.UrlMatch);
            }

            var titleNorm = entry.Title != null ? TrackNormalizer.NormalizeForCompare(entry.Title) : "";
            var artistNorm = entry.Artist != null ? TrackNormalizer.NormalizeForCompare(entry.Artist) : "";
            if (titleNorm.Length > 0 && artistNorm.Length > 0)
            {
                // Whole names only: "Love" must not take "Love of My Life".
                if (_byName.TryGetValue((titleNorm, artistNorm), out var byName))
                    return new M3uImportMatch(entry, byName, M3uMatchType.ArtistTitleMatch);
                // Then without "(Radio Edit)", "[Official Video]" and the like on either side.
                var plain = PlainTitle(entry.Title!);
                if (plain.Length > 0 && _byPlainTitle.TryGetValue(plain, out var same))
                    foreach (var (artist, track) in same)
                        if (artist.Contains(artistNorm, StringComparison.Ordinal))
                            return new M3uImportMatch(entry, track, M3uMatchType.ArtistTitleMatch);
            }

            return new M3uImportMatch(entry, null, M3uMatchType.NotFound);
        }

        private static string PlainTitle(string? title) =>
            TrackNormalizer.NormalizeForCompare(Regex.Replace(title ?? "", @"\s*[\(\[][^\(\)\[\]]*[\)\]]", ""));

        private static string? TryGetFullPath(string path)
        {
            try { return Path.GetFullPath(path); }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return null; }
        }
    }

    private static string NormalizeUrl(string url)
    {
        if (url.Contains("youtube.com") || url.Contains("youtu.be"))
        {
            try
            {
                var uri = new Uri(url);
                var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
                var videoId = query["v"];
                
                if (string.IsNullOrEmpty(videoId) && url.Contains("youtu.be/"))
                {
                    var parts = url.Split("youtu.be/");
                    if (parts.Length > 1)
                        videoId = parts[1].Split('?')[0];
                }
                
                return videoId != null ? $"youtube:{videoId}" : url;
            }
            catch
            {
                return url;
            }
        }
        
        return url;
    }
}