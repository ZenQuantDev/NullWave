using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")] // one test opens a library
public sealed class SpotifyExportTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("nw-spotify-").FullName;

    public void Dispose() => Directory.Delete(_dir, true);

    // Shaped like the "Account data" file of a real account.
    private const string Playlists = """
        {"playlists":[
          {"name":"Road","lastModifiedDate":"2026-01-02","items":[
            {"track":{"trackName":"Creep","artistName":"Radiohead","albumName":"Pablo Honey","trackUri":"spotify:track:x"},"episode":null,"localTrack":null,"addedDate":"2026-01-02"},
            {"track":{"trackName":"Halo","artistName":"Beyoncé","albumName":"I Am"},"episode":null,"localTrack":null}]},
          {"name":"Empty","items":[]}]}
        """;

    private static string One(string name) => """{"playlists":[{"name":"NAME","items":[{"track":{"trackName":"T","artistName":"A"}}]}]}""".Replace("NAME", name);

    private string Zip(params (string Name, string Text)[] files)
    {
        var path = Path.Combine(_dir, Guid.NewGuid().ToString("N") + ".zip");
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (name, text) in files)
        {
            using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
            writer.Write(text);
        }
        return path;
    }

    private string Json(string text, bool bom = false)
    {
        var path = Path.Combine(_dir, Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, text, new UTF8Encoding(bom));
        return path;
    }

    private static void IsTheSample(System.Collections.Generic.IReadOnlyList<SpotifyList> lists)
    {
        Assert.Equal([("Road", 2), ("Empty", 0)], lists.Select(l => (l.Name, l.Songs.Count)));
        Assert.Equal([("Creep", "Radiohead", "Pablo Honey"), ("Halo", "Beyoncé", "I Am")], lists[0].Songs.Select(s => (s.Title, s.Artist, s.Album)));
        Assert.All(lists[0].Songs, s => Assert.Equal(("", false, null), (s.Target, s.IsUrl, s.DurationSeconds)));
        Assert.All(lists, l => Assert.Equal((0, false), (l.Skipped, l.IsLiked)));
    }

    [Fact]
    public void Playlists_come_with_their_songs_in_order() => IsTheSample(SpotifyExport.Read(Zip(("Spotify Account Data/Playlist1.json", Playlists), ("Spotify Account Data/Userdata.json", "{}"))));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_json_file_alone_works_too(bool bom) => IsTheSample(SpotifyExport.Read(Json(Playlists, bom)));

    [Fact]
    public void Playlist10_comes_after_Playlist2() => Assert.Equal(["first", "second", "tenth"],
        SpotifyExport.Read(Zip(("a/PLAYLIST10.JSON", One("tenth")), ("a/Playlist2.json", One("second")), ("a/Playlist1.json", One("first")))).Select(l => l.Name));

    [Fact]
    public void Liked_songs_are_a_list()
    {
        var lists = SpotifyExport.Read(Zip(("YourLibrary.json", """{"tracks":[{"artist":"Кино","album":"Группа крови","track":"Группа крови","uri":"spotify:track:y"},7],"albums":[]}"""), ("Playlist1.json", One("P"))));
        var liked = Assert.Single(lists, l => l.IsLiked);
        Assert.Equal(("", 1, 1), (liked.Name, liked.Songs.Count, liked.Skipped));
        Assert.Equal(("Группа крови", "Кино", "Группа крови"), (liked.Songs[0].Title, liked.Songs[0].Artist, liked.Songs[0].Album));

        foreach (var other in new[] { "{}", """{"tracks":{"a":1}}""", """{"tracks":[]}""", "[]" })
            Assert.DoesNotContain(SpotifyExport.Read(Zip(("YourLibrary.json", other), ("Playlist1.json", One("P")))), l => l.IsLiked);
    }

    [Fact]
    public void Entries_that_are_not_songs_are_skipped_and_counted()
    {
        var list = Assert.Single(SpotifyExport.Read(Json("""
            {"playlists":[{"name":"Mixed","items":[
              {"track":null,"episode":{"episodeName":"Talk","showName":"Show"},"localTrack":null},
              {"track":null,"episode":null,"localTrack":{"uri":"spotify:local:::x:1"}},
              null, 5,
              {"track":{"trackName":" ","artistName":"A"}},
              {"track":{"trackName":"\ud800","artistName":"A"}},
              {"track":{"trackName":"Song","artistName":"A","albumName":null}}]},
              3,{"name":"No items"}]}
            """)), l => l.Name == "Mixed");
        Assert.Equal((1, 6), (list.Songs.Count, list.Skipped));
        Assert.Null(list.Songs[0].Album);
    }

    [Fact]
    public void Only_the_playlist_files_are_opened() =>
        Assert.Single(SpotifyExport.Read(Zip(("d/Payments.json", "{broken"), ("d/MyPlaylist.json", "{broken"), ("d/Playlist1.json/x.json", "{broken"), ("d/Playlist1.json", One("P")))));

    [Fact]
    public void A_file_that_is_too_large_is_refused()
    {
        var path = Path.Combine(_dir, "big.zip");
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        using (var entry = zip.CreateEntry("Playlist1.json", CompressionLevel.Fastest).Open())
        {
            var zeros = new byte[1024 * 1024];
            for (var i = 0; i <= SpotifyExport.MaxFileBytes / zeros.Length; i++) entry.Write(zeros);
        }
        Assert.True(new FileInfo(path).Length < 1024 * 1024);
        Assert.Contains("large", Assert.Throws<InvalidDataException>(() => SpotifyExport.Read(path)).Message);
    }

    [Fact]
    public void Another_file_is_refused()
    {
        var picture = Path.Combine(_dir, "picture.zip");
        File.WriteAllBytes(picture, [0x89, 0x50, 0x4E, 0x47, 1, 2, 3]);
        foreach (var path in new[]
        {
            Zip(("Spotify Extended Streaming History/Streaming_History_Audio_2020.json", "[]")), Zip(), Zip(("Playlist1.json", "{broken")), Zip(("Playlist1.json", """{"playlists":[]}""")),
            Json("{}"), Json("[]"), Json(""), Json("""{"playlists":5}"""), picture
        })
            Assert.Throws<InvalidDataException>(() => SpotifyExport.Read(path));
    }

    [Theory]
    [InlineData("Bohemian Rhapsody - Remastered 2011", "Bohemian Rhapsody")]
    [InlineData("Bohemian Rhapsody - 2011 Remaster", "Bohemian Rhapsody")]
    [InlineData("Heroes - 2017 Remastered Version", "Heroes")]
    [InlineData("Heroes (Remastered)", "Heroes")]
    [InlineData("1979 - Remastered 2012", "1979")]
    [InlineData("Song - Radio Edit", "Song")]
    [InlineData("Song - Single Version", "Song")]
    [InlineData("Song - Album Version", "Song")]
    [InlineData("Shallow - From \"A Star Is Born\"", "Shallow")]
    [InlineData("Song (feat. Somebody) - Remastered 2011", "Song")]
    [InlineData("Song (with Somebody)", "Song")]
    [InlineData("Song [ft. Somebody]", "Song")]
    [InlineData("Creep - Live", "Creep - Live")]
    [InlineData("Creep - Live at Home - Remastered 2011", "Creep - Live at Home")]
    [InlineData("Creep - Acoustic", "Creep - Acoustic")]
    [InlineData("Song - Somebody Remix", "Song - Somebody Remix")]
    [InlineData("From Me to You", "From Me to You")]
    [InlineData("Dancing (With Myself)", "Dancing (With Myself)")]
    [InlineData("(feat. Nobody)", "(feat. Nobody)")]
    public void A_remaster_is_the_same_song(string title, string expected) => Assert.Equal(expected, SpotifyExport.PlainTitle(title));

    [Fact]
    public void A_remastered_song_is_found_in_the_library()
    {
        using var database = new DatabaseService();
        var library = new LibraryService(database, null, null, startBackgroundWork: false);
        var song = new Track { Title = "Bohemian Rhapsody", Artist = "Queen", Url = "https://example.com/bohemian" };
        Assert.True(library.Add(song));
        var list = SpotifyExport.Read(Json(One("P").Replace("\"T\"", "\"Bohemian Rhapsody - Remastered 2011\"").Replace("\"A\"", "\"Queen\"")))[0];
        try { Assert.Equal(song.Id, new M3uImporter(library).Match(list.Songs, list.Name).Matches[0].MatchedTrack?.Id); }
        finally { library.Remove(song.Id); }
    }
}
