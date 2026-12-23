using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using NullWave.Services;
using NullWave.Services.Plugins;
using NullWave.Services.Radio;

namespace NullWave.Tests;

public class RadioStreamHealerTests
{
    private static Track RadioTrack(string? url, params string[] tags) => new()
    {
        Id = Guid.NewGuid(),
        Title = "Test FM",
        MediaType = MediaType.Radio,
        Url = url,
        Tags = new List<string>(tags)
    };

    private sealed class FakeRadio(string id) : IRadioProvider
    {
        public ProviderDescriptor Descriptor { get; } = new(id, ProviderKind.Radio, id);
        public string Id => id;
        public string Name => id;
        public string Description => id;
        public PluginState State { get; set; } = PluginState.Available;
        public bool IsEnabled { get; set; } = true;
        public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default) => Task.FromResult(true);
        public Task ShutdownAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task<List<RadioStationInfo>> SearchStationsAsync(string query, int limit = 50, CancellationToken ct = default) => Task.FromResult(new List<RadioStationInfo>());
        public Task<List<RadioStationInfo>> GetTopStationsAsync(int limit = 50, CancellationToken ct = default) => Task.FromResult(new List<RadioStationInfo>());
        public Task<RadioStationInfo?> GetStationAsync(string stationId, CancellationToken ct = default) => Task.FromResult<RadioStationInfo?>(null);
        public Task<string?> ResolveStreamUrlAsync(string stationId, CancellationToken ct = default) => Task.FromResult<string?>(null);
    }

    [Fact]
    public void A_station_from_another_plugin_is_never_looked_up_in_radio_browser()
    {
        Assert.Equal("radiobrowser:u1", RadioStreamHealer.StationTag(new FakeRadio("radiobrowser"), "u1")); // the tag saved libraries already have
        Assert.Null(RadioStreamHealer.StationTag(null, "curated:x"));

        var tag = RadioStreamHealer.StationTag(new FakeRadio("somafm"), "groovesalad")!;
        Assert.Equal(RadioHealStatus.Skipped, RadioStreamHealer.Classify(RadioTrack("http://a", tag), null).Status);
    }

    [Fact]
    public void Only_the_radio_browser_plugin_repairs_streams_whichever_is_active()
    {
        var prefs = new PreferencesService();
        prefs.ResetToDefaults();
        var registry = new ProviderRegistry(prefs);
        var healer = new RadioStreamHealer(null!, registry, prefs);
        registry.Register(new FakeRadio("somafm"));
        Assert.False(healer.IsProviderAvailable);

        registry.Register(new FakeRadio("radiobrowser"));
        Assert.True(healer.IsProviderAvailable);
        Assert.Equal(2, registry.GetAllActive(ProviderKind.Radio).Count()); // the station browser lists both
    }

    [Fact]
    public void Untagged_station_is_skipped()
    {
        var preview = RadioStreamHealer.Classify(RadioTrack("http://a"), null);

        Assert.Equal(RadioHealStatus.Skipped, preview.Status);
    }

    [Fact]
    public void An_unreachable_directory_does_not_make_a_station_dead()
    {
        var preview = RadioStreamHealer.Classify(RadioTrack("http://a", "radiobrowser:abc"), RadioStreamHealer.Unreachable);

        Assert.Equal(RadioHealStatus.Skipped, preview.Status);
    }

    [Fact]
    public void Missing_from_directory_is_dead()
    {
        var preview = RadioStreamHealer.Classify(
            RadioTrack("http://a", "radiobrowser:uuid-1"), null);

        Assert.Equal(RadioHealStatus.Dead, preview.Status);
    }

    [Fact]
    public void Same_url_is_healthy()
    {
        var station = new RadioStationInfo("uuid-1", "Test FM", null, null, null, "http://a", null);

        var preview = RadioStreamHealer.Classify(
            RadioTrack("http://a", "radiobrowser:uuid-1"), station);

        Assert.Equal(RadioHealStatus.Healthy, preview.Status);
        Assert.Null(preview.NewUrl);
    }

    [Fact]
    public void Changed_url_is_moved_with_new_url()
    {
        var station = new RadioStationInfo("uuid-1", "Test FM", null, null, null, "http://b", null);

        var preview = RadioStreamHealer.Classify(
            RadioTrack("http://a", "radiobrowser:uuid-1"), station);

        Assert.Equal(RadioHealStatus.Moved, preview.Status);
        Assert.Equal("http://b", preview.NewUrl);
    }

    [Fact]
    public void Empty_stream_url_is_dead()
    {
        var station = new RadioStationInfo("uuid-1", "Test FM", null, null, null, "  ", null);

        var preview = RadioStreamHealer.Classify(
            RadioTrack("http://a", "radiobrowser:uuid-1"), station);

        Assert.Equal(RadioHealStatus.Dead, preview.Status);
    }
}
