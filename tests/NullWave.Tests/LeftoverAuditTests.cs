using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using NullWave.Services.SmartSorting;
using Xunit;

namespace NullWave.Tests;

public sealed class LeftoverAuditTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("nw-left-").FullName;
    public void Dispose() { try { Directory.Delete(_root, recursive: true); } catch (IOException) { } }

    [Theory]
    [InlineData(0, "0:00")]
    [InlineData(225, "3:45")]
    [InlineData(4500, "1:15:00")]
    [InlineData(90061, "25:01:01")]
    public void Track_length_shows_the_hours(int seconds, string expected) =>
        Assert.Equal(expected, new Track { Duration = TimeSpan.FromSeconds(seconds) }.DisplayDuration);

    [Fact]
    public void Without_a_recycle_bin_a_song_goes_to_a_hidden_folder_that_scans_skip()
    {
        var song = Path.Combine(_root, "a.mp3");
        File.WriteAllText(song, "x");

        Assert.True(RecycleBin.FallbackRecycle(song));

        Assert.False(File.Exists(song));
        var kept = Assert.Single(Directory.GetFiles(Path.Combine(_root, RecycleBin.FallbackFolder)));
        Assert.Empty(Directory.EnumerateFiles(_root, "*", new EnumerationOptions { RecurseSubdirectories = true }));

        Assert.True(RecycleBin.FallbackRecycle(kept)); // a second wipe leaves it where it is
        Assert.True(File.Exists(kept));
    }

    [Fact]
    public void Null_entries_and_repeated_tags_in_an_AI_answer_are_dropped()
    {
        var a = Guid.NewGuid();
        var results = new ExternalAITagService().ParseImportedJson(
            $$"""[null, {"Id":"{{a}}","Tags":["zzunknown1","zzunknown2",null]}, {"Id":"{{Guid.NewGuid()}}","Tags":null}]""");

        Assert.Equal(2, results.Count);
        Assert.Equal(["Alternative"], results[0].Tags);
        Assert.Empty(results[1].Tags);
    }

    [Fact]
    public async Task Weather_of_another_place_is_not_reused()
    {
        var provider = new CountingWeather();
        var service = new WeatherService(() => provider, Path.Combine(_root, "weather.json"));

        await service.GetWeatherAsync(41.7, 44.8);
        await service.GetWeatherAsync(41.7, 44.8);
        Assert.Equal(1, provider.Calls);

        await service.GetWeatherAsync(52.5, 13.4);
        Assert.Equal(2, provider.Calls);
    }

    private sealed class CountingWeather : IWeatherProvider
    {
        public int Calls;
        public string Id => "test-weather";
        public string Name => "Test";
        public string Description => "";
        public PluginState State { get; set; } = PluginState.Available;
        public bool IsEnabled { get; set; } = true;
        public ProviderDescriptor Descriptor { get; } = new("test-weather", ProviderKind.Weather, "Test");
        public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default) => Task.FromResult(true);
        public Task ShutdownAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task<WeatherReport?> GetCurrentWeatherAsync(double latitude, double longitude, CancellationToken ct = default)
        {
            Calls++;
            return Task.FromResult<WeatherReport?>(new WeatherReport("Clear", 20, ""));
        }
    }
}
