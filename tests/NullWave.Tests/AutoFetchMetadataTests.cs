using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using NullWave.Services;
using NullWave.Services.Integration;
using NullWave.Services.SmartSorting;
using Xunit;

namespace NullWave.Tests;

// The "Automatic online lookups" switch (Preferences.AutoFetchMetadata) gates automatic metadata lookups.
[Collection("Database")]
public sealed class AutoFetchMetadataTests : IDisposable
{
    private readonly DatabaseService _db = new();
    private readonly PreferencesService _prefs = new();
    private readonly LibraryService _library;
    private readonly CountingProvider _provider = new();
    private readonly MetadataLookup _lookup;
    private readonly LastFmEnrichmentService _enrichment;

    public AutoFetchMetadataTests()
    {
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
        _prefs.ResetToDefaults();
        _library = new LibraryService(_db, null, _prefs, startBackgroundWork: false); // not disposed: it closes _db
        _lookup = new MetadataLookup(() => _provider);
        _enrichment = new LastFmEnrichmentService(_lookup, _library, new LocalAIService(), _prefs);
    }

    public void Dispose()
    {
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
        _prefs.ResetToDefaults();
        _db.Dispose();
    }

    private Track AddUntagged()
    {
        var t = new Track { Title = "Some Song", Artist = "Some Artist", Source = TrackSource.Local };
        _library.Add(t);
        return t;
    }

    private async Task<bool> ProviderCalledWithinAsync(TimeSpan timeout)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < timeout)
        {
            if (_provider.Calls > 0) return true;
            await Task.Delay(20);
        }
        return false;
    }

    [Fact]
    public void Off_skips_enrich_and_automatic_backfill()
    {
        _prefs.Update(p => p.AutoFetchMetadata = false);
        var track = AddUntagged();

        _enrichment.EnrichAsync(track);
        _enrichment.BackfillAsync();

        // Both gates return before any work is scheduled.
        Assert.Equal(0, _provider.Calls);
    }

    [Fact]
    public async Task On_enrich_calls_the_provider()
    {
        _enrichment.EnrichAsync(AddUntagged());
        Assert.True(await ProviderCalledWithinAsync(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task On_backfill_calls_the_provider()
    {
        AddUntagged();
        _enrichment.BackfillAsync();
        Assert.True(await ProviderCalledWithinAsync(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task Manual_backfill_runs_with_lookups_off()
    {
        _prefs.Update(p => p.AutoFetchMetadata = false);
        AddUntagged();
        _enrichment.BackfillAsync(manual: true);
        Assert.True(await ProviderCalledWithinAsync(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task Album_art_skips_the_lookup_when_off()
    {
        bool enabled = false;
        var art = new AlbumArtService(_lookup, () => enabled);
        var track = new Track { Title = "Some Artist - Some Song", Source = TrackSource.Local };

        await art.GetArtPathAsync(track);
        Assert.Equal(0, _provider.Calls);

        enabled = true;
        await art.GetArtPathAsync(track);
        Assert.True(_provider.Calls > 0);
    }

    [Fact]
    public async Task Album_art_searches_with_the_artist_of_the_track()
    {
        await new AlbumArtService(_lookup).GetArtPathAsync(
            new Track { Title = "Some Song", Artist = "Some Artist", Source = TrackSource.Local });

        Assert.Equal(("Some Song", "Some Artist"), _provider.FirstAsked);
    }

    private sealed class CountingProvider : IMetadataProvider
    {
        public (string Title, string Artist)? FirstAsked;
        private int _calls;
        public int Calls => Volatile.Read(ref _calls);
        public ProviderDescriptor Descriptor { get; } = new("fake-meta", ProviderKind.Metadata, "Fake");
        public string Id => "fake-meta";
        public string Name => "Fake";
        public string Description => "fake";
        public PluginState State { get; set; } = PluginState.Available;
        public bool IsEnabled { get; set; } = true;
        public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default) => Task.FromResult(true);
        public Task ShutdownAsync(CancellationToken ct = default) => Task.CompletedTask;
        public MetadataCapabilities Capabilities => MetadataCapabilities.TrackInfo;
        public Task<TrackMatch?> SearchTrackAsync(string title, string artist, CancellationToken ct = default) => Task.FromResult<TrackMatch?>(null);
        public Task<TrackDetails?> GetTrackInfoAsync(string title, string artist, CancellationToken ct = default)
        {
            FirstAsked ??= (title, artist);
            Interlocked.Increment(ref _calls);
            return Task.FromResult<TrackDetails?>(null);
        }
        public Task<ArtistDetails?> GetArtistInfoAsync(string artist, CancellationToken ct = default) => Task.FromResult<ArtistDetails?>(null);
    }
}
