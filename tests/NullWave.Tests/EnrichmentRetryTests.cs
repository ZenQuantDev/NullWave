using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using NullWave.Services;
using NullWave.Services.Integration;
using NullWave.Services.SmartSorting;
using Xunit;

namespace NullWave.Tests;

// A track no source knows is not asked about again at every start.
[Collection("Database")]
public sealed class EnrichmentRetryTests : IDisposable
{
    private readonly DatabaseService _db = new();
    private readonly PreferencesService _prefs = new();
    private readonly LibraryService _library;
    private readonly string _tried = Path.Combine(Path.GetTempPath(), "nw-tried-" + Guid.NewGuid().ToString("N") + ".json");
    private readonly Source _source = new();
    private readonly LastFmEnrichmentService _enrichment;

    public EnrichmentRetryTests()
    {
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
        _prefs.ResetToDefaults();
        _library = new LibraryService(_db, null, _prefs, startBackgroundWork: false);
        _enrichment = new LastFmEnrichmentService(new MetadataLookup(() => _source), _library, new LocalAIService(), _prefs, _tried);
    }

    public void Dispose()
    {
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
        _prefs.ResetToDefaults();
        _db.Dispose();
        File.Delete(_tried);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 300 && !condition(); i++) await Task.Delay(50); // the completion event needs a UI loop the tests do not have
        Assert.True(condition());
    }

    [Fact]
    public async Task A_track_nobody_knew_waits_a_week_but_a_manual_run_asks_again()
    {
        var obscure = new Track { Title = "Obscure Demo", Artist = "B", Source = TrackSource.Local };
        _library.Add(obscure);
        _enrichment.RememberTried([obscure]); // what a finished run writes for the tracks it found nothing for

        _enrichment.BackfillAsync(); // next start: left alone
        await Task.Delay(500);
        Assert.Equal(0, _source.Asked("Obscure Demo"));

        _enrichment.BackfillAsync(manual: true);
        await WaitUntilAsync(() => _source.Asked("Obscure Demo") == 1);
    }

    [Fact]
    public void New_tags_never_replace_the_ones_a_song_has()
    {
        var own = new Track { Title = "A", Tags = ["mine", "Rock"] };
        Assert.False(LastFmEnrichmentService.AddTags(own, ["pop"], addToExisting: false)); // tagged by hand while the lookup ran
        Assert.True(LastFmEnrichmentService.AddTags(own, ["rock", "pop"], addToExisting: true)); // re-sync
        Assert.Equal(["mine", "Rock", "pop"], own.Tags);
        Assert.False(LastFmEnrichmentService.AddTags(own, ["ROCK"], addToExisting: true));
    }

    private sealed class Source : IMetadataProvider
    {
        private readonly Dictionary<string, int> _asked = new();
        public int Asked(string title) { lock (_asked) return _asked.GetValueOrDefault(title); }
        public ProviderDescriptor Descriptor { get; } = new("fake-tags", ProviderKind.Metadata, "Fake");
        public string Id => "fake-tags";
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
            lock (_asked) _asked[title] = _asked.GetValueOrDefault(title) + 1;
            return Task.FromResult<TrackDetails?>(title == "Good Song" ? new TrackDetails(title, artist) { Tags = ["rock"] } : null);
        }
        public Task<ArtistDetails?> GetArtistInfoAsync(string artist, CancellationToken ct = default) => Task.FromResult<ArtistDetails?>(null);
    }
}
