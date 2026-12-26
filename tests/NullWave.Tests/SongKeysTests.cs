using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class SongKeysTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("nw-keys-").FullName;
    private readonly DatabaseService _db;
    private readonly LibraryService _library;

    public SongKeysTests()
    {
        _db = new DatabaseService();
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        _library = new LibraryService(_db, null, null, startBackgroundWork: false);
    }

    public void Dispose()
    {
        _library.Dispose();
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        _db.Dispose();
        try { Directory.Delete(_dir, true); } catch { }
    }

    private async Task<string> Tone(string name, int hertz, params string[] codec)
    {
        var file = Path.Combine(_dir, name);
        var made = await ProcessRunner.RunAsync("ffmpeg", ["-v", "error", "-y", "-f", "lavfi", "-i", $"sine=frequency={hertz}:duration=3", .. codec, file], timeout: TimeSpan.FromSeconds(60));
        Assert.True(made.ExitCode == 0, made.StandardError);
        return file;
    }

    private Track Song(string name, string? key = null)
    {
        var file = Path.Combine(_dir, name + ".mp3");
        File.WriteAllText(file, name);
        var track = new Track { Title = name, Artist = "Artist", FilePath = file, ContentHash = key };
        Assert.True(_library.Add(track));
        return track;
    }

    private static Task<string?> Named(string file, CancellationToken ct) => Task.FromResult<string?>("key-" + Path.GetFileNameWithoutExtension(file));

    [Theory]
    [InlineData("a.mp3", "libmp3lame")]
    [InlineData("a.m4a", "aac")]
    [InlineData("a.flac", "flac")]
    [InlineData("a.opus", "libopus")]
    public async Task Tags_and_cover_do_not_change_the_key(string name, string codec)
    {
        var file = await Tone(name, 440, "-c:a", codec);
        var cover = await Tone("cover.png", 440, "-filter_complex", "color=red:s=300x300:d=1", "-frames:v", "1");
        var before = await SongKeys.HashAudioAsync(file, default);
        Assert.Matches("^[0-9a-f]{64}$", before);

        using (var tags = TagLib.File.Create(file))
        {
            tags.Tag.Title = "A much longer title than before";
            tags.Tag.Performers = ["Somebody"];
            tags.Tag.Pictures = [new TagLib.Picture(cover)];
            tags.Save();
        }
        Assert.Equal(before, await SongKeys.HashAudioAsync(file, default));
    }

    [Fact]
    public async Task Another_sound_has_another_key() =>
        Assert.NotEqual(await SongKeys.HashAudioAsync(await Tone("a.mp3", 440), default), await SongKeys.HashAudioAsync(await Tone("b.mp3", 880), default));

    [Fact]
    public async Task A_file_that_cannot_be_read_stays_empty()
    {
        var broken = Song("broken"); // text, not music
        var good = Song("good");
        await Tone("good.mp3", 440);
        Assert.Equal(1, await SongKeys.FillAsync(_library, SongKeys.HashAudioAsync, default));
        Assert.Null(broken.ContentHash);
        Assert.NotNull(good.ContentHash);
        Assert.Equal(good.ContentHash, _db.LoadAll().Single(t => t.Id == good.Id).ContentHash);
    }

    [Fact]
    public async Task Songs_that_have_a_key_are_left_alone()
    {
        Song("old", key: "kept");
        var asked = new List<string>();
        Song("new");
        await SongKeys.FillAsync(_library, (file, ct) => { asked.Add(Path.GetFileName(file)); return Named(file, ct); }, default);
        Assert.Equal(["new.mp3"], asked);
    }

    [Fact]
    public void Another_file_clears_the_key()
    {
        var song = Song("song", key: "kept");
        Assert.Equal("kept", _db.LoadAll().Single().ContentHash); // reading it back is not a change of file
        song.FilePath = Path.Combine(_dir, "other.mp3");
        Assert.Null(song.ContentHash);
    }

    [Fact]
    public async Task A_song_removed_meanwhile_does_not_come_back()
    {
        var gone = Song("gone");
        var stays = Song("stays");
        var saved = await SongKeys.FillAsync(_library, (file, ct) => { if (file == gone.FilePath) _library.Remove(gone.Id); return Named(file, ct); }, default);
        _db.FlushWrites();
        Assert.Equal(1, saved);
        Assert.Equal([stays.Id], _db.LoadAll().Select(t => t.Id));
    }

    [Fact]
    public async Task A_song_that_got_another_file_meanwhile_keeps_no_wrong_key()
    {
        var song = Song("song");
        await SongKeys.FillAsync(_library, (file, ct) => { song.FilePath = Path.Combine(_dir, "converted.flac"); return Named(file, ct); }, default);
        Assert.Null(song.ContentHash);
    }

    [Fact]
    public async Task A_file_replaced_meanwhile_gets_no_old_key()
    {
        var song = Song("song"); // downloaded again to the same path, after its sound was read
        await SongKeys.FillAsync(_library, async (file, ct) => { var key = await Named(file, ct); File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddMinutes(1)); return key; }, default);
        Assert.Null(song.ContentHash);
    }

    [Fact]
    public async Task Stopping_keeps_what_was_done()
    {
        for (var i = 0; i < 120; i++) Song($"s{i}");
        using var stop = new CancellationTokenSource();
        var done = 0;
        await SongKeys.FillAsync(_library, (file, ct) => { if (++done == 60) stop.Cancel(); return Named(file, ct); }, stop.Token);
        Assert.InRange(_db.LoadAll().Count(t => t.ContentHash != null), 50, 60);
    }
}
