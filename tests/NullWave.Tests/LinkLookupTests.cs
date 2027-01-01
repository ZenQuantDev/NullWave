using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NullWave.Services.Metadata;
using Xunit;

namespace NullWave.Tests;

/// <summary>Asking yt-dlp about a link takes seconds and a whole processor core, so it is asked once and the quick way.</summary>
[Collection("Database")]
public sealed class LinkLookupTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("nw-lookup-").FullName;

    public LinkLookupTests()
    {
        var tests = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Parent!.Parent!.Parent!.FullName;
        Environment.SetEnvironmentVariable("NULLWAVE_TOOL_YT_DLP", Path.Combine(tests, "FakeYtDlp", "bin", "Debug", "net10.0", OperatingSystem.IsWindows() ? "FakeYtDlp.exe" : "FakeYtDlp"));
        Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", "lookup");
        Environment.SetEnvironmentVariable("FAKE_YTDLP_OUTDIR", _dir);
    }

    public void Dispose()
    {
        foreach (var name in new[] { "NULLWAVE_TOOL_YT_DLP", "FAKE_YTDLP_MODE", "FAKE_YTDLP_OUTDIR" }) Environment.SetEnvironmentVariable(name, null);
        Directory.Delete(_dir, true);
    }

    private string Asked => string.Join(",", File.ReadAllLines(Path.Combine(_dir, "asked.log")).Select(l => l.Split(' ')[0]));

    [Fact]
    public async Task A_link_looked_up_twice_is_asked_once()
    {
        var first = await new YtDlpMetadataFetcher("YouTube").FetchAsync("https://www.youtube.com/watch?v=ONCE");
        var again = await new YtDlpMetadataFetcher("YouTube").FetchAsync("https://www.youtube.com/watch?v=ONCE");
        Assert.Equal(("A Song", "An Artist", TimeSpan.FromSeconds(213)), (first.Title, first.Artist, first.Duration));
        Assert.Equal(first, again);
        Assert.Equal("quick", Asked);
    }

    [Fact]
    public async Task A_video_the_quick_way_cannot_read_is_asked_the_full_way()
    {
        var found = await new YtDlpMetadataFetcher("YouTube").FetchAsync("https://www.youtube.com/watch?v=FAST");
        Assert.Equal("A Song", found.Title);
        Assert.Equal("quick,full", Asked);
    }

    [Fact]
    public async Task A_failed_lookup_is_tried_again_the_next_time()
    {
        for (var i = 0; i < 2; i++) Assert.Equal("", (await new YtDlpMetadataFetcher("YouTube").FetchAsync("https://www.youtube.com/watch?v=GONE")).Title);
        Assert.Equal("quick,full,quick,full", Asked);
    }

    [Theory]
    [InlineData("NOCOVER")] // the cover could not be downloaded
    [InlineData("NOLENGTH")] // a stream that is still live
    public async Task An_answer_with_a_part_missing_is_not_kept(string id)
    {
        for (var i = 0; i < 2; i++) Assert.Equal("A Song", (await new YtDlpMetadataFetcher("YouTube").FetchAsync("https://www.youtube.com/watch?v=" + id)).Title);
        Assert.Equal("quick,quick", Asked);
    }

    [Fact]
    public async Task Other_sites_are_asked_the_usual_way()
    {
        await new YtDlpMetadataFetcher("SoundCloud").FetchAsync("https://soundcloud.com/lookup/usual");
        Assert.Equal("full", Asked);
    }
}
