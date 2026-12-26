using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using NullWave.Services;
using NullWave.Services.Plugins;
using NullWave.ViewModels.Dialogs;
using Xunit;

namespace NullWave.Tests;

public sealed class AlbumVersionViewModelTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("nw-version-").FullName;
    private readonly Track _song = new() { Title = "Paper Boats", Artist = "The Lanterns", Url = "https://www.youtube.com/watch?v=aaaaaaaaaaa", Source = TrackSource.YouTube, FilePath = "own", Duration = TimeSpan.FromSeconds(251) };
    private readonly List<string> _used = [], _fetched = [];
    private TrackDetails? _found = new("Paper Boats", "The Lanterns") { Duration = TimeSpan.FromSeconds(213) };
    private bool _consent = true, _busy;
    private Track? _playing;
    private Task<bool> _swapping = Task.FromResult(true);

    public void Dispose() => Directory.Delete(_dir, true);

    private static uint[] Sound(int seed) { var random = new Random(seed); return Enumerable.Range(0, 1500).Select(_ => (uint)random.NextInt64(0, 1L << 32)).ToArray(); }

    private static SearchHit Hit(string id, int seconds, string channel) =>
        new(TrackSource.YouTube, "https://www.youtube.com/watch?v=" + id, "Paper Boats", channel, TimeSpan.FromSeconds(seconds), null);

    private AlbumVersionViewModel Make(params SearchHit[] hits) => new(_song,
        (_, _, _) => _busy ? NoAnswer() : Task.FromResult(_found), (_, _, _) => Task.FromResult(new SearchOutcome(hits, false)), () => Task.FromResult(_consent),
        (url, _) => { _fetched.Add(url); var file = Path.Combine(_dir, url[^11..] + ".m4a"); File.WriteAllText(file, ""); return Task.FromResult<string?>(file); },
        (file, _) => Task.FromResult<uint[]?>(Sound(file.EndsWith("other000000.m4a") ? 2 : 1)),
        url => url.EndsWith("taken000000") ? new Track() : null,
        (file, url) => { _used.Add(url[^11..]); return _swapping; })
    { Play = t => _playing = t, Stop = _ => _playing = null };

    [Fact]
    public async Task Three_results_the_best_first()
    {
        var vm = Make(Hit("same0000000", 214, "Someone"), Hit("other000000", 216, "The Lanterns - Topic"), Hit("taken000000", 213, "A"), Hit("fourth00000", 211, "B"));
        await vm.StartAsync();
        Assert.Equal(["The Lanterns - Topic", "A", "Someone"], vm.Rows.Select(r => r.Channel));
        Assert.Equal([true, false, true], vm.Rows.Select(r => r.CanUse));
        Assert.Contains("4:11", vm.LengthText);
        Assert.Contains("3:33", vm.LengthText);
        Assert.Empty(_fetched); // nothing is loaded before a click
    }

    [Fact]
    public async Task The_same_recording_is_used_at_once_another_one_only_after_a_second_click()
    {
        var vm = Make(Hit("same0000000", 213, "A"), Hit("other000000", 214, "B"));
        await vm.StartAsync();
        var closed = 0;
        vm.Finished += () => closed++;

        await vm.UseCommand.ExecuteAsync(vm.Rows[1]);
        Assert.False(vm.Rows[1].IsSame);
        Assert.Empty(_used);
        await vm.UseCommand.ExecuteAsync(vm.Rows[1]);
        await vm.UseCommand.ExecuteAsync(vm.Rows[0]);
        Assert.True(vm.Rows[0].IsSame);
        Assert.Equal(["other000000", "same0000000"], _used);
        Assert.Equal(2, closed);
        Assert.Equal(2, _fetched.Count); // the second click takes the file that is there
    }

    [Fact]
    public async Task Listening_loads_once_stops_and_leaves_no_files()
    {
        var vm = Make(Hit("other000000", 213, "A"));
        await vm.StartAsync();
        await vm.ListenCommand.ExecuteAsync(vm.Rows[0]);
        Assert.True(vm.Rows[0].IsListening);
        Assert.Equal(TimeSpan.FromSeconds(213), _playing!.Duration);
        await vm.ListenCommand.ExecuteAsync(vm.Rows[0]);
        Assert.Null(_playing);
        await vm.ListenCommand.ExecuteAsync(vm.Rows[0]);
        vm.PreviewEnded(_playing!);
        Assert.False(vm.Rows[0].IsListening);
        await vm.UseCommand.ExecuteAsync(vm.Rows[0]); // heard already: one click is enough
        Assert.Single(_used);
        Assert.Single(_fetched);
        await vm.CloseAsync();
        Assert.Empty(Directory.GetFiles(_dir));
    }

    [Fact]
    public async Task The_window_stays_open_only_while_the_file_is_being_swapped()
    {
        var swap = new TaskCompletionSource<bool>();
        _swapping = swap.Task;
        var vm = Make(Hit("same0000000", 213, "A"));
        await vm.StartAsync();
        var closable = false;
        vm.Finished += () => closable = !vm.IsSwapping;
        Assert.False(vm.IsSwapping);
        var use = vm.UseCommand.ExecuteAsync(vm.Rows[0]);
        for (var i = 0; i < 200 && _used.Count == 0; i++) await Task.Delay(10);
        Assert.True(vm.IsSwapping); // closing now would lose the message with "Undo"
        swap.SetResult(true);
        await use;
        Assert.True(closable);
    }

    [Fact]
    public async Task Without_consent_nothing_is_loaded()
    {
        _consent = false;
        var vm = Make(Hit("same0000000", 213, "A"));
        await vm.StartAsync();
        await vm.ListenCommand.ExecuteAsync(vm.Rows[0]);
        await vm.UseCommand.ExecuteAsync(vm.Rows[0]);
        Assert.Empty(_fetched);
        Assert.Empty(_used);
    }

    private static async Task<TrackDetails?> NoAnswer() =>
        await ProviderCaller.CallAsync<TrackDetails>(new Plugins.PluginManagerInitializationTests.FakePlugin("busy", (_, _) => Task.FromResult(true)),
            _ => throw new System.Net.Http.HttpRequestException("503"));

    [Fact]
    public async Task A_busy_source_is_not_reported_as_not_knowing_the_song()
    {
        _busy = true;
        var vm = Make(Hit("same0000000", 213, "A"));
        await vm.StartAsync();
        Assert.Equal(LocalizationService.Instance["Version_Busy"], vm.Status);
    }

    [Theory]
    [InlineData(null, "Version_Unknown")]
    [InlineData(0, "Version_Unknown")]
    [InlineData(240, "Version_Already")]
    [InlineData(200, "Version_None")]
    public async Task It_says_why_there_is_nothing(int? albumSeconds, string text)
    {
        _found = albumSeconds is { } s ? new TrackDetails("Paper Boats", "The Lanterns") { Duration = s > 0 ? TimeSpan.FromSeconds(s) : null } : null;
        var vm = Make(Hit("same0000000", 213, "A"));
        await vm.StartAsync();
        Assert.Empty(vm.Rows);
        Assert.Equal(LocalizationService.Instance[text], vm.Status);
    }
}
