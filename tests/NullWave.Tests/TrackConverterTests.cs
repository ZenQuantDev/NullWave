using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using SkiaSharp;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class TrackConverterTests : IDisposable
{
    private readonly DatabaseService _db = new();
    private readonly LibraryService _library;
    private readonly string _work = Path.Combine(Path.GetTempPath(), $"nw-convert-{Guid.NewGuid():N}");

    public TrackConverterTests()
    {
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
        Directory.CreateDirectory(_work);
        _library = new LibraryService(_db, null, new PreferencesService(), startBackgroundWork: false);
    }

    public void Dispose()
    {
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
        _db.Dispose();
        try { Directory.Delete(_work, true); } catch { }
    }

    private Track Song(string name, string ext = ".mp3")
    {
        var path = Path.Combine(_work, name + ext);
        File.WriteAllText(path, "sound of " + name);
        var track = new Track { Title = name, Artist = "Tester", FilePath = path, Source = TrackSource.Local, Duration = TimeSpan.FromSeconds(2), PlayCount = 3 };
        Assert.True(_library.Add(track));
        return track;
    }

    [Theory]
    [InlineData("a.mp3", "mp3", true)]
    [InlineData("a.MP3", "mp3", true)]
    [InlineData("a.m4b", "m4a", true)]
    [InlineData("a.flac", "mp3", false)]
    [InlineData(null, "mp3", false)]
    public void Songs_that_have_the_format_are_left_out(string? path, string format, bool already) =>
        Assert.Equal(already, TrackConverter.IsAlready(path, format));

    [Fact]
    public async Task The_library_changes_only_when_asked_and_the_originals_stay()
    {
        var (one, two, done) = (Song("one"), Song("two"), Song("three", ".opus"));
        var (before, text) = (one.FilePath!, File.ReadAllText(one.FilePath!));
        var converter = new TrackConverter(_library, (_, output, _) => { File.WriteAllText(output, "new"); return Task.FromResult(true); });
        var folder = Path.Combine(_work, "copies");

        var copies = await converter.ConvertAsync([one, two, done], new ConvertOptions("opus", ConvertQuality.Good, folder, false));
        Assert.Equal(new ConvertResult(2, 1, 0), copies);
        Assert.Equal(before, _db.LoadAll().Single(t => t.Id == one.Id).FilePath);
        Assert.Equal(2, Directory.GetFiles(folder).Length);

        await converter.ConvertAsync([one], new ConvertOptions("opus", ConvertQuality.Good, null, true));
        SpinWait.SpinUntil(() => _db.LoadAll().Single(t => t.Id == one.Id).FilePath != before, 5000); // saved in the background
        var now = _db.LoadAll().Single(t => t.Id == one.Id);
        Assert.Equal((Path.Combine(_work, "one.opus"), 3), (now.FilePath, now.PlayCount));
        Assert.Equal(text, File.ReadAllText(before));
    }

    [Fact]
    public async Task A_failed_song_leaves_no_file_and_two_songs_with_one_name_get_two_files()
    {
        var one = Song("same");
        Directory.CreateDirectory(Path.Combine(_work, "b"));
        var two = Song("b/same");
        var folder = Path.Combine(_work, "out");
        var failing = new TrackConverter(_library, (_, _, _) => Task.FromResult(false));
        Assert.Equal(new ConvertResult(0, 0, 2), await failing.ConvertAsync([one, two], new ConvertOptions("ogg", ConvertQuality.Best, folder, true)));
        Assert.Empty(Directory.GetFiles(folder));
        Assert.EndsWith(".mp3", one.FilePath);

        var working = new TrackConverter(_library, (_, output, _) => { File.WriteAllText(output, "new"); return Task.FromResult(true); });
        await working.ConvertAsync([one, two], new ConvertOptions("ogg", ConvertQuality.Best, folder, false));
        Assert.Equal(["same (2).ogg", "same.ogg"], Directory.GetFiles(folder).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Cancelling_stops_and_counts_nothing_as_failed()
    {
        using var cts = new CancellationTokenSource();
        var converter = new TrackConverter(_library, (_, _, _) => { cts.Cancel(); return Task.FromResult(false); });
        var result = await converter.ConvertAsync([Song("a"), Song("b")], new ConvertOptions("flac", ConvertQuality.Best, null, true), ct: cts.Token);
        Assert.Equal((0, 0), (result.Made, result.Failed));
        Assert.Empty(Directory.GetFiles(_work, "*.flac"));
    }

    [FfmpegTheory]
    [InlineData("mp3")]
    [InlineData("m4a")]
    [InlineData("ogg")]
    [InlineData("opus")]
    [InlineData("flac")]
    public async Task Tags_cover_and_lyrics_come_along(string format)
    {
        var source = Path.Combine(_work, "song.wav");
        if (format != "mp3") source = Path.ChangeExtension(source, ".mp3");
        var made = await ProcessRunner.RunAsync("ffmpeg", ["-hide_banner", "-y", "-f", "lavfi", "-i", "sine=duration=2:sample_rate=44100", source]);
        Assert.Equal(0, made.ExitCode);
        using (var bmp = new SKBitmap(50, 50))
        {
            bmp.Erase(SKColors.Teal);
            using var data = bmp.Encode(SKEncodedImageFormat.Jpeg, 90);
            using var file = TagLib.File.Create(source);
            (file.Tag.Title, file.Tag.Performers, file.Tag.Year, file.Tag.Genres, file.Tag.Lyrics, file.Tag.Composers, file.Tag.Disc) = ("old name", ["Old"], 1999, ["Jazz"], "[00:01.00]hello", ["Writer"], 2);
            file.Tag.Pictures = [new TagLib.Picture(new TagLib.ByteVector(data.ToArray())) { Type = TagLib.PictureType.FrontCover, MimeType = "image/jpeg" }];
            file.Save();
        }
        var track = new Track { Title = "Größe", Artist = "Tester", Album = "Songs", TrackNumber = 4, FilePath = source, Source = TrackSource.Local, Duration = TimeSpan.FromSeconds(2) };
        Assert.True(_library.Add(track));

        var result = await new TrackConverter(_library).ConvertAsync([track], new ConvertOptions(format, ConvertQuality.Small, null, true));
        Assert.Equal(new ConvertResult(1, 0, 0), result);
        Assert.EndsWith("song." + format, track.FilePath);
        using var to = TagLib.File.Create(track.FilePath);
        Assert.Equal(("Größe", "Tester", "Songs", 4u, 1999u, "Jazz"), (to.Tag.Title, to.Tag.JoinedPerformers, to.Tag.Album, to.Tag.Track, to.Tag.Year, to.Tag.FirstGenre));
        Assert.Equal(("Writer", 2u), (to.Tag.FirstComposer, to.Tag.Disc));
        Assert.Single(to.Tag.Pictures);
        Assert.InRange(to.Properties.Duration.TotalSeconds, 1.9, 2.2);
        Assert.Equal("hello", FileLyrics.Read(track.FilePath)!.Lines.Single().Text);
        Assert.True(File.Exists(source));
    }
}
