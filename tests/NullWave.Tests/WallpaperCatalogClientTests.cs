using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Services;
using NullWave.Services.Plugins.Store;
using NullWave.ViewModels.Settings;
using Xunit;

namespace NullWave.Tests;

/// <summary>A server with a signed list of wallpapers, in memory.</summary>
internal sealed class WallpaperServer : HttpMessageHandler
{
    public const string ListUrl = "https://example.test/w/wallpapers.json";
    public (string Private, string Public) Key { get; } = StoreSignature.GenerateKeyPair();
    public Dictionary<string, byte[]> Files { get; } = [];
    public List<string> Asked { get; } = [];
    public bool Offline { get; set; }
    public TaskCompletionSource? Hold { get; set; }
    public string HoldFile { get; init; } = "/a.jpg";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        var url = request.RequestUri!.ToString();
        lock (Asked) Asked.Add(url[(url.LastIndexOf('/') + 1)..]);
        if (Offline) throw new HttpRequestException("offline");
        if (Hold != null && url.EndsWith(HoldFile, StringComparison.Ordinal)) await Hold.Task.WaitAsync(token);
        return Files.TryGetValue(url, out var body) ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body), RequestMessage = request } : new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    public static byte[] Picture(string name, int length = 100) => Encoding.UTF8.GetBytes(name.PadRight(length, '.'));

    public Dictionary<string, object?> Entry(string id, string theme = "dark", int length = 100)
    {
        Files[$"https://example.test/w/{id}.jpg"] = Picture(id, length);
        Files[$"https://example.test/w/{id}-small.jpg"] = Picture(id + " small");
        return new()
        {
            ["id"] = id, ["file"] = id + ".jpg", ["width"] = 1, ["height"] = 1, ["theme"] = theme, ["title"] = "Title " + id, ["author"] = "Painter", ["year"] = "1900", ["licence"] = "CC0",
            ["sourceUrl"] = "https://museum.example/" + id, ["url"] = $"https://example.test/w/{id}.jpg", ["sha256"] = Hash(Picture(id, length)), ["bytes"] = length,
            ["previewFile"] = id + "-small.jpg", ["previewSha256"] = Hash(Picture(id + " small")),
        };
    }

    public static string Hash(byte[] data) => Convert.ToHexString(SHA256.HashData(data));

    public void Publish(long serial, params Dictionary<string, object?>[] images) => Publish(JsonSerializer.SerializeToUtf8Bytes(new { schema = 1, kind = "wallpapers", serial, images }));

    public void Publish(byte[] list)
    {
        Files[ListUrl] = list;
        Files[ListUrl + ".sig"] = Encoding.UTF8.GetBytes(StoreSignature.Sign(list, Key.Private));
    }
}

public sealed class WallpaperCatalogClientTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "nw-wallclient-" + Guid.NewGuid().ToString("N"));
    private readonly WallpaperServer _server = new();
    private readonly WallpaperCatalogClient _client;

    public WallpaperCatalogClientTests() => _client = new(new HttpClient(_server), _dir, WallpaperServer.ListUrl, _server.Key.Public);
    public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

    private async Task<string[]> Ids() => (await _client.LoadAsync(default))?.Images.Select(i => i.Id).ToArray()!;

    [Fact]
    public async Task A_signed_list_is_read_and_kept()
    {
        Assert.Null(_client.Saved());
        _server.Publish(5, _server.Entry("a"), _server.Entry("b"));
        Assert.Equal(["a", "b"], await Ids());
        _server.Offline = true;
        Assert.Equal(["a", "b"], await Ids());
        Assert.Equal(5, _client.Saved()!.Serial);
    }

    [Fact]
    public async Task A_changed_list_is_refused()
    {
        _server.Publish(5, _server.Entry("a"));
        _server.Files[WallpaperServer.ListUrl][^3] ^= 1;
        Assert.Null(await Ids());
        _server.Publish(5, _server.Entry("a"));
        await Ids();
        var signature = _server.Files[WallpaperServer.ListUrl + ".sig"];
        _server.Publish(6, _server.Entry("evil"));
        _server.Files[WallpaperServer.ListUrl + ".sig"] = signature;
        Assert.Equal(["a"], await Ids());
    }

    [Fact]
    public async Task A_kept_list_that_was_changed_on_disk_is_not_used()
    {
        _server.Publish(5, _server.Entry("a"));
        await Ids();
        File.WriteAllText(Path.Combine(_dir, "wallpapers.json"), "{}");
        Assert.Null(_client.Saved());
    }

    [Fact]
    public async Task An_older_list_is_refused()
    {
        _server.Publish(6, _server.Entry("a"));
        await Ids();
        _server.Publish(5, _server.Entry("old"));
        Assert.Equal(["a"], await Ids());
        _server.Publish(7, _server.Entry("new"));
        Assert.Equal(["new"], await Ids());
    }

    [Fact]
    public async Task Too_long_answers_are_refused()
    {
        var big = _server.Entry("a");
        big["title"] = new string('x', WallpaperCatalogClient.MaxListBytes);
        _server.Publish(5, big);
        Assert.Null(await Ids());
        _server.Publish(5, _server.Entry("a"));
        _server.Files[WallpaperServer.ListUrl + ".sig"] = [.. _server.Files[WallpaperServer.ListUrl + ".sig"], .. new byte[WallpaperCatalogClient.MaxSignatureBytes].Select(_ => (byte)' ')];
        Assert.Null(await Ids());
    }

    [Fact]
    public async Task The_signed_plugin_list_is_not_a_list_of_wallpapers()
    {
        _server.Publish(JsonSerializer.SerializeToUtf8Bytes(new { formatVersion = 1, serial = 9, plugins = Array.Empty<object>() }));
        Assert.Null(await Ids());
        _server.Publish(JsonSerializer.SerializeToUtf8Bytes(new { schema = 1, serial = 9, images = new[] { _server.Entry("a") } })); // no kind
        Assert.Null(await Ids());
        _server.Publish(1, _server.Entry("a"));
        var store = new PluginStore(Path.Combine(_dir, "u"), Path.Combine(_dir, "b"), _server.Key.Public);
        Assert.ThrowsAny<StoreException>(() => store.ReadIndex(_server.Files[WallpaperServer.ListUrl], Encoding.UTF8.GetString(_server.Files[WallpaperServer.ListUrl + ".sig"])));
    }

    [Fact]
    public async Task Entries_that_are_not_https_or_have_no_hash_are_left_out()
    {
        Dictionary<string, object?> With(string id, string key, object? value) { var e = _server.Entry(id); e[key] = value; return e; }
        _server.Publish(1, _server.Entry("good"), With("a", "url", "http://example.test/w/a.jpg"), With("b", "sha256", null), With("c", "file", "../c.jpg"), With("d", "previewFile", "..\\d.jpg"),
            With("e", "previewSha256", ""), With("f", "sourceUrl", "file:///c:/x"), With("g", "title", null), With("h", "author", " "), With("i", "file", "good.jpg"));
        Assert.Equal(["good"], await Ids());
    }

    [Fact]
    public async Task A_preview_is_loaded_once_and_checked()
    {
        _server.Publish(1, _server.Entry("a"), _server.Entry("b"));
        var images = (await _client.LoadAsync(default))!.Images;
        var file = await _client.PreviewAsync(images[0], default);
        Assert.Equal(WallpaperServer.Picture("a small"), File.ReadAllBytes(file!));
        Assert.Equal(file, await _client.PreviewAsync(images[0], default));
        Assert.Single(_server.Asked, "a-small.jpg");
        _server.Files["https://example.test/w/b-small.jpg"] = [1];
        Assert.Null(await _client.PreviewAsync(images[1], default));
    }

    [Fact]
    public async Task A_picture_is_loaded_again_only_when_its_file_is_another_one()
    {
        _server.Publish(1, _server.Entry("a"));
        var image = (await _client.LoadAsync(default))!.Images[0];
        var file = await _client.GetAsync(image, default);
        Assert.Equal(_client.FileOf(image), file);
        await _client.GetAsync(image, default);
        Assert.Single(_server.Asked, "a.jpg");
        File.WriteAllText(file, "something else");
        await _client.GetAsync(image, default);
        Assert.Equal(WallpaperServer.Picture("a"), File.ReadAllBytes(file));
    }
}

public sealed class WallpaperStoreViewModelTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "nw-wallvm-" + Guid.NewGuid().ToString("N"));
    private readonly WallpaperServer _server = new();
    private readonly WallpaperStoreViewModel _vm;
    private readonly List<string> _used = [], _told = [];

    public WallpaperStoreViewModelTests()
    {
        _server.Publish(1, _server.Entry("a"), _server.Entry("b", "bright"), _server.Entry("c", "oled"));
        _vm = new WallpaperStoreViewModel(new(new HttpClient(_server), _dir, WallpaperServer.ListUrl, _server.Key.Public), _used.Add, () => _used.TakeLast(1).ToHashSet(), (text, _) => _told.Add(text), maxBytes: 250);
    }

    public void Dispose() { _vm.Close(); if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }
    private static string L(string key) => LocalizationService.Instance[key];
    private WallpaperStoreRow Row(string id) => _vm.Rows.Single(r => r.Image.Id == id);

    [Fact]
    public async Task Leaving_while_the_small_pictures_load_lets_the_user_load_the_list_again()
    {
        var server = new WallpaperServer { HoldFile = "/a-small.jpg", Hold = new() };
        server.Publish(1, server.Entry("a"), server.Entry("b"));
        var vm = new WallpaperStoreViewModel(new(new HttpClient(server), _dir, WallpaperServer.ListUrl, server.Key.Public), _ => { }, () => new HashSet<string>(), (_, _) => { });
        var loading = vm.ShowCommand.ExecuteAsync(null);
        for (var i = 0; i < 500 && !vm.IsOpen; i++) await Task.Delay(10);
        Assert.True(vm.IsOpen);

        vm.Close();
        await loading;
        Assert.False(vm.IsOpen); // the button is there again

        server.Hold = null;
        await vm.ShowCommand.ExecuteAsync(null);
        Assert.All(vm.Rows, r => Assert.NotNull(r.Preview));
        vm.Close();
        Assert.True(vm.IsOpen); // a finished list stays
    }

    [Fact]
    public async Task Nothing_is_asked_before_the_user_wants_the_list()
    {
        Assert.False(_vm.IsOpen);
        Assert.Null(_vm.Of(Path.Combine(_dir, "a.jpg")));
        Assert.Empty(_server.Asked);
        await _vm.ShowCommand.ExecuteAsync(null);
        Assert.True(_vm.IsOpen);
        Assert.Equal(3, _vm.Rows.Count);
        Assert.All(_vm.Rows, r => Assert.NotNull(r.Preview));
        Assert.All(_vm.Rows, r => Assert.False(r.IsDownloaded));
    }

    [Fact]
    public async Task The_filter_shows_one_kind()
    {
        await _vm.ShowCommand.ExecuteAsync(null);
        _vm.SetFilterCommand.Execute("bright");
        Assert.Equal(["b"], _vm.Rows.Select(r => r.Image.Id));
        _vm.SetFilterCommand.Execute("dark");
        Assert.Equal(["a", "c"], _vm.Rows.Select(r => r.Image.Id)); // black pictures are dark ones too
        _vm.SetFilterCommand.Execute("oled");
        Assert.Equal(["c"], _vm.Rows.Select(r => r.Image.Id));
        _vm.SetFilterCommand.Execute("All");
        Assert.Equal(3, _vm.Rows.Count);
    }

    [Fact]
    public async Task A_picture_is_downloaded_set_and_named()
    {
        await _vm.ShowCommand.ExecuteAsync(null);
        await _vm.GetCommand.ExecuteAsync(Row("a"));
        var file = Path.Combine(_dir, "a.jpg");
        Assert.Equal([file], _used);
        Assert.True(Row("a").IsDownloaded);
        Assert.False(Row("a").IsBusy);
        Assert.Equal("Title a", _vm.Of(file)!.Title);
        Assert.Null(_vm.Of("C:/elsewhere/a.jpg"));
    }

    [Fact]
    public async Task Over_the_limit_the_one_that_was_set_longest_ago_goes()
    {
        await _vm.ShowCommand.ExecuteAsync(null);
        foreach (var id in new[] { "a", "b" }) await _vm.GetCommand.ExecuteAsync(Row(id));
        File.SetLastWriteTimeUtc(Path.Combine(_dir, "a.jpg"), new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        File.SetLastWriteTimeUtc(Path.Combine(_dir, "b.jpg"), new DateTime(2020, 1, 2, 0, 0, 0, DateTimeKind.Utc));
        await _vm.GetCommand.ExecuteAsync(Row("a")); // set again: now the newest
        await _vm.GetCommand.ExecuteAsync(Row("c"));
        Assert.Equal((true, false, true), (Row("a").IsDownloaded, Row("b").IsDownloaded, Row("c").IsDownloaded));
    }

    [Fact]
    public async Task The_wallpaper_in_use_cannot_be_removed()
    {
        await _vm.ShowCommand.ExecuteAsync(null);
        await _vm.GetCommand.ExecuteAsync(Row("a"));
        _vm.RemoveCommand.Execute(Row("a"));
        Assert.Equal([L("Wallpaper_InUse")], _told);
        await _vm.GetCommand.ExecuteAsync(Row("b"));
        File.WriteAllText(Path.Combine(_dir, "a.jpg.nws.jpg"), "small copy");
        _vm.RemoveCommand.Execute(Row("a"));
        Assert.False(File.Exists(Path.Combine(_dir, "a.jpg.nws.jpg")));
        Assert.False(Row("a").IsDownloaded);
        Assert.False(File.Exists(Path.Combine(_dir, "a.jpg")));
    }

    [Fact]
    public async Task Without_a_network_one_line_says_so()
    {
        _server.Offline = true;
        await _vm.ShowCommand.ExecuteAsync(null);
        Assert.Equal(L("Wallpaper_Offline"), _vm.Status);
        Assert.False(_vm.IsOpen);
        _server.Offline = false;
        await _vm.ShowCommand.ExecuteAsync(null);
        Assert.Null(_vm.Status);
        _server.Offline = true;
        await _vm.GetCommand.ExecuteAsync(Row("a"));
        Assert.Equal([L("Wallpaper_Failed")], _told);
        Assert.False(Row("a").IsBusy);
        Assert.Empty(_used);
    }

    [Fact]
    public async Task Leaving_the_page_stops_a_download_without_a_half_file()
    {
        await _vm.ShowCommand.ExecuteAsync(null);
        _server.Hold = new TaskCompletionSource();
        var download = _vm.GetCommand.ExecuteAsync(Row("a"));
        Assert.True(Row("a").IsBusy);
        _vm.Close();
        await download;
        Assert.Empty(_used);
        Assert.Empty(_told);
        Assert.False(Row("a").IsBusy);
        Assert.DoesNotContain(Directory.GetFiles(_dir), f => f.Contains("a.jpg", StringComparison.Ordinal));
        _server.Hold = null;
        await _vm.GetCommand.ExecuteAsync(Row("a")); // back again
        Assert.Single(_used);
    }
}
