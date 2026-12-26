using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NullWave.Helpers.Logging;
using NullWave.Views.Dialogs;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using System.Threading.Tasks;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels.Dialogs;

namespace NullWave.Tests;

public sealed class OnlineSearchTests : IDisposable
{
    private readonly DatabaseService _db = new();

    public OnlineSearchTests() => Clear();

    public void Dispose()
    {
        Clear();
        _db.Dispose();
    }

    private void Clear()
    {
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
    }

    private const string YouTube = """
        {"id":"inmtIsvuLQ0","title":"Band - Song","uploader":"Band","duration":215,"thumbnails":[{"url":"https://i.ytimg.com/a.jpg"},{"url":"https://i.ytimg.com/b.jpg"}]}
        WARNING: not json
        {"id":"PLnot-a-video","title":"A playlist"}
        {"broken
        {"id":"n61ULEU7CO0","title":"Other","channel":"Someone","duration":null}
        """;

    private const string SoundCloud = """
        {"url":"https://api.soundcloud.com/tracks/1","webpage_url":"https://soundcloud.com/a/clip?utm_source=x","title":"Clip","uploader":"A","duration":30.0}
        {"webpage_url":"https://soundcloud.com/a/full","title":"Full","uploader":"A","duration":355.776}
        {"webpage_url":"https://evil.example/x","title":"Elsewhere"}
        """;

    [Fact]
    public void Parses_one_track_per_line_and_skips_the_rest()
    {
        var hits = OnlineSearch.Parse(TrackSource.YouTube, YouTube);

        Assert.Equal(2, hits.Count);
        Assert.Equal("https://www.youtube.com/watch?v=inmtIsvuLQ0", hits[0].Url);
        Assert.Equal("https://i.ytimg.com/b.jpg", hits[0].Thumbnail);
        Assert.Equal(TimeSpan.FromSeconds(215), hits[0].Duration);
        Assert.Equal("Someone", hits[1].Uploader);
        Assert.Equal(TimeSpan.Zero, hits[1].Duration);
    }

    [Fact]
    public void Marks_thirty_second_soundcloud_clips_and_uses_the_page_link()
    {
        var hits = OnlineSearch.Parse(TrackSource.SoundCloud, SoundCloud);

        Assert.Equal(["https://soundcloud.com/a/clip", "https://soundcloud.com/a/full"], hits.Select(h => h.Url));
        Assert.Equal([true, false], hits.Select(h => h.IsPreview));
        Assert.False(new SearchHit(TrackSource.YouTube, "", "", "", TimeSpan.FromSeconds(30), null).IsPreview);
    }

    [Theory]
    [InlineData(TrackSource.YouTube, "ytsearch15:")]
    [InlineData(TrackSource.SoundCloud, "scsearch15:")]
    public void The_query_stays_one_argument_after_the_option_end(TrackSource source, string prefix)
    {
        const string query = "--exec \"calc\" & echo $(x)";
        var args = OnlineSearch.BuildArgs(source, query, new Preferences(), out _);

        Assert.Equal("--", args[^2]);
        Assert.Equal(prefix + query, args[^1]);
        Assert.Contains("--flat-playlist", args);
        Assert.Contains("--dump-json", args);
    }

    [Fact]
    public void The_address_to_listen_to_stays_one_argument_after_the_option_end()
    {
        var args = OnlineSearch.ListenArgs("--exec=calc", "out.%(ext)s", new Preferences(), out _);

        Assert.Equal("--", args[^2]);
        Assert.Equal("--exec=calc", args[^1]);
    }

    [Fact]
    public void A_file_to_keep_uses_the_format_from_the_settings()
    {
        Assert.Equal(["-f", "bestaudio/best", "--extract-audio", "--audio-format", "vorbis", "--audio-quality", "2"], DownloadService.SoundFormatArgs(true, "ogg", "192", isWindows: true));
        Assert.Equal(["-f", "bestaudio[ext=m4a]/bestaudio/best"], DownloadService.SoundFormatArgs(true, "best", "best", isWindows: true));
        Assert.Equal(["-f", "bestaudio[ext=m4a]/bestaudio/best"], DownloadService.SoundFormatArgs(false, "mp3", "320", isWindows: true)); // no FFmpeg: nothing to convert with
        var args = OnlineSearch.ListenArgs("https://example.com/a", "out.%(ext)s", new Preferences(), out _, ["-f", "chosen"]);
        Assert.Equal(["-q", "-f", "chosen"], args.Take(3));
        Assert.Single(args, "-f");
    }

    [Fact]
    public async Task Adding_skips_what_the_library_already_has()
    {
        var library = new LibraryService(_db, null, new PreferencesService(), startBackgroundWork: false); // not disposed: it closes _db
        library.Add(new Track { Title = "Song", Artist = "Band", Url = "https://soundcloud.com/band/song", Source = TrackSource.SoundCloud });
        var added = new List<(Track, bool)>();
        var vm = new OnlineSearchViewModel(library,
            (source, _, _) => Task.FromResult(source == TrackSource.YouTube
                ? new SearchOutcome(OnlineSearch.Parse(source, YouTube), false)
                : new SearchOutcome([], true)),
            () => Task.FromResult(true), (t, download) => added.Add((t, download)), downloadsEnabled: true) { Query = "band" };

        await vm.SearchAsync();

        Assert.Equal([true, false], vm.Rows.Select(r => r.InLibrary)); // same artist and title, another link
        vm.Selected.AddRange(vm.Rows);
        await vm.AddSelectedAsync(download: true);

        var (track, download) = Assert.Single(added);
        Assert.Equal("https://www.youtube.com/watch?v=n61ULEU7CO0", track.Url);
        Assert.True(download);
        Assert.Equal(2, library.GetAll().Count);
        Assert.All(vm.Rows, r => Assert.True(r.InLibrary));
    }

    [Fact]
    public async Task Listening_plays_a_file_as_music_and_a_second_click_stops_the_fetch()
    {
        var library = new LibraryService(_db, null, new PreferencesService(), startBackgroundWork: false);
        var played = new List<Track>();
        var fetch = new TaskCompletionSource<string?>();
        var file = Path.GetTempFileName();
        CancellationToken seen = default;
        var vm = new OnlineSearchViewModel(library,
            (source, _, _) => Task.FromResult(new SearchOutcome(source == TrackSource.YouTube ? OnlineSearch.Parse(source, YouTube) : [], false)),
            () => Task.FromResult(true), (_, _) => { }, downloadsEnabled: true)
        { Query = "x", Play = played.Add, Stop = _ => { }, Fetch = (_, ct) => { seen = ct; return fetch.Task; } };
        await vm.SearchAsync();
        var row = vm.Rows[0];

        var first = vm.ListenCommand.ExecuteAsync(row);
        Assert.True(row.IsFetching);
        await vm.ListenCommand.ExecuteAsync(row); // the second click
        Assert.True(seen.IsCancellationRequested);
        fetch.SetResult(null);
        await first;
        Assert.Empty(played);
        Assert.False(row.IsFetching);

        fetch = new TaskCompletionSource<string?>();
        fetch.SetResult(file);
        await vm.ListenCommand.ExecuteAsync(row);
        var track = Assert.Single(played);
        Assert.False(track.IsRadio);
        Assert.Equal(TrackSource.YouTube, track.Source);
        Assert.Equal(file, track.FilePath);
        Assert.True(row.IsListening);

        await vm.CloseAsync();
        Assert.False(File.Exists(file));
    }

    [Fact]
    public async Task Declined_terms_or_downloads_off_add_nothing()
    {
        var library = new LibraryService(_db, null, new PreferencesService(), startBackgroundWork: false);
        var accept = false;
        OnlineSearchViewModel Make(bool downloads) => new(library,
            (source, _, _) => Task.FromResult(new SearchOutcome(OnlineSearch.Parse(source, YouTube), false)),
            () => Task.FromResult(accept), (_, _) => { }, downloads) { Query = "x" };

        var vm = Make(downloads: true);
        await vm.SearchAsync();
        vm.Selected.AddRange(vm.Rows);
        await vm.AddSelectedAsync(download: false);
        Assert.Empty(library.GetAll());

        accept = true;
        var off = Make(downloads: false);
        await off.SearchAsync();
        off.Selected.AddRange(off.Rows);
        Assert.False(off.CanDownload);
        await off.AddSelectedAsync(download: true);
        Assert.Empty(library.GetAll());
    }

    [Fact]
    public async Task The_dialog_renders_small_without_binding_errors_and_a_click_on_a_row_selects_it()
    {
        var library = new LibraryService(_db, null, new PreferencesService(), startBackgroundWork: false);
        var vm = new OnlineSearchViewModel(library,
            (source, _, _) => Task.FromResult(new SearchOutcome(OnlineSearch.Parse(source, YouTube), false)),
            () => Task.FromResult(true), (_, _) => { }, downloadsEnabled: true) { Query = "x" };
        await vm.SearchAsync();

        var (errors, selected) = await SettingsViewBindingTests.Session.Dispatch(() =>
        {
            var events = new List<LogEvent>();
            var previous = Avalonia.Logging.Logger.Sink;
            Avalonia.Logging.Logger.Sink = new AvaloniaBindingLogSink(new LoggerConfiguration().WriteTo.Sink(new ListSink(events)).CreateLogger());
            try
            {
                var dialog = new OnlineSearchDialog { DataContext = vm, Width = 360, Height = 300 };
                dialog.Show();
                Dispatcher.UIThread.RunJobs();
                dialog.GetVisualDescendants().OfType<ListBox>().Single().SelectedIndex = 1;
                Dispatcher.UIThread.RunJobs();
                var count = vm.Selected.Count;
                dialog.Close();
                return (events.Select(e => e.RenderMessage()).ToList(), count);
            }
            finally { Avalonia.Logging.Logger.Sink = previous; }
        }, default);

        Assert.Empty(errors);
        Assert.Equal(1, selected);
    }

    private sealed class ListSink(List<LogEvent> events) : ILogEventSink
    {
        public void Emit(LogEvent logEvent) => events.Add(logEvent);
    }
}
