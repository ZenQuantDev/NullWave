using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Services.Plugins.Store;
using Xunit;

namespace NullWave.Tests;

public sealed class PluginStoreClientTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "nw-client-" + Guid.NewGuid().ToString("N"));
    private readonly (string Private, string Public) _key = StoreSignature.GenerateKeyPair();

    public PluginStoreClientTests() => Directory.CreateDirectory(_root);
    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

    private sealed class FakeHandler(Func<string, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<string> Requests { get; } = new();
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request.RequestUri!.ToString());
            return Task.FromResult(answer(request.RequestUri.ToString()));
        }
    }

    private static HttpResponseMessage Ok(byte[] body) => new(HttpStatusCode.OK) { Content = new ByteArrayContent(body) };

    private byte[] Index(long? serial) => JsonSerializer.SerializeToUtf8Bytes(serial is { } s
        ? new Dictionary<string, object> { ["formatVersion"] = 1, ["serial"] = s, ["plugins"] = Array.Empty<object>() }
        : new Dictionary<string, object> { ["formatVersion"] = 1, ["plugins"] = Array.Empty<object>() });

    private PluginStoreClient Client(FakeHandler h) =>
        new(new HttpClient(h), new PluginStore(Path.Combine(_root, "u"), Path.Combine(_root, "b"), _key.Public), Path.Combine(_root, "cache"));

    private FakeHandler Serve(byte[] json, string? sig = null)
    {
        sig ??= StoreSignature.Sign(json, _key.Private);
        return new FakeHandler(url => url.EndsWith(".sig") ? Ok(Encoding.UTF8.GetBytes(sig)) : Ok(json));
    }

    [Fact]
    public async Task Good_index_is_returned_and_saved()
    {
        var json = Index(5);
        var result = await Client(Serve(json)).FetchIndexAsync();
        Assert.False(result.FromCache);
        Assert.Equal(5, result.Index.Serial);
        Assert.True(File.Exists(Path.Combine(_root, "cache", "plugins.json")));
    }

    [Fact]
    public async Task Bad_signature_is_refused_and_nothing_is_saved()
    {
        (string Private, string Public) other = StoreSignature.GenerateKeyPair();
        var json = Index(1);
        await Assert.ThrowsAnyAsync<StoreException>(() => Client(Serve(json, StoreSignature.Sign(json, other.Private))).FetchIndexAsync());
        Assert.False(File.Exists(Path.Combine(_root, "cache", "plugins.json")));
    }

    [Fact]
    public async Task Older_serial_than_the_saved_one_is_refused()
    {
        await Client(Serve(Index(7))).FetchIndexAsync();
        await Assert.ThrowsAnyAsync<StoreException>(() => Client(Serve(Index(6))).FetchIndexAsync());
        await Assert.ThrowsAnyAsync<StoreException>(() => Client(Serve(Index(null))).FetchIndexAsync()); // a list without a serial after one with it
        Assert.Equal(7, (await Client(Serve(Index(7))).FetchIndexAsync()).Index.Serial);               // the same index again is fine
    }

    [Fact]
    public async Task Offline_uses_the_saved_copy_and_says_so_and_fails_without_one()
    {
        var down = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        await Assert.ThrowsAnyAsync<StoreException>(() => Client(down).FetchIndexAsync());
        await Client(Serve(Index(2))).FetchIndexAsync();
        var result = await Client(down).FetchIndexAsync();
        Assert.True(result.FromCache);
    }

    [Fact]
    public async Task Each_way_a_list_can_be_unusable_is_told_apart()
    {
        async Task<StoreListProblem> Problem(FakeHandler h) => (await Assert.ThrowsAsync<StoreListException>(() => Client(h).FetchIndexAsync())).Problem;
        var json = Index(3);
        Assert.Equal(StoreListProblem.Unreachable, await Problem(new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound))));
        Assert.Equal(StoreListProblem.NotSigned, await Problem(new FakeHandler(url => url.EndsWith(".sig") ? new HttpResponseMessage(HttpStatusCode.NotFound) : Ok(json))));
        Assert.Equal(StoreListProblem.BadSignature, await Problem(Serve(json, "AAAA")));
        await Client(Serve(json)).FetchIndexAsync();
        Assert.Equal(StoreListProblem.Older, await Problem(Serve(Index(2))));
    }

    [Fact]
    public async Task Oversize_index_is_refused()
    {
        var big = new byte[PluginStore.MaxIndexBytes + 1];
        await Assert.ThrowsAnyAsync<StoreException>(() => Client(new FakeHandler(_ => Ok(big))).FetchIndexAsync());
    }

    [Fact]
    public async Task Package_must_come_from_the_index_repositorys_releases()
    {
        var c = Client(new FakeHandler(_ => Ok([1, 2, 3])));
        StoreEntry E(string url) => new("x", "x", "a", "1.0.0", "d", [], url, "00", "00");
        await Assert.ThrowsAnyAsync<StoreException>(() => c.DownloadPackageAsync(E("https://evil.example/x.zip")));
        await Assert.ThrowsAnyAsync<StoreException>(() => c.DownloadPackageAsync(E("http://github.com/ZenQuantDev/NullWave-plugins/releases/download/a/b.zip")));
        Assert.Equal([1, 2, 3], await c.DownloadPackageAsync(E(PluginStoreClient.PackagePrefix + "x-1.0.0/x-1.0.0.zip")));
    }

    [Fact]
    public void Network_host_is_listed_in_privacy_and_hosts_table()
    {
        Assert.StartsWith("https://raw.githubusercontent.com/", PluginStoreClient.IndexUrl);
        Assert.Contains(NullWave.Helpers.NetworkHosts.All, h => h.Host == "raw.githubusercontent.com");
    }
}
