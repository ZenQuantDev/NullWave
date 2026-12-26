using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Services;
using SkiaSharp;
using Xunit;

namespace NullWave.Tests;

public class WallpaperManifestTests
{
    private static string RepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(dir, "NullWave.csproj"))) dir = Path.GetDirectoryName(dir)!;
        return dir;
    }

    [Fact]
    public void Manifest_matches_the_bundled_paintings()
    {
        var images = WallpaperManifest.Bundled.Images;
        Assert.Equal(WallpaperBuiltIns.All.Select(b => b.Id).Order(), images.Select(i => i.Id).Order());
        Assert.True(images.Count <= 10);
        long total = 0;
        foreach (var image in images)
        {
            Assert.Equal(WallpaperBuiltIns.Find(image.Id)!.AssetPath, "avares://NullWave/" + image.File);
            var path = Path.Combine(RepoRoot(), image.File);
            using var codec = SKCodec.Create(path);
            Assert.Equal((image.Width, image.Height), (codec.Info.Width, codec.Info.Height));
            total += new FileInfo(path).Length;
            Assert.All(new[] { image.Theme, image.Title, image.Author, image.Year, image.Licence }, v => Assert.NotEmpty(v));
            Assert.StartsWith("https://", image.SourceUrl);
        }
        Assert.True(total <= 5 * 1024 * 1024, $"{total} bytes");
    }
}

public class WallpaperRotationTests
{
    [Fact]
    public void Rotation_follows_gallery_order_and_skips_the_locked_exclusive()
    {
        var id = "greatwave";
        var seen = Enumerable.Range(0, 9).Select(_ => id = WallpaperRotation.NextId(id, Array.Empty<string>())).ToArray();
        Assert.Equal(new[] { "impression", "starryrhone", "temeraire", "earthrise", "kambara", "dutchwinter", "wintersky", "winterfield", "greatwave" }, seen);
        Assert.Equal("starrynight", WallpaperRotation.NextId("winterfield", new[] { "starrynight" }));
        Assert.Equal("greatwave", WallpaperRotation.NextId("starrynight", new[] { "starrynight" }));
        Assert.Equal("greatwave", WallpaperRotation.NextId("unknown", Array.Empty<string>()));
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData("5", 5)]
    [InlineData("15", 15)]
    [InlineData("60", 60)]
    [InlineData("Off", null)]
    [InlineData("Track", null)]
    [InlineData("0", null)]
    [InlineData("-5", null)]
    [InlineData(null, null)]
    public void Timer_option_parses(string? option, int? minutes)
        => Assert.Equal(minutes, (int?)WallpaperRotation.Interval(option)?.TotalMinutes);
}

public sealed class WallpaperCatalogTests : IDisposable
{
    private static readonly byte[] Payload = { 1, 2, 3, 4 };
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "nw-catalog-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private sealed class FakeHandler : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Payload), RequestMessage = request });
        }
    }

    private static WallpaperImage Entry(string file = "sea-01.jpg", string url = "https://example.test/sea-01.jpg", string? sha = null, long bytes = 0)
        => new("sea-01", file, 1, 1, "sea", "t", "a", "y", "l", "s", url, sha ?? Convert.ToHexString(SHA256.HashData(Payload)), bytes);

    [Fact]
    public async Task Verified_download_lands_in_the_cache()
    {
        using var http = new HttpClient(new FakeHandler());
        var path = await WallpaperCatalog.DownloadAsync(http, Entry(), _dir);
        Assert.Equal(Payload, File.ReadAllBytes(path));
    }

    [Fact]
    public async Task Bad_hash_and_oversize_leave_nothing_behind()
    {
        using var http = new HttpClient(new FakeHandler());
        await Assert.ThrowsAsync<InvalidDataException>(() => WallpaperCatalog.DownloadAsync(http, Entry(sha: new string('0', 64)), _dir));
        await Assert.ThrowsAsync<InvalidDataException>(() => WallpaperCatalog.DownloadAsync(http, Entry(bytes: 3), _dir));
        Assert.False(Directory.Exists(_dir));
    }

    [Theory]
    [InlineData("../evil.jpg", "https://example.test/a.jpg")]
    [InlineData("..\\evil.jpg", "https://example.test/a.jpg")]
    [InlineData("C:\\evil.jpg", "https://example.test/a.jpg")]
    [InlineData("a.exe", "https://example.test/a.jpg")]
    [InlineData("a.jpg\n", "https://example.test/a.jpg")]
    [InlineData("a.jpg", "http://example.test/a.jpg")]
    [InlineData("a.jpg", "file:///c:/a.jpg")]
    public async Task Unsafe_names_and_non_https_are_rejected_before_any_request(string file, string url)
    {
        var handler = new FakeHandler();
        using var http = new HttpClient(handler);
        await Assert.ThrowsAsync<InvalidDataException>(() => WallpaperCatalog.DownloadAsync(http, Entry(file, url), _dir));
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public void The_limit_removes_the_oldest_pictures_but_not_the_one_in_use()
    {
        Directory.CreateDirectory(_dir);
        string File100(string name, int hour)
        {
            var file = Path.Combine(_dir, name);
            File.WriteAllBytes(file, new byte[100]);
            File.SetLastWriteTimeUtc(file, new DateTime(2027, 1, 1, hour, 0, 0, DateTimeKind.Utc));
            return file;
        }
        var set = File100("a.jpg", 1);
        File100("b.jpg", 2);
        File100("c.png", 3);
        File100("d.jpg", 4);
        File100("wallpapers.json", 0); // the list is not a picture
        File100("b.jpg.nws.jpg", 2); // NullWave's own small copy goes with its picture
        WallpaperCatalog.Prune(_dir, 250, new HashSet<string> { set });
        Assert.Equal(["a.jpg", "d.jpg", "wallpapers.json"], Directory.GetFiles(_dir).Select(Path.GetFileName).Order());
        WallpaperCatalog.Prune(_dir, 0, new HashSet<string> { "", _dir.Replace('\\', '/') + "/a.jpg" }); // written another way
        Assert.Equal(["a.jpg", "wallpapers.json"], Directory.GetFiles(_dir).Select(Path.GetFileName).Order());
        WallpaperCatalog.Prune(Path.Combine(_dir, "none"), 250, new HashSet<string>());
    }

    [Fact]
    public void Placeholder_catalog_is_not_available() => Assert.False(WallpaperCatalog.IsAvailable);
}
