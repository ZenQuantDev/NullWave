using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;

namespace NullWave.Tests;

public class TrackEditorPureTests
{
    [Theory]
    [InlineData("90", 90)]
    [InlineData("1:30", 90)]
    [InlineData("1:02:03", 3723)]
    [InlineData("0:01.5", 1.5)]
    [InlineData(" 2:00 ", 120)]
    public void Times_are_read_in_the_usual_notations(string text, double seconds)
    {
        Assert.True(TrackEditor.TryParseTime(text, out var t));
        Assert.Equal(seconds, t.TotalSeconds, 3);
    }

    [Theory]
    [InlineData("")] [InlineData("abc")] [InlineData("-5")] [InlineData("1:2:3:4")] [InlineData("1:xx")] [InlineData("NaN")] [InlineData("Infinity")]
    public void Anything_else_is_refused(string text) => Assert.False(TrackEditor.TryParseTime(text, out _));

    [Fact]
    public void Cut_points_may_be_separated_by_commas_semicolons_or_spaces()
    {
        Assert.Equal([TimeSpan.FromSeconds(600), TimeSpan.FromSeconds(1530)], TrackEditor.ParseCuts("10:00, 25:30"));
        Assert.Equal(2, TrackEditor.ParseCuts("1:00;2:00")!.Count);
        Assert.Null(TrackEditor.ParseCuts("10:00, nope"));
    }

    [Fact]
    public void Parts_must_rise_and_stay_inside_the_track()
    {
        var length = TimeSpan.FromMinutes(60);
        var parts = TrackEditor.PlanParts([TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(40)], length)!;
        Assert.Equal(3, parts.Count);
        Assert.Equal((TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(40)), parts[1]);
        Assert.Equal(length, parts[2].End);

        Assert.Null(TrackEditor.PlanParts([], length));                                                    // nothing to split at
        Assert.Null(TrackEditor.PlanParts([TimeSpan.FromMinutes(40), TimeSpan.FromMinutes(10)], length));   // out of order
        Assert.Null(TrackEditor.PlanParts([TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(10)], length));   // same point twice
        Assert.Null(TrackEditor.PlanParts([TimeSpan.Zero], length));                                        // a part of length zero
        Assert.Null(TrackEditor.PlanParts([length], length));                                               // at the very end
        Assert.Null(TrackEditor.PlanParts(Enumerable.Range(1, TrackEditor.MaxParts).Select(i => TimeSpan.FromSeconds(i)).ToList(), TimeSpan.FromHours(1)));
    }

    [Fact]
    public void A_quote_in_a_path_cannot_break_out_of_the_concat_list()
    {
        var list = TrackEditor.ConcatList([@"C:\music\it's a song.mp3", @"C:\music\b.mp3"]);
        Assert.Equal("file 'C:\\music\\it'\\''s a song.mp3'\nfile 'C:\\music\\b.mp3'\n", list);
    }

    [Fact]
    public void Cut_arguments_copy_the_first_audio_stream_and_keep_the_tags()
    {
        var args = TrackEditor.CutArgs("in.mp3", "out.mp3", TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(25.5));
        Assert.Equal(["-ss", "10", "-i", "in.mp3", "-t", "15.5"], args.SkipWhile(a => a != "-ss").Take(6).ToArray());
        Assert.Contains("copy", args);
        Assert.Equal("out.mp3", args[^1]);
        Assert.DoesNotContain("-t", TrackEditor.CutArgs("in.mp3", "out.mp3", TimeSpan.Zero, null));   // to the end
    }

    [Fact]
    public void A_name_that_is_taken_gets_a_number_and_bad_characters_are_replaced()
    {
        var dir = Path.Combine(Path.GetTempPath(), "nw-free-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "a_b.mp3"), "x");
            Assert.Equal(Path.Combine(dir, "a_b (2).mp3"), TrackEditor.FreePath(dir, "a/b", ".mp3"));
        }
        finally { Directory.Delete(dir, true); }
    }
}

/// <summary>The same cuts with the real ffmpeg, checking the length of the files that come out. Skipped where ffmpeg is not installed.</summary>
[Collection("Database")]
public sealed class TrackEditServiceTests : IDisposable
{
    private readonly DatabaseService _db = new();
    private readonly LibraryService _library;
    private readonly TrackEditService _editor;
    private readonly string _work = Path.Combine(Path.GetTempPath(), "nw-edit-" + Guid.NewGuid().ToString("N"));

    public TrackEditServiceTests()
    {
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
        Directory.CreateDirectory(_work);
        _library = new LibraryService(_db, null, new PreferencesService(), startBackgroundWork: false);
        _editor = new TrackEditService(_library);
    }

    public void Dispose()
    {
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
        _db.Dispose();
        try { Directory.Delete(_work, true); } catch (IOException) { }
    }

    private static bool Ffmpeg => ProcessRunner.CheckExistsAsync("ffmpeg", ["-version"], 3000).GetAwaiter().GetResult();

    private async Task<Track> MakeTrack(string name, int seconds, string ext = ".mp3")
    {
        var path = Path.Combine(_work, name + ext);
        var made = await ProcessRunner.RunAsync("ffmpeg", ["-hide_banner", "-y", "-f", "lavfi", "-i", $"sine=frequency=440:duration={seconds}", path]);
        Assert.Equal(0, made.ExitCode);
        var track = new Track { Title = name, Artist = "Tester", Album = "Alb", FilePath = path, Duration = TimeSpan.FromSeconds(seconds), Source = TrackSource.Local };
        Assert.True(_library.Add(track));
        return track;
    }

    private static double Length(string path)
    {
        using var f = TagLib.File.Create(path);
        return f.Properties.Duration.TotalSeconds;
    }

    [Fact]
    public async Task Crop_makes_a_new_shorter_track_and_leaves_the_original_alone()
    {
        if (!Ffmpeg) return;
        var source = await MakeTrack("long", 10);
        var before = File.ReadAllBytes(source.FilePath!);

        var cut = await _editor.CropAsync(source, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(6));

        Assert.NotNull(cut);
        Assert.InRange(Length(cut!.FilePath!), 3.8, 4.3);
        Assert.Equal("long (cut)", cut.Title);
        Assert.Equal("Tester", cut.Artist);
        Assert.Contains(_library.GetAll(), t => t.Id == cut.Id);
        Assert.Equal(before, File.ReadAllBytes(source.FilePath!));   // the original is byte for byte the same
    }

    [Fact]
    public async Task Split_makes_one_track_per_part_and_the_parts_add_up()
    {
        if (!Ffmpeg) return;
        var source = await MakeTrack("mix", 12);

        var parts = await _editor.SplitAsync(source, [TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(9)]);

        Assert.Equal(3, parts.Count);
        Assert.Equal(["mix (part 1 of 3)", "mix (part 2 of 3)", "mix (part 3 of 3)"], parts.Select(p => p.Title).ToArray());
        Assert.InRange(parts.Sum(p => Length(p.FilePath!)), 11.5, 12.6);
        Assert.Equal([1, 2, 3], parts.Select(p => p.TrackNumber).ToArray());
    }

    [Fact]
    public async Task Merge_joins_tracks_of_one_format_and_refuses_mixed_formats()
    {
        if (!Ffmpeg) return;
        var a = await MakeTrack("one", 3);
        var b = await MakeTrack("two", 4);
        var other = await MakeTrack("three", 2, ".wav");

        var joined = await _editor.MergeAsync([a, b]);

        Assert.NotNull(joined);
        Assert.InRange(Length(joined!.FilePath!), 6.6, 7.4);
        Assert.Null(await _editor.MergeAsync([a, other]));   // mp3 and wav cannot be joined without re-encoding
    }

    [Fact]
    public async Task Wrong_ranges_and_missing_files_make_nothing()
    {
        var calls = 0;
        var editor = new TrackEditService(_library, (_, _, _) => { calls++; return Task.FromResult(true); });
        var track = new Track { Title = "x", Artist = "y", FilePath = Path.Combine(_work, "x.mp3"), Duration = TimeSpan.FromSeconds(10) };
        File.WriteAllBytes(track.FilePath, [1]);

        Assert.Null(await editor.CropAsync(track, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5)));    // empty
        Assert.Null(await editor.CropAsync(track, TimeSpan.FromSeconds(11), null));                      // starts after the end
        Assert.Null(await editor.CropAsync(track, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(11)));   // ends after the end
        Assert.Empty(await editor.SplitAsync(track, [TimeSpan.FromSeconds(20)]));
        Assert.Null(await editor.MergeAsync([track]));                                                   // one track is nothing to join
        Assert.Equal(0, calls);                                                                          // ffmpeg was never asked
    }

    [Fact]
    public async Task When_ffmpeg_fails_no_track_and_no_file_is_left()
    {
        var editor = new TrackEditService(_library, (_, _, _) => Task.FromResult(false));
        var track = new Track { Title = "x", Artist = "y", FilePath = Path.Combine(_work, "x.mp3"), Duration = TimeSpan.FromSeconds(10) };
        File.WriteAllBytes(track.FilePath, [1]);

        Assert.Null(await editor.CropAsync(track, TimeSpan.Zero, TimeSpan.FromSeconds(5)));
        Assert.Single(Directory.GetFiles(_work));
    }
}
