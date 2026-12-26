using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Time.Testing;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using NullWave.Services;
using NullWave.ViewModels;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class ArtistWatchViewModelTests : IDisposable
{
    private readonly DatabaseService _db = new();
    private readonly LibraryService _library;
    private readonly FakeReleases _source = new();
    private readonly ArtistWatchService _watch;
    private readonly ArtistWatchViewModel _vm;
    private readonly bool _shown = DevMode.ShowFutureFeatures;
    private readonly List<string> _told = [], _searched = [];
    private Action? _added;
    private IMetadataProvider? _active;
    private ArtistHit? _choice = new("b1", "Band");

    public ArtistWatchViewModelTests()
    {
        DevMode.ShowFutureFeatures = true;
        Clean();
        _library = new LibraryService(_db, null, null, startBackgroundWork: false);
        _active = _source;
        _watch = new ArtistWatchService(_db, _library, () => _active, new FakeTimeProvider(new DateTimeOffset(2027, 3, 3, 12, 0, 0, TimeSpan.Zero)));
        _vm = new ArtistWatchViewModel(_watch, _ => Task.FromResult<ArtistHit?>(_choice), (query, added) => { _searched.Add(query); _added = added; }, (text, _) => _told.Add(text), (url, _) => Task.FromResult<string?>("file of " + url));
        _vm.Show("band", "Band");
    }

    private void Clean() { foreach (var artist in _db.GetFollowedArtists()) _db.DeleteFollowedArtist(artist.ArtistKey); }

    public void Dispose()
    {
        DevMode.ShowFutureFeatures = _shown;
        _watch.Dispose();
        _library.Dispose();
        Clean();
        _db.Dispose();
    }

    private static string L(string key) => LocalizationService.Instance[key];

    [Fact]
    public async Task The_button_follows_the_chosen_artist_and_stops_again()
    {
        Assert.Equal(L("Artist_Watch"), _vm.ButtonText);
        await _vm.ToggleCommand.ExecuteAsync(null);
        Assert.True(_vm.IsFollowing);
        Assert.Equal(L("Artist_Watching"), _vm.ButtonText);
        Assert.Equal("b1", _db.GetFollowedArtists().Single().SourceId);
        _vm.Show("other", "Other");
        Assert.False(_vm.IsFollowing);
        _vm.Show("band", "Band");
        await _vm.ToggleCommand.ExecuteAsync(null);
        Assert.False(_vm.IsFollowing);
    }

    [Fact]
    public async Task None_of_these_follows_nobody()
    {
        _choice = null;
        await _vm.ToggleCommand.ExecuteAsync(null);
        Assert.False(_vm.IsFollowing);
        Assert.Empty(_told);
    }

    [Fact]
    public async Task Without_a_source_the_button_says_what_is_missing()
    {
        _active = null;
        await _vm.ToggleCommand.ExecuteAsync(null);
        Assert.Equal([L("Artist_Watch_NoSource")], _told);
        Assert.Empty(_db.GetFollowedArtists());
    }

    [Fact]
    public async Task At_50_artists_it_says_so_before_it_asks_the_source()
    {
        for (var i = 0; i < ArtistWatchService.MaxArtists; i++) _watch.Follow($"a{i}", new($"{i}", $"A{i}"));
        await _vm.ToggleCommand.ExecuteAsync(null);
        Assert.Equal([L("Artist_Watch_Full")], _told);
        Assert.Empty(_source.Asked);
    }

    [Fact]
    public async Task A_new_release_can_be_opened_and_hidden()
    {
        _watch.Follow("band", new("b1", "Band"));
        _source.Releases["b1"] = [new("r1", "One", new(2027, 3, 3), "album") { CoverUrl = "https://example.com/c" }, new("r2", "Two", new(2027, 3, 3), "single")];
        await _watch.CheckDueAsync(default);
        _vm.Refresh();
        Assert.True(_vm.HasNew);
        var one = _vm.New.Single(r => r.Title == "One");
        Assert.Contains("Band", one.Line);
        Assert.Contains(L("Artist_Kind_album"), one.Line);
        Assert.Equal("file of https://example.com/c", one.Cover);

        _vm.OpenCommand.Execute(one);
        Assert.Equal(["Band One"], _searched);
        Assert.Equal(2, _vm.New.Count); // looking is not adding
        _added!();
        Assert.Equal(["Two"], _vm.New.Select(r => r.Title));
        _vm.HideCommand.Execute(_vm.New.Single());
        Assert.False(_vm.HasNew);
        _vm.Refresh();
        Assert.False(_vm.HasNew);
        Assert.Equal([(int)ReleaseState.Added, (int)ReleaseState.Dismissed], _db.GetSeenReleases().OrderBy(r => r.ReleaseId).Select(r => r.State));
    }

    [Fact]
    public async Task A_cover_never_gets_the_id_of_a_source_as_its_file_name()
    {
        var keys = new List<string>();
        var vm = new ArtistWatchViewModel(_watch, _ => Task.FromResult<ArtistHit?>(null), (_, _) => { }, (_, _) => { }, (_, key) => { keys.Add(key); return Task.FromResult<string?>(null); });
        _watch.Follow("band", new("b1", "Band"));
        _source.Releases["b1"] = [new("x/../../../a", "One", new(2027, 3, 3), "album") { CoverUrl = "https://example.com/c" }];
        await _watch.CheckDueAsync(default);
        vm.Refresh();
        Assert.Matches("^release-[0-9A-F]{64}$", Assert.Single(keys));
    }

    [Fact]
    public async Task The_question_tells_nobody_found_from_no_answer()
    {
        var found = new ArtistPickViewModel("Band", (_, _) => Task.FromResult<IReadOnlyList<ArtistHit>?>([new("1", "Band"), new("2", "Band") { About = "another" }]));
        await found.StartAsync(default);
        Assert.Equal(["1", "2"], found.Artists.Select(a => a.Id));
        Assert.Null(found.Status);
        Assert.False(found.IsBusy);
        var nobody = new ArtistPickViewModel("Band", (_, _) => Task.FromResult<IReadOnlyList<ArtistHit>?>([]));
        await nobody.StartAsync(default);
        Assert.Equal(L("Artist_Watch_Nobody"), nobody.Status);
        var silent = new ArtistPickViewModel("Band", (_, _) => Task.FromResult<IReadOnlyList<ArtistHit>?>(null));
        await silent.StartAsync(default);
        Assert.Equal(L("Artist_Watch_Failed"), silent.Status);
    }

    // The service is often busy for a moment; the question must not be asked from the start again.
    [Fact]
    public async Task No_answer_can_be_tried_again_in_the_same_question()
    {
        var asked = 0;
        var vm = new ArtistPickViewModel("Band", (_, _) => Task.FromResult<IReadOnlyList<ArtistHit>?>(++asked == 1 ? null : [new("1", "Band")]));
        await vm.StartAsync(default);
        Assert.True(vm.CanRetry);

        await vm.RetryCommand.ExecuteAsync(null);

        Assert.False(vm.CanRetry);
        Assert.Null(vm.Status);
        Assert.Single(vm.Artists);
    }
}
