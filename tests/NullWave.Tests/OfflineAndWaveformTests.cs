using System;
using System.IO;
using NullWave.Helpers;
using NullWave.Plugins.Contracts;
using NullWave.Services;
using NullWave.ViewModels;
using Xunit;

namespace NullWave.Tests;

public class OfflineAndWaveformTests
{
    [Fact]
    public void The_loudest_possible_sample_does_not_throw()
    {
        var peaks = Waveform.FromPcm([0x00, 0x80, 0x00, 0x40], 2); // -32768, 16384
        Assert.Equal([1f, 0.5f], peaks);
    }

    [Fact]
    public void Saved_artist_info_and_photo_are_found_again()
    {
        var dir = Directory.CreateTempSubdirectory("nw-artist").FullName;
        try
        {
            TrackDetailViewModel.SaveArtistInfo(dir, "AC/DC", new ArtistDetails("AC/DC") { Bio = "Band." });
            Assert.Equal("Band.", TrackDetailViewModel.SavedArtistInfo(dir, "AC/DC")?.Bio);
            Assert.Null(TrackDetailViewModel.SavedArtistInfo(dir, "Nobody"));

            File.WriteAllBytes(Path.Combine(dir, "artist_A_0123ABCD.jpg"), [1]);
            File.WriteAllBytes(Path.Combine(dir, "artist_A_B_0123ABCD.jpg"), [1]); // another artist
            Assert.EndsWith("artist_A_0123ABCD.jpg", TrackDetailViewModel.SavedArtistPhoto(dir, "A"));
            Assert.Null(TrackDetailViewModel.SavedArtistPhoto(dir, "B"));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void A_reset_circuit_takes_requests_again()
    {
        var breaker = new CircuitBreaker("offline-test", failureThreshold: 1);
        _ = breaker.ExecuteAsync<int>(() => throw new System.Net.Http.HttpRequestException("No such host")).Result;
        Assert.Equal(CircuitState.Open, breaker.State);
        breaker.Reset();
        Assert.Equal(CircuitState.Closed, breaker.State);
    }
}
