using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;
using NullWave.Services;
using NullWave.Services.Plugins;
using Xunit;

namespace NullWave.Tests;

public class DiscoveryServiceTests
{
    [Fact]
    public void Tidy_drops_known_repeated_and_blank_suggestions_and_keeps_the_limit()
    {
        var recent = new[] { new TrackInfo("Song A", "Band") };
        var answer = new[]
        {
            new TrackInfo("song a", "BAND"), new TrackInfo("New 1", "X"), new TrackInfo("new 1", "x"),
            new TrackInfo("", "Y"), new TrackInfo("New 2", "Z"), new TrackInfo("New 3", "W"),
        };
        var tidy = DiscoveryService.Tidy(answer, recent, 2);
        Assert.Equal(["New 1", "New 2"], tidy.Select(t => t.Title));
    }

    [Fact]
    public void Tidy_of_nothing_is_empty() => Assert.Empty(DiscoveryService.Tidy(null, [], 5));

    private sealed class FakeDiscovery : IDiscoveryProvider
    {
        public ProviderDescriptor Descriptor { get; } = new("fake-disc", ProviderKind.Discovery, "d");
        public string Id => "fake-disc"; public string Name => "d"; public string Description => "d";
        public PluginState State { get; set; } = PluginState.Available;
        public bool IsEnabled { get; set; } = true;
        public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default) => Task.FromResult(true);
        public Task ShutdownAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task<IReadOnlyList<TrackInfo>> GetRecommendationsAsync(IReadOnlyList<TrackInfo> recent, int limit, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<TrackInfo>>([new TrackInfo("Found", "Someone")]);
    }

    [Fact]
    public async Task A_registered_provider_answers_and_no_provider_means_empty()
    {
        var file = Path.Combine(Path.GetTempPath(), "nw-disc-" + Guid.NewGuid().ToString("N") + ".json");
        var prefs = new PreferencesService(file);
        var registry = new ProviderRegistry(prefs);
        var service = new DiscoveryService(registry);
        var recent = new[] { new TrackInfo("t", "a") };
        Assert.False(service.IsAvailable);
        Assert.Empty(await service.RecommendAsync(recent, 5));
        registry.Register(new FakeDiscovery());
        Assert.True(service.IsAvailable);
        Assert.Equal("Found", Assert.Single(await service.RecommendAsync(recent, 5)).Title);
        prefs.Dispose();
        File.Delete(file);
    }
}

public class PluginImportServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "nw-imp-" + Guid.NewGuid().ToString("N"));
    private readonly DatabaseService _db = new();
    private readonly PreferencesService _prefs;
    private readonly LibraryService _library;
    private readonly PlaylistService _playlists;
    private readonly ProviderRegistry _registry;

    public PluginImportServiceTests()
    {
        Directory.CreateDirectory(_root);
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
        _prefs = new PreferencesService(Path.Combine(_root, "prefs.json"));
        _library = new LibraryService(_db, null, _prefs, startBackgroundWork: false);
        _playlists = new PlaylistService(_db, _library);
        _registry = new ProviderRegistry(_prefs);
    }

    public void Dispose()
    {
        _library.Dispose();
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
        _prefs.Dispose(); _db.Dispose();
        try { Directory.Delete(_root, true); } catch { }
    }

    private sealed class FakeImport(ImportedPlaylist? answer, bool throwsInCanImport = false, ManualResetEventSlim? hang = null) : IPlaylistImportProvider
    {
        public ProviderDescriptor Descriptor { get; } = new("fake-imp", ProviderKind.PlaylistImport, "i");
        public string Id => "fake-imp"; public string Name => "i"; public string Description => "i";
        public PluginState State { get; set; } = PluginState.Available;
        public bool IsEnabled { get; set; } = true;
        public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default) => Task.FromResult(true);
        public Task ShutdownAsync(CancellationToken ct = default) => Task.CompletedTask;
        public bool CanImport(string url)
        {
            hang?.Wait(TimeSpan.FromSeconds(10));
            return throwsInCanImport ? throw new InvalidOperationException("boom") : url.StartsWith("https://lists.example/");
        }
        public Task<ImportedPlaylist?> ImportAsync(string url, CancellationToken ct = default) => Task.FromResult(answer);
    }

    [Fact]
    public async Task A_taken_link_becomes_one_playlist_and_bad_entries_are_skipped()
    {
        var name = "Mix " + Guid.NewGuid().ToString("N")[..6];
        _registry.Register(new FakeImport(new ImportedPlaylist(name,
        [
            new("One", "A", null, "https://cdn.example/1"),
            new("Two", "B", "Alb", "https://cdn.example/2"),
            new("NoUrl", "C", null, null),
            new("File", "D", null, "file:///C:/secret.mp3"),
            new("", "E", null, "https://cdn.example/5"),
        ])));
        var service = new PluginImportService(_registry, _library, _playlists, TimeSpan.FromSeconds(30)); // a slow CI thread pool
        var result = await service.ImportAsync("https://lists.example/abc");
        Assert.NotNull(result);
        Assert.Equal((2, 0), (result!.Added, result.AlreadyHad));
        Assert.Equal(["C - NoUrl", "D - File", "https://cdn.example/5"], result.Missing);
        Assert.Equal(2, _playlists.GetAll().Single(p => p.Name == name).Tracks.Count);
    }

    [Fact]
    public async Task A_provider_whose_check_hangs_counts_as_no()
    {
        using var release = new ManualResetEventSlim(false);
        _registry.Register(new FakeImport(null, hang: release));
        var clock = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            Assert.Null(await new PluginImportService(_registry, _library, _playlists).FindProviderAsync("https://lists.example/abc"));
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5), $"Took {clock.Elapsed}");
        }
        finally { release.Set(); }
    }

    [Fact]
    public async Task A_link_nobody_takes_or_a_provider_that_throws_gives_null()
    {
        var service = new PluginImportService(_registry, _library, _playlists);
        Assert.Null(await service.ImportAsync("https://lists.example/abc"));
        _registry.Register(new FakeImport(null, throwsInCanImport: true));
        Assert.Null(await service.FindProviderAsync("https://lists.example/abc"));
        Assert.Null(await service.ImportAsync("https://lists.example/abc"));
    }
}
