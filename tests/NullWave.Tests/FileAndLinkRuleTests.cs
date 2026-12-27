using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.Metadata;
using NullWave.ViewModels;
using Xunit;

namespace NullWave.Tests;

public class FileAndLinkRuleTests
{
    [Theory]
    [InlineData("https://soundcloud.com/someone/sets/a-set", true)]
    [InlineData("https://soundcloud.com/someone/a-song?in=other/sets/a-set", false)] // one song, opened from a set
    [InlineData("https://example.com/someone/sets/a-set", false)]
    [InlineData("https://soundcloud.com/someone/likes", true)]
    [InlineData("https://soundcloud.com/someone/reposts", true)]
    [InlineData("https://soundcloud.com/someone/tracks/", true)]
    [InlineData("https://soundcloud.com/tracks/likes-you", false)]
    [InlineData("https://soundcloud.com/someone/albums", true)]
    [InlineData("https://soundcloud.com/someone/sets", true)]
    public void A_SoundCloud_set_is_told_from_a_song(string url, bool isSet) => Assert.Equal(isSet, TrackInputViewModel.IsSoundCloudSet(url));

    private sealed class Redirects(string to) : System.Net.Http.HttpMessageHandler
    {
        protected override System.Threading.Tasks.Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage request, System.Threading.CancellationToken ct)
        {
            var response = new System.Net.Http.HttpResponseMessage(request.RequestUri!.Host == "on.soundcloud.com" ? System.Net.HttpStatusCode.Found : System.Net.HttpStatusCode.OK) { RequestMessage = request };
            if (response.StatusCode == System.Net.HttpStatusCode.Found) response.Headers.Location = new Uri(to);
            return System.Threading.Tasks.Task.FromResult(response);
        }
    }

    [Theory]
    [InlineData("https://on.soundcloud.com/AbC1", "https://soundcloud.com/someone/sets/a-set", "https://soundcloud.com/someone/sets/a-set")]
    [InlineData("https://on.soundcloud.com/AbC1", "https://example.com/elsewhere", "https://on.soundcloud.com/AbC1")] // not SoundCloud: kept
    [InlineData("https://soundcloud.com/someone/a-song", "https://example.com/elsewhere", "https://soundcloud.com/someone/a-song")]
    public async System.Threading.Tasks.Task A_SoundCloud_short_link_is_followed_to_see_what_it_is(string link, string target, string expected)
    {
        using var http = new System.Net.Http.HttpClient(new Redirects(target));
        Assert.Equal(expected, await TrackInputViewModel.FollowShortLinkAsync(link, http));
    }

    [Fact]
    public async System.Threading.Tasks.Task The_albums_of_a_SoundCloud_page_are_read_as_their_songs()
    {
        var page = """
            {"_type":"url","url":"https://soundcloud.com/a/sets/one","webpage_url":"https://soundcloud.com/a/sets/one","playlist_title":"a (Albums)"}
            {"_type":"url","url":"https://soundcloud.com/a/a-single","webpage_url":"https://soundcloud.com/a/a-single"}
            """;
        var read = await DownloadService.ExpandSetsAsync(page, set => System.Threading.Tasks.Task.FromResult<string?>(
            "{\"url\":\"https://soundcloud.com/a/first\"}\n{\"url\":\"https://soundcloud.com/a/second\"}"));
        Assert.Equal(["first", "second", "a-single"], read.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => System.Text.Json.JsonDocument.Parse(l).RootElement.GetProperty("url").GetString()!.Split('/')[^1]));
    }

    [Fact]
    public void A_song_in_a_folder_with_a_hash_stays_in_a_saved_playlist()
    {
        var dir = Path.Combine(Path.GetTempPath(), "mix");
        var song = new Track { Title = "Smile", Artist = "Dads", FilePath = Path.Combine(dir, "#1 Dads", "Smile.mp3") };
        var text = M3uWriter.Build([song], Path.Combine(dir, "a.m3u8"), new M3uWriteOptions(RelativePaths: true), _ => true).Text;
        Assert.Single(M3uParser.Parse(text, null).Entries);
    }

    [Fact]
    public void A_long_Japanese_name_fits_into_a_Linux_file_name() =>
        Assert.InRange(Encoding.UTF8.GetByteCount(ExportService.FolderName(new string('夜', 200))), 100, 240);

    [Fact]
    public void A_web_page_is_not_a_picture()
    {
        Assert.False(ThumbnailDownloader.IsPicture(Encoding.UTF8.GetBytes("<html>" + new string('x', 5000))));
        Assert.True(ThumbnailDownloader.IsPicture(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==")));
    }

    [Fact]
    public void A_backup_holds_the_covers_a_person_chose()
    {
        var data = Directory.CreateTempSubdirectory("nw-snap-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(data, "art"));
            foreach (var name in new[] { "pl_one.jpg", "custom_two.jpg", "wallpaper-three.jpg", "yt_four.jpg" }) File.WriteAllText(Path.Combine(data, "art", name), "x");
            var zipPath = Path.Combine(data, "a.settings.zip");
            Assert.True(SettingsSnapshot.Write(data, zipPath));
            using var zip = ZipFile.OpenRead(zipPath);
            Assert.Equal(["art/custom_two.jpg", "art/pl_one.jpg", "art/wallpaper-three.jpg"], zip.Entries.Select(e => e.FullName).Order());
        }
        finally { Directory.Delete(data, true); }
    }
}
