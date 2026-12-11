using System;
using NullWave.Plugins.Contracts;
using NullWave.ViewModels;
using Xunit;

namespace NullWave.Tests;

public class ArtistCacheTests
{
    [Fact]
    public void Only_a_complete_answer_is_kept_for_the_session()
    {
        TrackDetailViewModel.CacheInfo("cache-test-complete", new ArtistDetails("A") { Bio = "bio", ImageUrl = "https://example.test/a.jpg" });
        TrackDetailViewModel.CacheInfo("cache-test-no-photo", new ArtistDetails("B") { Bio = "bio" });
        TrackDetailViewModel.CacheInfo("cache-test-failed", null);
        TrackDetailViewModel.CacheImage("cache-test-image", "a.jpg");
        TrackDetailViewModel.CacheImage("cache-test-no-image", null);

        Assert.Equal(DateTime.MaxValue, TrackDetailViewModel.ArtistInfoCache["cache-test-complete"].Expires);
        var soon = TrackDetailViewModel.ArtistInfoCache["cache-test-no-photo"].Expires;
        Assert.InRange(soon, DateTime.UtcNow, DateTime.UtcNow.AddMinutes(11)); // asked again later, so an outage heals
        Assert.False(TrackDetailViewModel.ArtistInfoCache.ContainsKey("cache-test-failed"));
        Assert.Equal(DateTime.MaxValue, TrackDetailViewModel.ArtistImagePathCache["cache-test-image"].Expires);
        Assert.InRange(TrackDetailViewModel.ArtistImagePathCache["cache-test-no-image"].Expires, DateTime.UtcNow, DateTime.UtcNow.AddMinutes(11));
    }
}
