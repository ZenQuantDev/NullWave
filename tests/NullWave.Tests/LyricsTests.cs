using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Plugins.Contracts;
using NullWave.Plugins.Lrclib;
using NullWave.Services;
using NullWave.Services.Plugins;
using Xunit;

namespace NullWave.Tests;

public class LrclibTests
{
    private static Lyrics? Parse(string json) { using var doc = JsonDocument.Parse(json); return LrclibPlugin.Parse(doc.RootElement); }

    [Fact]
    public void Lrc_lines_parse_sorted_with_repeats_and_tags_skipped()
    {
        var lines = Parse("""{"syncedLyrics":"[ar:Someone]\n[00:12.50] Second\r\n[00:01.00][01:00.25]Chorus\n[00:05:10] Third style\nno stamp"}""")!.Lines;

        Assert.Equal(new[] { "Chorus", "Third style", "Second", "Chorus" }, lines.Select(l => l.Text));
        Assert.Equal(TimeSpan.FromSeconds(1), lines[0].Time);
        Assert.Equal(TimeSpan.FromSeconds(5.1), lines[1].Time);
        Assert.Equal(TimeSpan.FromSeconds(60.25), lines[3].Time);
    }

    [Fact]
    public void Live_answer_shapes_parse()
    {
        Assert.Equal(LyricsKind.Synced, Parse("""{"instrumental":false,"plainLyrics":"a\nb","syncedLyrics":"[00:01.00] a\n[00:02.00] b"}""")!.Kind);
        var plain = Parse("""{"instrumental":false,"plainLyrics":"a\r\nb","syncedLyrics":null}""")!;
        Assert.Equal((LyricsKind.Plain, 2), (plain.Kind, plain.Lines.Count));
        Assert.Equal(LyricsKind.Instrumental, Parse("""{"instrumental":true,"plainLyrics":null,"syncedLyrics":null}""")!.Kind);
        Assert.Null(Parse("""{"instrumental":false,"plainLyrics":"","syncedLyrics":""}"""));
        Assert.Null(Parse("""{"code":404,"name":"TrackNotFound"}"""));
    }

    [Fact]
    public void Request_escapes_and_adds_album_and_length_only_when_known()
    {
        Assert.Equal("https://lrclib.net/api/get?track_name=A%20%26%20B&artist_name=C%2FD",
            LrclibPlugin.RequestUrl(new TrackInfo("A & B", "C/D")));
        Assert.EndsWith("&album_name=X&duration=200", LrclibPlugin.RequestUrl(new TrackInfo("t", "a", "X", TimeSpan.FromSeconds(199.6))));
    }

    [Fact]
    public void Ships_off_so_no_track_leaves_the_device_until_turned_on() =>
        Assert.False(new LrclibPlugin().IsEnabled);
}

[Collection("Database")] // PreferencesService writes prefs.json in the shared data dir
public class LyricsServiceTests
{
    private static readonly Lyrics Plain = new(LyricsKind.Plain, [new(TimeSpan.Zero, "a"), new(TimeSpan.Zero, "b")], "P");
    private static readonly Lyrics Synced = new(LyricsKind.Synced, [new(TimeSpan.FromSeconds(1), "a"), new(TimeSpan.FromSeconds(5), "b")], "S");

    private sealed class FakeLyrics(string id, Lyrics? answer, bool hang = false) : ILyricsProvider
    {
        public int Calls;
        public ProviderDescriptor Descriptor { get; } = new(id, ProviderKind.Lyrics, id);
        public string Id => id;
        public string Name => id;
        public string Description => id;
        public PluginState State { get; set; } = PluginState.Available;
        public bool IsEnabled { get; set; } = true;
        public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default) => Task.FromResult(true);
        public Task ShutdownAsync(CancellationToken ct = default) => Task.CompletedTask;
        public async Task<Lyrics?> GetLyricsAsync(TrackInfo track, CancellationToken ct = default)
        {
            Calls++;
            if (hang) await Task.Delay(Timeout.Infinite, ct);
            return answer;
        }
    }

    private static (LyricsService, ProviderRegistry, string) Make()
    {
        var prefs = new PreferencesService();
        prefs.ResetToDefaults();
        var registry = new ProviderRegistry(prefs);
        var dir = Path.Combine(Path.GetTempPath(), "nw-lyrics-" + Guid.NewGuid().ToString("N"));
        return (new LyricsService(registry, dir), registry, dir);
    }

    [Fact]
    public async Task The_user_can_move_late_lyrics_sooner_and_a_clicked_line_still_lands_on_it()
    {
        var (service, registry, dir) = Make();
        registry.Register(new FakeLyrics("fake-timing", Synced));
        try
        {
            var vm = new NullWave.ViewModels.LyricsViewModel(service);
            var sought = TimeSpan.Zero;
            vm.SeekRequested += at => sought = at;
            var track = new NullWave.Models.Track { Title = "t", Artist = "a" };
            vm.SetTrack(track);
            vm.IsShownElsewhere = true;
            for (var i = 0; i < 100 && !vm.HasLines; i++) await Task.Delay(20);
            vm.SetPosition(TimeSpan.FromSeconds(4));
            Assert.Equal(0, vm.CurrentIndex);   // the second line starts at 5 s

            vm.SoonerCommand.Execute(null);
            vm.SoonerCommand.Execute(null);

            Assert.Equal(1, vm.CurrentIndex);
            // Sorting into artist folders moves the file: the correction belongs to the song, not the path.
            var moved = new NullWave.Models.Track { Id = track.Id, Title = "t", Artist = "a", FilePath = "elsewhere.mp3" };
            vm.SetTrack(moved);
            for (var i = 0; i < 100 && !vm.HasLines; i++) await Task.Delay(20);
            Assert.Equal("+1.0 s", vm.TimingText);
            vm.SetPosition(TimeSpan.FromSeconds(4));
            vm.SeekCommand.Execute(vm.Lines[1]);
            Assert.Equal(TimeSpan.FromSeconds(4), sought);
            vm.LaterCommand.Execute(null);
            vm.LaterCommand.Execute(null);
            Assert.Equal((0, ""), (vm.CurrentIndex, vm.TimingText));
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task All_enabled_providers_are_asked_and_synced_wins_then_the_cache_answers()
    {
        var (service, registry, dir) = Make();
        var plain = new FakeLyrics("fake-plain", Plain);
        var synced = new FakeLyrics("fake-synced", Synced);
        var off = new FakeLyrics("fake-off", Synced) { IsEnabled = false };
        registry.Register(plain); registry.Register(synced); registry.Register(off);
        try
        {
            var track = new TrackInfo("t", "a");
            Assert.Equal("S", (await service.GetAsync(track, "C:/x.mp3"))!.Source);
            Assert.Equal((1, 1, 0), (plain.Calls, synced.Calls, off.Calls));

            var again = await service.GetAsync(track, "C:/X.mp3"); // same file, other case: cache hit
            Assert.Equal(LyricsKind.Synced, again!.Kind);
            Assert.Equal(TimeSpan.FromSeconds(5), again.Lines[1].Time);
            Assert.Equal(1, synced.Calls);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task Forget_makes_the_next_request_ask_again()
    {
        var (service, registry, dir) = Make();
        var p = new FakeLyrics("fake-forget", Synced);
        registry.Register(p);
        try
        {
            await service.GetAsync(new TrackInfo("t", "a"), "k");
            await service.GetAsync(new TrackInfo("t", "a"), "k");
            Assert.Equal(1, p.Calls); // cached
            service.Forget("k");
            await service.GetAsync(new TrackInfo("t", "a"), "k");
            Assert.Equal(2, p.Calls);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task No_provider_means_no_lyrics_and_nothing_cached()
    {
        var (service, _, dir) = Make();
        Assert.False(service.IsAvailable);
        Assert.Null(await service.GetAsync(new TrackInfo("t", "a"), "k"));
        Assert.False(Directory.Exists(dir));
    }

    [Fact]
    public void Best_prefers_synced_then_more_lines()
    {
        Assert.Same(Synced, LyricsService.Best(Plain, null, Synced));
        Assert.Same(Plain, LyricsService.Best(new Lyrics(LyricsKind.Plain, [new(TimeSpan.Zero, "x")], "short"), Plain));
        Assert.Null(LyricsService.Best(null, null));
    }

    private static async Task<string> SongAsync(string dir, string ext)
    {
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "song" + ext);
        var made = await ProcessRunner.RunAsync("ffmpeg", ["-hide_banner", "-y", "-f", "lavfi", "-i", "sine=duration=1", path]);
        Assert.Equal(0, made.ExitCode);
        return path;
    }

    private static void Tag(string path, Action<TagLib.File> write) { using var f = TagLib.File.Create(path); write(f); f.Save(); }

    [FfmpegTheory]
    [InlineData(".mp3")]
    [InlineData(".flac")]
    [InlineData(".ogg")]
    [InlineData(".m4a")]
    public async Task Lyrics_in_the_file_are_read_plain_or_timed(string ext)
    {
        var dir = Path.Combine(Path.GetTempPath(), "nw-lyrics-" + Guid.NewGuid().ToString("N"));
        try
        {
            var path = await SongAsync(dir, ext);
            Assert.Null(FileLyrics.Read(path));

            Tag(path, f => f.Tag.Lyrics = "one\ntwo");
            var plain = FileLyrics.Read(path)!;
            Assert.Equal((LyricsKind.Plain, "one|two"), (plain.Kind, string.Join("|", plain.Lines.Select(l => l.Text))));

            Tag(path, f => f.Tag.Lyrics = "[00:01.00]one\n[00:02.50]two");
            var timed = FileLyrics.Read(path)!;
            Assert.Equal((LyricsKind.Synced, TimeSpan.FromSeconds(2.5)), (timed.Kind, timed.Lines[1].Time));
        }
        finally { Directory.Delete(dir, true); }
    }

    [FfmpegTheory]
    [InlineData("Hello |world|\nNext |line")] // break before the new line
    [InlineData("Hello |world\n|Next |line")] // break after the old one
    [InlineData("Hello world|Next line")]     // one entry per line
    public async Task Timed_mp3_frames_become_lines_and_win_over_plain_text(string entries)
    {
        var dir = Path.Combine(Path.GetTempPath(), "nw-lyrics-" + Guid.NewGuid().ToString("N"));
        try
        {
            var path = await SongAsync(dir, ".mp3");
            var texts = entries.Split('|');
            Tag(path, f =>
            {
                f.Tag.Lyrics = "plain";
                ((TagLib.Id3v2.Tag)f.GetTag(TagLib.TagTypes.Id3v2, true)).AddFrame(
                    new TagLib.Id3v2.SynchronisedLyricsFrame("", "eng", TagLib.Id3v2.SynchedTextType.Lyrics, TagLib.StringType.UTF16)
                    {
                        Format = TagLib.Id3v2.TimestampFormat.AbsoluteMilliseconds,
                        Text = texts.Select((t, i) => new TagLib.Id3v2.SynchedText(1000 * (i + 1), t)).ToArray(),
                    });
            });

            var found = FileLyrics.Read(path)!;

            Assert.Equal(LyricsKind.Synced, found.Kind);
            Assert.Equal(["Hello world", "Next line"], found.Lines.Select(l => l.Text));
            var next = Array.FindIndex(texts, t => t.Contains("Next")) + 1;
            Assert.Equal(TimeSpan.FromSeconds(next), found.Lines[1].Time);
            using var file = TagLib.File.Create(path);
            Assert.Equal($"[00:01.00] Hello world\n[00:0{next}.00] Next line", FileLyrics.AsText(file)); // for formats without timed frames
        }
        finally { Directory.Delete(dir, true); }
    }

    [FfmpegFact]
    public async Task File_lyrics_win_without_asking_online_and_are_the_fallback_when_turned_off()
    {
        var (service, registry, dir) = Make();
        var online = new FakeLyrics("fake-online", Synced);
        registry.Register(online);
        try
        {
            var path = await SongAsync(dir, ".mp3");
            Tag(path, f => f.Tag.Lyrics = "from file");
            var track = new TrackInfo("t", "a");

            Assert.Equal("from file", (await service.GetAsync(track, "k", path))!.Lines[0].Text);
            Assert.Equal(0, online.Calls);
            Assert.Equal("S", (await service.GetAsync(track, "k", path, preferFile: false))!.Source);

            online.IsEnabled = false;
            service.Forget("k");
            Assert.Equal("from file", (await service.GetAsync(track, "k", path, preferFile: false))!.Lines[0].Text);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Timed_lyrics_are_saved_beside_the_song_and_a_file_of_the_user_is_never_touched()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "nw-lyrics-" + Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            string song = Path.Combine(dir, "a.b.mp3"), lrc = Path.Combine(dir, "a.b.lrc");
            File.WriteAllText(song, "");

            LyricsFile.Save(song, Plain, TimeSpan.Zero);
            Assert.False(File.Exists(lrc)); // without times a player has nothing to follow

            LyricsFile.Save(song, Synced, TimeSpan.Zero);
            Assert.Equal("[re:NullWave]\n[00:01.00] a\n[00:05.00] b\n", File.ReadAllText(lrc));
            LyricsFile.Save(song, Synced, TimeSpan.FromSeconds(1.5)); // the user moved the words sooner
            Assert.Equal("[re:NullWave]\n[00:00.00] a\n[00:03.50] b\n", File.ReadAllText(lrc));

            File.WriteAllText(lrc, "[00:01.00] mine");
            LyricsFile.Save(song, Synced, TimeSpan.Zero);
            Assert.Equal("[00:01.00] mine", File.ReadAllText(lrc));

            LyricsFile.Save(Path.Combine(dir, "gone.mp3"), Synced, TimeSpan.Zero); // the song is not there any more
            Assert.Equal(2, Directory.GetFiles(dir).Length);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Saved_lyrics_go_where_their_song_goes()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "nw-lyrics-" + Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            string from = Path.Combine(dir, "a.mp3"), to = Path.Combine(dir, "b.mp3");
            File.WriteAllText(Path.Combine(dir, "a.lrc"), "words");
            LyricsFile.Follow(from, to);
            Assert.Equal(["b.lrc"], Directory.GetFiles(dir).Select(Path.GetFileName));
            File.WriteAllText(Path.Combine(dir, "a.lrc"), "others");
            LyricsFile.Follow(from, to); // the name is taken: both stay
            Assert.Equal("words", File.ReadAllText(Path.Combine(dir, "b.lrc")));
            LyricsFile.Follow(Path.Combine(dir, "none.mp3"), from);
            Assert.Equal(2, Directory.GetFiles(dir).Length);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task The_taskbar_gets_the_line_that_is_sung_now_while_the_panel_is_closed()
    {
        var (service, registry, dir) = Make();
        var source = new FakeLyrics("fake-taskbar", Synced);
        registry.Register(source);
        try
        {
            var vm = new NullWave.ViewModels.LyricsViewModel(service);
            vm.SetTrack(new NullWave.Models.Track { Title = "t", Artist = "a" });
            await Task.Delay(100);
            Assert.Equal(0, source.Calls); // nobody shows them: nothing is asked
            vm.IsShownInTaskbar = true;
            for (var i = 0; i < 100 && !vm.HasLines; i++) await Task.Delay(20);
            Assert.Null(vm.SungLine);
            vm.SetPosition(TimeSpan.FromSeconds(4));
            Assert.Equal(vm.Lines[0].Text, vm.SungLine);
            Assert.Equal((vm.Lines[1].Time - vm.Lines[0].Time).TotalSeconds, vm.SungSeconds); // how long it is the current one
            vm.SetPosition(TimeSpan.FromHours(1));
            Assert.Equal(0, vm.SungSeconds); // nothing follows the last line
            vm.SetTrack(new NullWave.Models.Track { Title = "t2", Artist = "a" });
            Assert.Null(vm.SungLine); // not a line of the song before
            for (var i = 0; i < 100 && !vm.HasLines; i++) await Task.Delay(20);
            vm.IsShownInTaskbar = false;
            var calls = source.Calls;
            vm.SetTrack(new NullWave.Models.Track { Title = "t3", Artist = "a" });
            await Task.Delay(100);
            Assert.Equal(calls, source.Calls); // switched off: nothing is asked again
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Theory]
    [InlineData(NullWave.Models.MediaType.Radio)]
    [InlineData(NullWave.Models.MediaType.Podcast)]
    [InlineData(NullWave.Models.MediaType.Audiobook)]
    public async Task The_taskbar_asks_for_the_lyrics_of_songs_only(NullWave.Models.MediaType type)
    {
        var (service, registry, dir) = Make();
        var source = new FakeLyrics("fake-taskbar", Synced);
        registry.Register(source);
        try
        {
            var vm = new NullWave.ViewModels.LyricsViewModel(service) { IsShownInTaskbar = true };
            vm.SetTrack(new NullWave.Models.Track { Title = "t", Artist = "a", MediaType = type });
            vm.IsShownInTaskbar = false;
            vm.IsShownInTaskbar = true;
            await Task.Delay(100);
            Assert.Equal(0, source.Calls);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Lyrics_are_saved_only_when_the_switch_is_on(bool on)
    {
        var (service, registry, dir) = Make();
        registry.Register(new FakeLyrics("fake-save", Synced));
        Directory.CreateDirectory(dir);
        var before = PreferencesService.Shared.Current.SaveLyricsFiles;
        try
        {
            PreferencesService.Shared.Update(p => p.SaveLyricsFiles = on);
            var song = Path.Combine(dir, "song.mp3");
            File.WriteAllText(song, "");
            var vm = new NullWave.ViewModels.LyricsViewModel(service);
            vm.SetTrack(new NullWave.Models.Track { Title = "t", Artist = "a", FilePath = song });
            vm.IsShownElsewhere = true;
            for (var i = 0; i < 100 && !vm.HasLines; i++) await Task.Delay(20);
            Assert.True(vm.HasLines);
            await vm.Saving;
            Assert.Equal(on, File.Exists(Path.Combine(dir, "song.lrc")));
        }
        finally { PreferencesService.Shared.Update(p => p.SaveLyricsFiles = before); Directory.Delete(dir, true); }
    }

    [Fact]
    public void A_missing_or_damaged_file_has_no_lyrics()
    {
        Assert.Null(FileLyrics.Read(null));
        Assert.Null(FileLyrics.Read("C:/nope.mp3"));
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".flac");
        File.WriteAllText(path, "not a song");
        try { Assert.Null(FileLyrics.Read(path)); }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(0.5, -1)]
    [InlineData(1, 0)]
    [InlineData(4.9, 0)]
    [InlineData(5, 1)]
    [InlineData(500, 1)]
    public void Current_line_follows_the_position(double seconds, int expected) =>
        Assert.Equal(expected, LyricsService.CurrentLine(Synced, TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void Unsynced_lyrics_have_no_current_line() =>
        Assert.Equal(-1, LyricsService.CurrentLine(Plain, TimeSpan.FromSeconds(3)));
}

[Collection("Database")]
public class LyricsPanelTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "nw-lyrics-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

    private sealed class OneAnswer(Lyrics? answer) : ILyricsProvider
    {
        public ProviderDescriptor Descriptor { get; } = new("fake-panel", ProviderKind.Lyrics, "Fake");
        public string Id => "fake-panel";
        public string Name => "Fake";
        public string Description => "";
        public PluginState State { get; set; } = PluginState.Available;
        public bool IsEnabled { get; set; } = true;
        public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default) => Task.FromResult(true);
        public Task ShutdownAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task<Lyrics?> GetLyricsAsync(TrackInfo track, CancellationToken ct = default) => Task.FromResult(answer);
    }

    private (NullWave.ViewModels.LyricsViewModel, ProviderRegistry) Make()
    {
        var prefs = new PreferencesService();
        prefs.ResetToDefaults();
        var registry = new ProviderRegistry(prefs);
        return (new NullWave.ViewModels.LyricsViewModel(new LyricsService(registry, _dir)), registry);
    }

    private static async Task Settle(NullWave.ViewModels.LyricsViewModel vm)
    {
        for (var i = 0; i < 50 && vm.State == NullWave.ViewModels.LyricsPanelState.Loading; i++) await Task.Delay(10);
    }

    [Fact]
    public async Task Closed_panel_loads_nothing_and_says_when_no_source_is_on()
    {
        var (vm, _) = Make();
        vm.SetTrack(new NullWave.Models.Track { Title = "t", Artist = "a", FilePath = "C:/a.mp3" });
        Assert.Equal(NullWave.ViewModels.LyricsPanelState.NoTrack, vm.State); // closed: nothing asked

        vm.IsOpen = true;
        await Settle(vm);
        Assert.Equal(NullWave.ViewModels.LyricsPanelState.NoSource, vm.State);
        Assert.True(vm.IsNoSource);
    }

    [Fact]
    public async Task Clicking_a_timed_line_asks_to_seek_there_and_follows_again()
    {
        var (vm, registry) = Make();
        registry.Register(new OneAnswer(new Lyrics(LyricsKind.Synced, [new(TimeSpan.FromSeconds(1), "one"), new(TimeSpan.FromSeconds(3), "two")], "Fake")));
        vm.IsOpen = true;
        vm.SetTrack(new NullWave.Models.Track { Title = "t", Artist = "a", FilePath = "C:/" + Guid.NewGuid() + ".mp3" });
        await Settle(vm);
        TimeSpan? asked = null;
        vm.SeekRequested += t => asked = t;

        vm.IsFollowing = false;
        Assert.True(vm.ShowFollow);
        vm.SeekCommand.Execute(vm.Lines[1]);

        Assert.Equal(TimeSpan.FromSeconds(3), asked);
        Assert.True(vm.IsFollowing);
        Assert.False(vm.ShowFollow);
    }

    // "Find the album version" gives the same song another recording: the correction was made for the old one.
    [Fact]
    public async Task Another_recording_of_a_song_starts_with_its_own_timing()
    {
        var (vm, registry) = Make();
        registry.Register(new OneAnswer(new Lyrics(LyricsKind.Synced, [new(TimeSpan.FromSeconds(1), "one")], "Fake")));
        vm.IsOpen = true;
        var song = new NullWave.Models.Track { Title = "t", Artist = "a", Url = "https://youtu.be/video" };
        vm.SetTrack(song);
        await Settle(vm);
        vm.SoonerCommand.Execute(null);

        song.Url = "https://youtu.be/album";
        vm.Reload(song);
        await Settle(vm);
        Assert.Equal("", vm.TimingText);

        song.Url = "https://youtu.be/video";   // Undo
        vm.Reload(song);
        await Settle(vm);
        Assert.Equal("+0.5 s", vm.TimingText);
    }

    // A line that lights up when its first word is already over reads as late.
    [Fact]
    public async Task A_line_is_shown_a_moment_before_it_is_sung()
    {
        var (vm, registry) = Make();
        registry.Register(new OneAnswer(new Lyrics(LyricsKind.Synced, [new(TimeSpan.FromSeconds(1), "one"), new(TimeSpan.FromSeconds(3), "two")], "Fake")));
        vm.IsOpen = true;
        vm.SetTrack(new NullWave.Models.Track { Title = "t", Artist = "a", FilePath = "C:/" + Guid.NewGuid() + ".mp3" });
        await Settle(vm);

        vm.SetPosition(TimeSpan.FromSeconds(2.5));
        Assert.Equal(0, vm.CurrentIndex);
        vm.SetPosition(TimeSpan.FromSeconds(2.7));
        Assert.Equal(1, vm.CurrentIndex);
    }

    [Fact]
    public async Task Synced_lines_load_and_the_highlight_follows_playback()
    {
        var (vm, registry) = Make();
        registry.Register(new OneAnswer(new Lyrics(LyricsKind.Synced,
            [new(TimeSpan.FromSeconds(1), "one"), new(TimeSpan.FromSeconds(3), "two"), new(TimeSpan.FromSeconds(6), "three")], "Fake")));
        vm.IsOpen = true;
        vm.SetTrack(new NullWave.Models.Track { Title = "t", Artist = "a", FilePath = "C:/" + Guid.NewGuid() + ".mp3" });
        await Settle(vm);

        Assert.Equal(NullWave.ViewModels.LyricsPanelState.Lines, vm.State);
        Assert.Equal(3, vm.Lines.Count);
        vm.SetPosition(TimeSpan.FromSeconds(4));
        Assert.Equal(1, vm.CurrentIndex);
        Assert.Equal((true, false, true), (vm.Lines[0].IsPast, vm.Lines[1].IsPast, vm.Lines[1].IsCurrent));
        Assert.Equal("Synced lyrics from Fake", vm.Credit);
    }

    private static readonly Lyrics TwoLines = new(LyricsKind.Synced, [new(TimeSpan.FromSeconds(1), "one"), new(TimeSpan.FromSeconds(3), "two")], "Fake");
    private static NullWave.Models.Track AnySong() => new() { Title = "t", Artist = "a", FilePath = "C:/" + Guid.NewGuid() + ".mp3" };

    [Fact]
    public async Task Lyrics_load_for_the_full_screen_page_without_opening_the_panel()
    {
        var (vm, registry) = Make();
        registry.Register(new OneAnswer(TwoLines));
        vm.SetTrack(AnySong());

        vm.IsShownElsewhere = true; // the page opens during a song
        await Settle(vm);
        Assert.Equal((NullWave.ViewModels.LyricsPanelState.Lines, false), (vm.State, vm.IsOpen));

        vm.SetTrack(AnySong()); // and the next song starts
        await Settle(vm);
        Assert.Equal((NullWave.ViewModels.LyricsPanelState.Lines, false), (vm.State, vm.IsOpen));
    }

    [Fact]
    public async Task The_line_moves_for_the_full_screen_page()
    {
        var (vm, registry) = Make();
        registry.Register(new OneAnswer(TwoLines));
        vm.IsShownElsewhere = true;
        vm.SetTrack(AnySong());
        await Settle(vm);

        vm.SetPosition(TimeSpan.FromSeconds(4));
        Assert.Equal(1, vm.CurrentIndex);
    }

    [Fact]
    public async Task Opening_the_page_over_the_open_panel_keeps_the_lyrics_and_closing_both_stops_loading()
    {
        var (vm, registry) = Make();
        registry.Register(new OneAnswer(TwoLines));
        vm.IsOpen = true;
        vm.SetTrack(AnySong());
        await Settle(vm);
        var line = vm.Lines[0];

        vm.IsShownElsewhere = true;
        Assert.Same(line, vm.Lines[0]); // not loaded a second time
        vm.IsShownElsewhere = false;
        vm.IsOpen = false;

        vm.SetTrack(AnySong());
        Assert.Equal(NullWave.ViewModels.LyricsPanelState.NoTrack, vm.State);
    }

    [Fact]
    public async Task A_panel_that_opens_again_shows_the_line_of_now()
    {
        var (vm, registry) = Make();
        registry.Register(new OneAnswer(TwoLines));
        vm.IsOpen = true;
        vm.SetTrack(AnySong());
        await Settle(vm);
        vm.IsOpen = false;
        vm.SetPosition(TimeSpan.FromSeconds(4));

        vm.IsShownElsewhere = true;
        await Settle(vm);
        Assert.Equal(1, vm.CurrentIndex);
    }
}
