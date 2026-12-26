using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Time.Testing;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

/// <summary>A source of releases that writes down what it was asked.</summary>
internal sealed class FakeReleases : IMetadataProvider
{
    public Dictionary<string, List<ReleaseInfo>> Releases { get; } = [];
    public List<string> Asked { get; } = [];
    public HashSet<string> Broken { get; } = [];
    public HashSet<string> Silent { get; } = [];
    public Queue<IReadOnlyList<ArtistHit>?> Artists { get; } = new();
    public DateOnly LastSince { get; private set; }

    public string Id => "fake";
    public string Name => "Fake";
    public string Description => "";
    public PluginState State { get; set; } = PluginState.Available;
    public bool IsEnabled { get; set; } = true;
    public ProviderDescriptor Descriptor { get; } = new("fake", ProviderKind.Metadata, "Fake");
    public MetadataCapabilities Capabilities => MetadataCapabilities.Releases;
    public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default) => Task.FromResult(true);
    public Task ShutdownAsync(CancellationToken ct = default) => Task.CompletedTask;
    public Task<TrackMatch?> SearchTrackAsync(string title, string artist, CancellationToken ct = default) => Task.FromResult<TrackMatch?>(null);
    public Task<TrackDetails?> GetTrackInfoAsync(string title, string artist, CancellationToken ct = default) => Task.FromResult<TrackDetails?>(null);
    public Task<ArtistDetails?> GetArtistInfoAsync(string artist, CancellationToken ct = default) => Task.FromResult<ArtistDetails?>(null);

    public Task<IReadOnlyList<ArtistHit>?> FindArtistsAsync(string name, int limit, CancellationToken ct = default)
    {
        Asked.Add("find " + name);
        return Task.FromResult(Artists.Count > 0 ? Artists.Dequeue() : []);
    }

    public Task<IReadOnlyList<ReleaseInfo>?> GetReleasesAsync(string artistId, DateOnly since, CancellationToken ct = default)
    {
        Asked.Add(artistId);
        LastSince = since;
        if (Broken.Contains(artistId)) throw new InvalidOperationException("broken");
        return Task.FromResult<IReadOnlyList<ReleaseInfo>?>(Silent.Contains(artistId) ? null : Releases.GetValueOrDefault(artistId, []));
    }
}

[Collection("Database")]
public sealed class ArtistWatchTests : IDisposable
{
    private readonly DatabaseService _db = new();
    private readonly LibraryService _library;
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2027, 3, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly FakeReleases _source = new();
    private readonly ArtistWatchService _watch;
    private readonly bool _shown = DevMode.ShowFutureFeatures;
    private IMetadataProvider? _active;

    public ArtistWatchTests()
    {
        DevMode.ShowFutureFeatures = true;
        Clean();
        _library = new LibraryService(_db, null, null, startBackgroundWork: false);
        _active = _source;
        _watch = new ArtistWatchService(_db, _library, () => _active, _clock);
    }

    private void Clean()
    {
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        foreach (var artist in _db.GetFollowedArtists()) _db.DeleteFollowedArtist(artist.ArtistKey);
    }

    public void Dispose()
    {
        DevMode.ShowFutureFeatures = _shown;
        _watch.Dispose();
        _library.Dispose();
        Clean();
        _db.Dispose();
    }

    private DateOnly Today => DateOnly.FromDateTime(_clock.GetUtcNow().UtcDateTime);
    private void Out(string artist, string title, string kind = "single") => _source.Releases.GetOrAdd(artist).Add(new($"{artist}-{title}", title, Today, kind));
    private string[] Titles => _watch.New().Select(r => r.Title).ToArray();

    [Fact]
    public async Task Each_artist_is_asked_once_in_24_hours()
    {
        Assert.True(_watch.Follow("band", new("b1", "Band")));
        Assert.True(_watch.IsFollowing("band"));
        Out("b1", "Fresh");
        await _watch.CheckDueAsync(default);
        await _watch.CheckDueAsync(default);
        _clock.Advance(TimeSpan.FromHours(23));
        await _watch.CheckDueAsync(default);
        Assert.Equal(["b1"], _source.Asked);
        Assert.Equal(["Fresh"], Titles);
        _clock.Advance(TimeSpan.FromHours(2));
        await _watch.CheckDueAsync(default);
        Assert.Equal(2, _source.Asked.Count);
        Assert.Equal(["Fresh"], Titles);
    }

    [Fact]
    public async Task The_source_is_asked_from_the_day_of_following_but_for_60_days_at_most()
    {
        _watch.Follow("band", new("b1", "Band"));
        var followed = Today;
        await _watch.CheckDueAsync(default);
        Assert.Equal(followed, _source.LastSince);
        _clock.Advance(TimeSpan.FromDays(100));
        await _watch.CheckDueAsync(default);
        Assert.Equal(Today.AddDays(-60), _source.LastSince);
    }

    [Fact]
    public void The_51st_artist_is_refused()
    {
        for (var i = 0; i < ArtistWatchService.MaxArtists; i++) Assert.True(_watch.Follow($"a{i}", new($"{i}", $"A{i}")));
        Assert.True(_watch.IsFull);
        Assert.False(_watch.Follow("one more", new("x", "X")));
        Assert.True(_watch.Follow("a3", new("3b", "A3"))); // another choice for the same artist
        _watch.Unfollow("a0");
        Assert.True(_watch.Follow("one more", new("x", "X")));
    }

    [Fact]
    public async Task An_error_for_one_artist_does_not_stop_the_others_and_is_tried_again_at_the_next_look()
    {
        _watch.Follow("bad", new("b0", "Bad"));
        _watch.Follow("silent", new("s0", "Silent"));
        _watch.Follow("good", new("g0", "Good"));
        _source.Broken.Add("b0");
        _source.Silent.Add("s0");
        Out("g0", "Fresh");
        await _watch.CheckDueAsync(default);
        Assert.Equal(["Fresh"], Titles);
        _source.Broken.Clear();
        _source.Silent.Clear();
        _source.Asked.Clear();
        Out("b0", "Late");
        await _watch.CheckDueAsync(default);
        Assert.Equal(["b0", "s0"], _source.Asked.Order());
        Assert.Contains("Late", Titles);
    }

    [Fact]
    public async Task Without_an_answer_three_times_in_a_row_the_round_ends()
    {
        for (var i = 0; i < 6; i++) { _watch.Follow($"a{i}", new($"{i}", $"A{i}")); _source.Silent.Add($"{i}"); }
        await _watch.CheckDueAsync(default);
        Assert.Equal(3, _source.Asked.Count);
    }

    [Fact]
    public async Task Without_a_source_or_hidden_nothing_is_asked()
    {
        _watch.Follow("band", new("b1", "Band"));
        _active = null;
        Assert.False(_watch.HasSource);
        await _watch.CheckDueAsync(default);
        Assert.Null(await _watch.FindAsync("Band", default));
        _active = _source;
        DevMode.ShowFutureFeatures = false;
        await _watch.CheckDueAsync(default);
        _watch.Start();
        _clock.Advance(TimeSpan.FromHours(3));
        Assert.Empty(_source.Asked);
    }

    [Fact]
    public async Task An_id_of_another_source_is_not_sent_to_this_one()
    {
        _db.SaveFollowedArtist(new FollowedArtistRecord { ArtistKey = "band", Name = "Band", SourceId = "77", Source = "other" });
        await _watch.CheckDueAsync(default);
        Assert.Empty(_source.Asked);
    }

    [Fact]
    public async Task Dismissed_and_added_ones_do_not_come_back()
    {
        _watch.Follow("band", new("b1", "Band"));
        Out("b1", "One");
        Out("b1", "Two");
        Out("b1", "Three");
        await _watch.CheckDueAsync(default);
        _watch.SetState("b1-One", ReleaseState.Dismissed);
        _watch.SetState("b1-Two", ReleaseState.Added);
        Assert.Equal(["Three"], Titles);
        _clock.Advance(TimeSpan.FromDays(2));
        await _watch.CheckDueAsync(default);
        Assert.Equal(["Three"], Titles);
        _clock.Advance(TimeSpan.FromDays(60));
        Assert.Empty(Titles); // no news any more
    }

    [Fact]
    public async Task A_single_in_the_library_is_not_new_also_with_a_guest()
    {
        Assert.True(_library.Add(new Track { Title = "Mine", Artist = "Band feat. Guest", Url = "https://example.com/1" }));
        _watch.Follow(TrackCollections.ArtistKey(new Track { Artist = "Band" }), new("b1", "Band"));
        Out("b1", "Mine");
        Out("b1", "Other");
        await _watch.CheckDueAsync(default);
        Assert.Equal(["Other"], Titles);
    }

    [Fact]
    public async Task Not_following_any_more_takes_its_releases_away()
    {
        _watch.Follow("band", new("b1", "Band"));
        Out("b1", "One");
        await _watch.CheckDueAsync(default);
        var changed = 0;
        _watch.Changed += () => changed++;
        _watch.Unfollow("band");
        Assert.Equal(1, changed);
        Assert.False(_watch.IsFollowing("band"));
        Assert.Empty(Titles);
    }

    [Fact]
    public async Task Not_following_any_more_while_the_source_answers_brings_nothing_back()
    {
        _watch.Follow("band", new("b1", "Band"));
        Out("b1", "One");
        _active = new Slow(_source, () => _watch.Unfollow("band"));
        await _watch.CheckDueAsync(default);
        Assert.Empty(Titles);
        Assert.False(_watch.IsFollowing("band"));
    }

    [Fact]
    public async Task A_busy_source_is_asked_for_the_name_a_second_time()
    {
        _source.Artists.Enqueue(null);
        _source.Artists.Enqueue([new("1", "Band") { About = "rock" }]);
        Assert.Equal("rock", (await _watch.FindAsync("Band", default))!.Single().About);
        Assert.Equal(2, _source.Asked.Count);
    }

    [Fact]
    public async Task The_first_look_comes_a_minute_after_the_start()
    {
        _watch.Follow("band", new("b1", "Band"));
        _watch.Start();
        _clock.Advance(TimeSpan.FromSeconds(59));
        Assert.Empty(_source.Asked);
        _clock.Advance(TimeSpan.FromSeconds(2));
        for (var i = 0; i < 100 && _source.Asked.Count == 0; i++) await Task.Delay(20);
        Assert.Single(_source.Asked);
    }

    /// <summary>Does something while the answer is on its way.</summary>
    private sealed class Slow(FakeReleases inner, Action meanwhile) : IMetadataProvider
    {
        public string Id => inner.Id;
        public string Name => inner.Name;
        public string Description => "";
        public PluginState State { get; set; } = PluginState.Available;
        public bool IsEnabled { get; set; } = true;
        public ProviderDescriptor Descriptor => inner.Descriptor;
        public MetadataCapabilities Capabilities => inner.Capabilities;
        public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default) => Task.FromResult(true);
        public Task ShutdownAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task<TrackMatch?> SearchTrackAsync(string title, string artist, CancellationToken ct = default) => Task.FromResult<TrackMatch?>(null);
        public Task<TrackDetails?> GetTrackInfoAsync(string title, string artist, CancellationToken ct = default) => Task.FromResult<TrackDetails?>(null);
        public Task<ArtistDetails?> GetArtistInfoAsync(string artist, CancellationToken ct = default) => Task.FromResult<ArtistDetails?>(null);
        public Task<IReadOnlyList<ReleaseInfo>?> GetReleasesAsync(string artistId, DateOnly since, CancellationToken ct = default)
        {
            meanwhile();
            return inner.GetReleasesAsync(artistId, since, ct);
        }
    }
}

internal static class DictionaryLists
{
    public static List<T> GetOrAdd<T>(this Dictionary<string, List<T>> lists, string key) => lists.TryGetValue(key, out var list) ? list : lists[key] = [];
}
