using NullWave.Services;

namespace NullWave.Tests;

public class SiteLimiterTests
{
    [Theory]
    [InlineData("https://www.youtube.com/watch?v=a", "youtube.com")]
    [InlineData("https://music.youtube.com/watch?v=a", "youtube.com")]
    [InlineData("https://youtu.be/a", "youtube.com")]
    [InlineData("https://artist.bandcamp.com/track/x", "bandcamp.com")]
    [InlineData("https://soundcloud.com/a/b", "soundcloud.com")]
    public void One_site_has_one_key_whatever_the_subdomain(string url, string key) => Assert.Equal(key, SiteLimiter.KeyOf(url));

    [Fact]
    public async Task A_third_download_from_the_same_site_waits_but_another_site_does_not()
    {
        var limiter = new SiteLimiter { Limit = 2 };
        var a = await limiter.EnterAsync("https://youtube.com/watch?v=1", default);
        await limiter.EnterAsync("https://www.youtube.com/watch?v=2", default);

        var third = limiter.EnterAsync("https://youtu.be/3", default);
        await limiter.EnterAsync("https://soundcloud.com/x/y", default).WaitAsync(TimeSpan.FromSeconds(1));   // other site: straight in
        await Task.Delay(400);
        Assert.False(third.IsCompleted);

        limiter.Leave(a);
        await third.WaitAsync(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task Raising_the_limit_frees_downloads_that_are_already_waiting()
    {
        var limiter = new SiteLimiter { Limit = 1 };
        await limiter.EnterAsync("https://youtube.com/a", default);
        var waiting = limiter.EnterAsync("https://youtube.com/b", default);
        await Task.Delay(400);
        Assert.False(waiting.IsCompleted);

        limiter.Limit = 2;
        await waiting.WaitAsync(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task A_cancelled_wait_takes_no_place()
    {
        var limiter = new SiteLimiter { Limit = 1 };
        var held = await limiter.EnterAsync("https://youtube.com/a", default);
        using var cts = new CancellationTokenSource(200);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => limiter.EnterAsync("https://youtube.com/b", cts.Token));
        limiter.Leave(held);
        await limiter.EnterAsync("https://youtube.com/c", default).WaitAsync(TimeSpan.FromSeconds(1));
    }
}
