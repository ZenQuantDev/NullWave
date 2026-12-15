using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class M3uShareTests
{
    [Fact]
    public void A_share_file_has_no_local_paths_and_keeps_every_track()
    {
        var local = new Track { Title = "Звезда", Artist = "Кино", FilePath = Path.Combine(Path.GetTempPath(), "Secret", "Music", "zvezda.mp3"), Duration = TimeSpan.FromSeconds(200) };
        var web = new Track { Title = "Clip", Artist = "Band", FilePath = @"D:\x\clip.mp4", Url = "https://youtu.be/abc", Duration = TimeSpan.FromSeconds(90) };
        var gone = new Track { Title = "Gone", Artist = "Band" };   // no file, no link: still listed, by name
        var r = M3uWriter.Build(new[] { local, web, gone }, @"C:\out\mix.m3u8", new M3uWriteOptions(PlaylistName: "Mix", Share: true), _ => false);

        Assert.Equal((3, 0), (r.Written, r.SkippedMissing));
        Assert.DoesNotContain("Secret", r.Text);
        Assert.DoesNotContain(Path.GetTempPath(), r.Text);
        Assert.Contains("zvezda.mp3\n", r.Text);
        Assert.Contains("https://youtu.be/abc\n", r.Text);
        Assert.Contains("#EXTINF:-1,Band - Gone\nGone\n", r.Text);
    }

    [Fact]
    public void A_share_file_reads_back_with_artist_and_title()
    {
        var track = new Track { Title = "Звезда", Artist = "Кино", FilePath = @"C:\a\zvezda.mp3", Duration = TimeSpan.FromSeconds(200) };
        var text = M3uWriter.Build(new[] { track }, @"C:\out\mix.m3u8", new M3uWriteOptions(PlaylistName: "Mix", Share: true)).Text;
        var parsed = M3uParser.Parse(text, null);
        var entry = Assert.Single(parsed.Entries);
        Assert.Equal(("Кино", "Звезда", 200), (entry.Artist, entry.Title, entry.DurationSeconds));
        Assert.Equal("Mix", parsed.PlaylistName);
    }
}

public class ShareAndEnvelopeFixTests
{
    [Fact]
    public void A_title_that_starts_with_a_hash_stays_a_track_in_a_share_file()
    {
        var odd = new NullWave.Models.Track { Title = "#1 Crush", Artist = "Band" };
        var next = new NullWave.Models.Track { Title = "Next", Artist = "Band", FilePath = @"C:\m\next.mp3" };
        var text = NullWave.Services.M3uWriter.Build(new[] { odd, next }, @"C:\out\a.m3u8", new NullWave.Services.M3uWriteOptions(Share: true)).Text;
        var entries = NullWave.Services.M3uParser.Parse(text, null).Entries;
        Assert.Equal(2, entries.Count);
        Assert.Equal("#1 Crush", entries[0].Title);
        Assert.Equal("Next", entries[1].Title);
    }

    [Fact]
    public async Task A_missing_or_cancelled_analysis_gives_nothing_instead_of_throwing()
    {
        Assert.Null(await NullWave.Services.LevelEnvelope.ComputeAsync(Path.Combine(Path.GetTempPath(), "nw-no-such-file.mp3")));
        var file = Path.GetTempFileName();
        try
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            Assert.Null(await NullWave.Services.LevelEnvelope.ComputeAsync(file, cts.Token));
        }
        finally { File.Delete(file); }
    }
}