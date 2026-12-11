using System;
using System.IO;
using System.Linq;
using System.Text;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class M3uParserTests
{
    [Fact]
    public void Parses_extinf_relative_paths_file_uris_and_urls()
    {
        var baseDir = Path.Combine(Path.GetTempPath(), "nw-m3u-base");
        var absolute = Path.Combine(Path.GetTempPath(), "abs song.mp3");
        var text = string.Join("\n",
            "#EXTM3U",
            "#PLAYLIST:Road Trip",
            "#EXTINF:215,Daft Punk - One More Time",
            "music/one.mp3",
            "#EXTINF:-1,Just A Title",
            new Uri(absolute).AbsoluteUri,
            "https://www.youtube.com/watch?v=abc123",
            "");

        var result = M3uParser.Parse(text, baseDir);

        Assert.True(result.Ok);
        Assert.Equal("Road Trip", result.PlaylistName);
        Assert.Equal(3, result.Entries.Count);

        var first = result.Entries[0];
        Assert.False(first.IsUrl);
        Assert.Equal(Path.GetFullPath(Path.Combine(baseDir, "music", "one.mp3")), first.Target);
        Assert.Equal("Daft Punk", first.Artist);
        Assert.Equal("One More Time", first.Title);
        Assert.Equal(215, first.DurationSeconds);

        var second = result.Entries[1];
        Assert.False(second.IsUrl);
        Assert.Equal(absolute, second.Target);
        Assert.Null(second.Artist);
        Assert.Equal("Just A Title", second.Title);
        Assert.Null(second.DurationSeconds); // -1 means "unknown"

        var third = result.Entries[2];
        Assert.True(third.IsUrl);
        Assert.Null(third.Title); // EXTINF applies to one entry only
    }

    [Fact]
    public void Rejects_hls_manifests()
        => Assert.False(M3uParser.Parse("#EXTM3U\n#EXT-X-VERSION:3\nseg1.ts", null).Ok);

    [Fact]
    public void Decodes_utf8_bom_and_falls_back_to_latin1()
    {
        var withBom = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Encoding.UTF8.GetBytes("Café")).ToArray();
        Assert.Equal("Café", M3uParser.Decode(withBom));
        Assert.Equal("Café", M3uParser.Decode(Encoding.Latin1.GetBytes("Café")));
    }
}

[Collection("Database")]
public sealed class M3uImporterTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "nw-m3u-import-" + Guid.NewGuid().ToString("N"));
    private readonly DatabaseService _db;
    private readonly LibraryService _library;

    public M3uImporterTests()
    {
        Directory.CreateDirectory(_root);
        _db = new DatabaseService();
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        _library = new LibraryService(_db, null, null, startBackgroundWork: false);
    }

    public void Dispose()
    {
        _library.Dispose();
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        _db.Dispose();
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    [Fact]
    public void Preview_matches_by_path_url_and_artist_title()
    {
        var file = Path.Combine(_root, "local.mp3");
        File.WriteAllBytes(file, new byte[] { 1, 2, 3 });
        var local = new Track { Title = "Local", Artist = "Me", FilePath = file };
        var video = new Track { Title = "Video", Artist = "Channel", Url = "https://www.youtube.com/watch?v=abc123" };
        var fuzzy = new Track { Title = "One More Time (Radio Edit)", Artist = "Daft Punk", Url = "https://example.com/omt" };
        Assert.True(_library.Add(local));
        Assert.True(_library.Add(video));
        Assert.True(_library.Add(fuzzy));

        var m3u = Path.Combine(_root, "list.m3u8");
        File.WriteAllText(m3u, string.Join("\n",
            "#EXTM3U",
            "local.mp3",                                   // relative path -> path match
            "https://youtu.be/abc123?si=tracking",        // same video, other URL form -> url match
            "#EXTINF:0,Daft Punk - One More Time",
            "missing/one-more-time.mp3",                   // no file -> artist/title match
            "#EXTINF:0,Daft Punk - One More",              // part of a title is not a match
            "missing/one-more.mp3",
            "#EXTINF:0,Nobody - Nothing",
            "missing/nothing.mp3"));                       // no match at all

        var preview = new M3uImporter(_library).Preview(m3u);

        Assert.Equal(5, preview.TotalEntries);
        Assert.Equal(3, preview.MatchedCount);
        Assert.Equal(2, preview.MissingCount);
        Assert.Equal((M3uMatchType.PathMatch, local.Id), (preview.Matches[0].MatchType, preview.Matches[0].MatchedTrack!.Id));
        Assert.Equal((M3uMatchType.UrlMatch, video.Id), (preview.Matches[1].MatchType, preview.Matches[1].MatchedTrack!.Id));
        Assert.Equal((M3uMatchType.ArtistTitleMatch, fuzzy.Id), (preview.Matches[2].MatchType, preview.Matches[2].MatchedTrack!.Id));
        Assert.Equal(M3uMatchType.NotFound, preview.Matches[3].MatchType);
    }
}
