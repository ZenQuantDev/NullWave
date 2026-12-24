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
    public void A_SoundCloud_set_is_told_from_a_song(string url, bool isSet) => Assert.Equal(isSet, TrackInputViewModel.IsSoundCloudSet(url));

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
