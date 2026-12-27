using Avalonia.Controls;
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

    [FfmpegFact]
    public async Task Crop_makes_a_new_shorter_track_and_leaves_the_original_alone()
    {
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

    [FfmpegFact]
    public async Task Split_makes_one_track_per_part_and_the_parts_add_up()
    {
        var source = await MakeTrack("mix", 12);

        var parts = await _editor.SplitAsync(source, [TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(9)]);

        Assert.Equal(3, parts.Count);
        Assert.Equal(["mix (part 1 of 3)", "mix (part 2 of 3)", "mix (part 3 of 3)"], parts.Select(p => p.Title).ToArray());
        Assert.InRange(parts.Sum(p => Length(p.FilePath!)), 11.5, 12.6);
        Assert.Equal([1, 2, 3], parts.Select(p => p.TrackNumber).ToArray());
    }

    [FfmpegFact]
    public async Task Split_with_titles_names_the_parts_and_falls_back_for_empty_names()
    {
        var source = await MakeTrack("mix", 9);

        var parts = await _editor.SplitAsync(source, [TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(6)], default, ["Song A", "", "Song C"]);

        Assert.Equal(["Song A", "mix (part 2 of 3)", "Song C"], parts.Select(p => p.Title).ToArray());
    }

    [Fact]
    public void Chapters_are_read_from_ffprobe_json_and_turned_into_cuts()
    {
        const string json = """{"chapters":[{"start_time":"0.000000","tags":{"title":"One"}},{"start_time":"61.5","tags":{"title":" Two "}},{"start_time":"bad"},{"start_time":"120.0"}]}""";
        var chapters = TrackEditor.ParseChapters(json);

        Assert.Equal(["One", "Two", ""], chapters.Select(c => c.Title).ToArray());
        var plan = TrackEditor.PlanChapterParts(chapters, TimeSpan.FromSeconds(180), "Intro")!.Value;
        Assert.Equal([61.5, 120], plan.Cuts.Select(c => c.TotalSeconds).ToArray());
        Assert.Equal(["One", "Two", ""], plan.Titles);
        Assert.Empty(TrackEditor.ParseChapters("not json"));
        Assert.Empty(TrackEditor.ParseChapters("""{"format":{}}"""));
    }

    [Fact]
    public void A_late_first_chapter_gets_an_intro_part_and_bad_chapters_make_no_plan()
    {
        var late = new[] { new Chapter(TimeSpan.FromSeconds(30), "A"), new Chapter(TimeSpan.FromSeconds(90), "B") };
        var plan = TrackEditor.PlanChapterParts(late, TimeSpan.FromSeconds(120), "Intro")!.Value;
        Assert.Equal(["Intro", "A", "B"], plan.Titles);
        Assert.Equal([30.0, 90.0], plan.Cuts.Select(c => c.TotalSeconds).ToArray());

        Assert.Null(TrackEditor.PlanChapterParts([], TimeSpan.FromSeconds(60), "Intro"));
        Assert.Null(TrackEditor.PlanChapterParts([new Chapter(TimeSpan.Zero, "only")], TimeSpan.FromSeconds(60), "Intro"));                       // one chapter is no split
        Assert.Null(TrackEditor.PlanChapterParts([new Chapter(TimeSpan.Zero, "a"), new Chapter(TimeSpan.FromSeconds(90), "b")], TimeSpan.FromSeconds(60), "Intro"));   // past the end
    }

    [FfmpegFact]
    public async Task A_cut_or_joined_flac_states_its_own_length()
    {
        var source = await MakeTrack("lossless", 6, ".flac");
        var cut = Path.Combine(_work, "cut.flac");
        var made = await ProcessRunner.RunAsync("ffmpeg", [.. TrackEditor.CutArgs(source.FilePath!, cut, TimeSpan.FromSeconds(0.65), TimeSpan.FromSeconds(2.65))]);   // starts a few samples before the end of a FLAC block
        Assert.Equal(0, made.ExitCode);
        using (var file = TagLib.File.Create(cut)) Assert.Equal(2, file.Properties.Duration.TotalSeconds, 1);

        // The cut has larger blocks than the source, which a concat list drops without an error.
        var joined = await new TrackEditService(_library).MergeAsync([source, new Track { Title = "cut", Artist = "Tester", FilePath = cut, Duration = TimeSpan.FromSeconds(2), Source = TrackSource.Local }]);
        Assert.NotNull(joined);
        Assert.Equal(8, Length(joined.FilePath!), 1);
    }

    [FfmpegFact]
    public async Task Joined_flac_files_that_differ_get_the_best_format_of_all()
    {
        async Task<Track> Flac(string name, string sound, params string[] format)
        {
            var path = Path.Combine(_work, name + ".flac");
            var made = await ProcessRunner.RunAsync("ffmpeg", ["-hide_banner", "-nostdin", "-y", "-f", "lavfi", "-i", sound, .. format, path]);
            Assert.Equal(0, made.ExitCode);
            return new Track { Title = name, Artist = "Tester", FilePath = path, Duration = TimeSpan.FromSeconds(2), Source = TrackSource.Local };
        }
        var mono = await Flac("mono", "aevalsrc=0.5*sin(440*2*PI*t):s=44100:d=2", "-sample_fmt", "s16");
        var stereo = await Flac("stereo", "aevalsrc=0.5*sin(440*2*PI*t)|0.5*sin(660*2*PI*t):s=96000:d=2", "-sample_fmt", "s32");

        var joined = await new TrackEditService(_library).MergeAsync([mono, stereo]);

        Assert.NotNull(joined);
        Assert.Equal(new TrackEditor.AudioFormat(96000, 24, 2, "stereo"), await TrackEditor.ReadFormatAsync(joined.FilePath!));
        Assert.Equal(4, Length(joined.FilePath!), 1);
        var volume = await ProcessRunner.RunAsync("ffmpeg", ["-hide_banner", "-nostdin", "-t", "1.5", "-i", joined.FilePath!, "-af", "volumedetect", "-f", "null", "-"]);
        Assert.Contains("max_volume: -6.0 dB", volume.StandardError); // the mono part is as loud as before
    }

    [FfmpegFact]
    public async Task Cut_and_joined_32_bit_flac_files_stay_32_bit()
    {
        var path = Path.Combine(_work, "deep.flac");
        var made = await ProcessRunner.RunAsync("ffmpeg", ["-hide_banner", "-nostdin", "-y", "-f", "lavfi", "-i", "sine=duration=4:sample_rate=48000", "-sample_fmt", "s32", "-strict", "experimental", path]);
        Assert.Equal(0, made.ExitCode);
        var source = new Track { Title = "deep", Artist = "Tester", FilePath = path, Duration = TimeSpan.FromSeconds(4), Source = TrackSource.Local };
        Assert.True(_library.Add(source));

        var cut = await _editor.CropAsync(source, TimeSpan.Zero, TimeSpan.FromSeconds(2));
        Assert.NotNull(cut);
        Assert.Equal(32, (await TrackEditor.ReadFormatAsync(cut.FilePath!))!.Bits);

        var joined = await _editor.MergeAsync([source, cut]);
        Assert.NotNull(joined);
        Assert.Equal(32, (await TrackEditor.ReadFormatAsync(joined.FilePath!))!.Bits);
    }

    [FfmpegFact]
    public async Task Chapters_in_a_real_file_are_found()
    {
        var source = await MakeTrack("chaptered", 6, ".m4a");
        var meta = Path.Combine(_work, "chapters.txt");
        File.WriteAllLines(meta, [";FFMETADATA1", "[CHAPTER]", "TIMEBASE=1/1000", "START=0", "END=3000", "title=First", "[CHAPTER]", "TIMEBASE=1/1000", "START=3000", "END=6000", "title=Second"]);
        var output = Path.Combine(_work, "with-chapters.m4a");
        var made = await ProcessRunner.RunAsync("ffmpeg", ["-hide_banner", "-y", "-i", source.FilePath!, "-i", meta, "-map_metadata", "1", "-c", "copy", output]);
        Assert.Equal(0, made.ExitCode);

        var chapters = await TrackEditor.ReadChaptersAsync(output);

        Assert.Equal(["First", "Second"], chapters.Select(c => c.Title).ToArray());
        Assert.Equal(3, chapters[1].Start.TotalSeconds, 1);
    }

    [Fact]
    public void The_waveform_has_one_peak_per_bin_scaled_to_the_loudest()
    {
        var pcm = new byte[2000];   // 1000 samples: the first half quiet, the second half loud
        for (var i = 0; i < 1000; i++) BitConverter.GetBytes((short)(i < 500 ? 1000 : 8000)).CopyTo(pcm, i * 2);

        var peaks = Waveform.FromPcm(pcm, 4);

        Assert.Equal(4, peaks.Length);
        Assert.Equal(1f, peaks.Max(), 3);
        Assert.Equal(0.125f, peaks[0], 3);
        Assert.All(Waveform.FromPcm(new byte[400], 4), p => Assert.Equal(0f, p));   // silence stays flat
        Assert.Empty(Waveform.FromPcm(pcm, 0));
    }

    [Fact]
    public void A_click_on_the_picture_maps_to_a_time_inside_the_track()
    {
        var duration = TimeSpan.FromSeconds(200);
        Assert.Equal(100, NullWave.Views.Controls.WaveformPicker.TimeAt(250, 500, duration).TotalSeconds);
        Assert.Equal(0, NullWave.Views.Controls.WaveformPicker.TimeAt(-30, 500, duration).TotalSeconds);
        Assert.Equal(200, NullWave.Views.Controls.WaveformPicker.TimeAt(900, 500, duration).TotalSeconds);
        Assert.Equal(TimeSpan.Zero, NullWave.Views.Controls.WaveformPicker.TimeAt(10, 0, duration));
    }

    [FfmpegFact]
    public async Task Merge_joins_tracks_of_one_format_and_refuses_mixed_formats()
    {
        var a = await MakeTrack("one", 3);
        var b = await MakeTrack("two", 4);
        var other = await MakeTrack("three", 2, ".wav");

        var joined = await _editor.MergeAsync([a, b]);

        Assert.NotNull(joined);
        Assert.InRange(Length(joined!.FilePath!), 6.6, 7.4);
        Assert.Null(await _editor.MergeAsync([a, other]));   // mp3 and wav cannot be joined without re-encoding
    }

    [FfmpegFact]
    public async Task Merge_refuses_files_that_would_play_as_noise_after_each_other()
    {
        async Task<Track> Make(string name, params string[] format)
        {
            var path = Path.Combine(_work, name);
            Assert.Equal(0, (await ProcessRunner.RunAsync("ffmpeg", ["-hide_banner", "-nostdin", "-y", "-f", "lavfi", "-i", "sine=duration=1", .. format, path])).ExitCode);
            return new Track { Title = name, Artist = "Tester", FilePath = path, Duration = TimeSpan.FromSeconds(1), Source = TrackSource.Local };
        }
        var bits16 = await Make("a.wav");
        Assert.Null(await _editor.MergeAsync([bits16, await Make("b.wav", "-c:a", "pcm_s24le")]));
        Assert.Null(await _editor.MergeAsync([bits16, await Make("c.wav", "-ar", "24000")]));
        Assert.NotNull(await _editor.MergeAsync([bits16, await Make("d.wav", "-metadata", "title=Other")]));
        Assert.NotNull(await _editor.MergeAsync([await Make("e.m4a", "-b:a", "128k"), await Make("f.m4a", "-b:a", "64k")]));
        Assert.Null(await _editor.MergeAsync([await Make("g.wma", "-b:a", "128k"), await Make("h.wma", "-b:a", "64k")]));
    }

    [Fact]
    public void A_long_Japanese_title_makes_a_name_that_Linux_accepts() =>
        Assert.InRange(System.Text.Encoding.UTF8.GetByteCount(Path.GetFileName(TrackEditor.FreePath(_work, new string('夜', 119), ".flac"))), 200, 250);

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
    public async Task Cutting_the_same_song_twice_numbers_the_second_title()
    {
        var editor = new TrackEditService(_library, (_, output, _) => { File.WriteAllBytes(output, [1]); return Task.FromResult(true); });
        var track = new Track { Title = "x", Artist = "y", FilePath = Path.Combine(_work, "x.mp3"), Duration = TimeSpan.FromSeconds(10) };
        File.WriteAllBytes(track.FilePath, [1]);

        var first = await editor.CropAsync(track, TimeSpan.Zero, TimeSpan.FromSeconds(5));
        var second = await editor.CropAsync(track, TimeSpan.FromSeconds(5), null);

        Assert.Equal("x (cut)", first?.Title);
        Assert.Equal("x (cut) (2)", second?.Title);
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

    [Fact]
    public Task A_split_that_stops_half_way_is_not_shown_as_a_success() => SettingsViewBindingTests.Session.Dispatch(async () =>
    {
        ToastService.Instance.ResetForTests();
        var calls = 0;
        var editor = new TrackEditService(_library, (_, output, _) =>
        {
            if (++calls > 2) return Task.FromResult(false); // the disk is full
            File.WriteAllBytes(output, [1]);
            return Task.FromResult(true);
        });
        var track = new Track { Title = "x", Artist = "y", FilePath = Path.Combine(_work, "x.mp3"), Duration = TimeSpan.FromSeconds(40) };
        File.WriteAllBytes(track.FilePath, [1]);
        var dialog = new NullWave.Views.Dialogs.TrackEditorDialog(track, editor);
        var owner = new Window();
        owner.Show();
        var result = dialog.ShowDialog<int?>(owner);
        void Click(string name) => dialog.FindControl<Button>(name)!.RaiseEvent(new(Button.ClickEvent));
        Click("SplitChip");
        dialog.FindControl<TextBox>("SplitBox")!.Text = "0:10, 0:20, 0:30";
        Click("RunButton");

        Assert.Null(await result); // a number here becomes the green "Made ..." message
        var toast = Assert.Single(ToastService.Instance.ActiveToasts);
        Assert.Equal(ToastType.Warning, toast.Type);
        Assert.Contains("2", toast.Message);
        Assert.Contains("4", toast.Message);
        owner.Close();
        ToastService.Instance.ResetForTests();
        return true; // without a result the session does not wait for the end
    }, CancellationToken.None);
}
