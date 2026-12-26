using System;
using System.IO;
using NullWave.Plugins.Contracts;
using NullWave.ViewModels;
using Xunit;

namespace NullWave.Tests;

public class ArtistCacheTests
{
    private const string Url = "https://example.test/a.jpg";

    [Fact]
    public void The_credit_is_saved_with_the_artist()
    {
        var dir = Path.Combine(Path.GetTempPath(), "nw-credit-" + Guid.NewGuid().ToString("N"));
        try
        {
            TrackDetailViewModel.KeepArtistInfo(dir, "credit-test", new ArtistDetails("A") { Bio = "bio", ImageUrl = Url, ImageCredit = "Jane, CC0", ImagePage = "https://example.test/p" });
            var photo = TrackDetailViewModel.PhotoFile(dir, "credit-test", Url);

            var offline = TrackDetailViewModel.KeepArtistInfo(dir, "credit-test", null);
            Assert.Equal(("Jane, CC0", "https://example.test/p"), TrackDetailViewModel.CreditOf(offline, photo));

            // A later answer without a photo (Wikipedia was down) keeps the photo and its credit.
            var later = TrackDetailViewModel.KeepArtistInfo(dir, "credit-test", new ArtistDetails("A") { Bio = "short" });
            Assert.Equal("short", later?.Bio);
            Assert.Equal(("Jane, CC0", "https://example.test/p"), TrackDetailViewModel.CreditOf(TrackDetailViewModel.SavedArtistInfo(dir, "credit-test"), photo));

            // Another picture never gets this credit.
            Assert.Equal((null, null), TrackDetailViewModel.CreditOf(later, TrackDetailViewModel.PhotoFile(dir, "credit-test", "https://example.test/b.jpg")));
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void Similar_artists_survive_an_answer_without_them() // MusicBrainz is often busy, Wikipedia is not
    {
        var dir = Path.Combine(Path.GetTempPath(), "nw-similar-" + Guid.NewGuid().ToString("N"));
        try
        {
            TrackDetailViewModel.KeepArtistInfo(dir, "similar-test", new ArtistDetails("A") { Bio = "bio", ImageUrl = Url, SimilarArtists = ["B", "C"] });
            Assert.Equal(["B", "C"], TrackDetailViewModel.KeepArtistInfo(dir, "similar-test", new ArtistDetails("A") { Bio = "bio 2", ImageUrl = Url })!.SimilarArtists);
            Assert.Equal(["B", "C"], TrackDetailViewModel.SavedArtistInfo(dir, "similar-test")!.SimilarArtists);
            Assert.InRange(TrackDetailViewModel.ArtistInfoCache["similar-test"].Expires, DateTime.UtcNow, DateTime.UtcNow.AddMinutes(11)); // and asked again later
            Assert.Equal(["D"], TrackDetailViewModel.KeepArtistInfo(dir, "similar-test", new ArtistDetails("A") { Bio = "bio", SimilarArtists = ["D"] })!.SimilarArtists);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void Only_a_complete_answer_is_kept_for_the_session()
    {
        TrackDetailViewModel.CacheInfo("cache-test-complete", new ArtistDetails("A") { Bio = "bio", ImageUrl = "https://example.test/a.jpg", SimilarArtists = ["B"] });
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
