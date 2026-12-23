using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;
using NullWave.Plugins.Testing;
using NullWave.Services.Plugins.Store;
using NullWave.Store.SomaFm;
using NullWave.StoreSign;
using Xunit;

namespace NullWave.Tests;

/// <summary>The first store plugin, and the whole store chain with it: pack, sign, verify-index, read the index, install.</summary>
public sealed class SomaFmStorePluginTests : IDisposable
{
    private const string Sample = """
        {"channels":[
          {"id":"groovesalad","title":"Groove Salad","genre":"ambient|electronica","listeners":"1200",
           "largeimage":"https://api.somafm.com/logos/256/groovesalad256.png",
           "playlists":[{"url":"https://api.somafm.com/groovesalad130.pls","format":"aac","quality":"highest"},
                        {"url":"https://api.somafm.com/groovesalad.pls","format":"mp3","quality":"highest"}]},
          {"id":"dronezone","title":"Drone Zone","genre":"ambient","listeners":800,
           "playlists":[{"url":"https://api.somafm.com/dronezone64.pls","format":"aacp","quality":"high"},
                        {"url":"https://api.somafm.com/dronezone130.pls","format":"aac","quality":"highest"}]},
          {"id":"plain","title":"Only http","playlists":[{"url":"http://example.com/x.pls","format":"mp3","quality":"highest"}]},
          {"title":"No id","playlists":[{"url":"https://api.somafm.com/x.pls","format":"mp3","quality":"highest"}]}
        ]}
        """;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "nw-somafm-" + Guid.NewGuid().ToString("N"));
    private readonly (string Private, string Public) _key = StoreSignature.GenerateKeyPair(); // throwaway

    public SomaFmStorePluginTests() => Directory.CreateDirectory(_root);
    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

    [Fact]
    public void Parse_keeps_https_mp3_first_and_skips_unusable_channels()
    {
        var stations = SomaFmPlugin.Parse(Sample);
        Assert.Equal(["groovesalad", "dronezone"], stations.Select(s => s.Id));
        Assert.Equal("https://api.somafm.com/groovesalad.pls", stations[0].StreamUrl);
        Assert.Equal("ambient,electronica", stations[0].Genre);
        Assert.Equal(1200, stations[0].ClickCount);
        Assert.Equal("https://api.somafm.com/dronezone130.pls", stations[1].StreamUrl); // aac fallback, never aacp first
        Assert.Equal(800, stations[1].ClickCount);
        Assert.Empty(SomaFmPlugin.Parse("[1]"));
        Assert.Empty(SomaFmPlugin.Parse("""{"channels":[1,{"id":"a","title":"A","playlists":[2]}]}"""));
        Assert.Empty(SomaFmPlugin.Parse("{}"));
    }

    [Fact]
    public async Task Search_top_and_resolve_use_one_cached_request()
    {
        var handler = new CountingHandler(Sample);
        var plugin = new SomaFmPlugin();
        Assert.True(await plugin.InitializeAsync(new FakePluginHost(http: handler)));
        Assert.Equal(0, handler.Calls); // nothing fetched at start

        Assert.Equal("groovesalad", (await plugin.GetTopStationsAsync(1)).Single().Id);
        Assert.Equal("dronezone", (await plugin.SearchStationsAsync("drone")).Single().Id);
        Assert.Single(await plugin.SearchStationsAsync("ELECTRONICA"));
        Assert.Equal("https://api.somafm.com/groovesalad.pls", await plugin.ResolveStreamUrlAsync("groovesalad"));
        Assert.Null(await plugin.GetStationAsync("missing"));
        Assert.Equal(1, handler.Calls);
        Assert.Equal(SomaFmPlugin.ChannelsUrl, handler.LastUrl);
    }

    [Fact]
    public async Task No_network_gives_an_empty_list_and_a_warning_not_a_crash()
    {
        var host = new FakePluginHost(http: new CountingHandler(null));
        var plugin = new SomaFmPlugin();
        await plugin.InitializeAsync(host);
        Assert.Empty(await plugin.GetTopStationsAsync());
        Assert.Contains(host.Logs, l => l.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task Package_signs_verifies_and_installs_through_the_store()
    {
        // Pack like the maintainer will: plugin.json plus the plugin assembly, no Contracts copy.
        var dll = typeof(SomaFmPlugin).Assembly.Location;
        var manifest = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "somafm-plugin.json"));
        var package = Zip(("plugin.json", manifest), (Path.GetFileName(dll), File.ReadAllBytes(dll)));
        var hash = SHA256.HashData(package);

        var entry = new
        {
            id = "somafm", name = "SomaFM", author = "ZenQuant", version = "1.0.0",
            description = "Listener-supported, commercial-free internet radio.", kinds = new[] { "Radio" },
            downloadUrl = "https://github.com/ZenQuantDev/NullWave-plugins/releases/download/somafm-1.0.0/somafm-1.0.0.zip",
            sha256 = Convert.ToHexString(hash).ToLowerInvariant(), signature = StoreSignature.Sign(hash, _key.Private),
            apiVersion = "1.2", minHostVersion = "0.6.6", license = "MIT", allowedDomains = new[] { "somafm.com" },
        };
        var index = Path.Combine(_root, "plugins.json");
        File.WriteAllText(index, JsonSerializer.Serialize(new { formatVersion = 1, serial = 1, plugins = new[] { entry } }));
        File.WriteAllText(index + ".sig", StoreSignature.Sign(File.ReadAllBytes(index), _key.Private));

        var error = new StringWriter();
        Assert.Equal(0, StoreSignTool.Run(["verify-index", index, "--public-key", _key.Public], null, new StringWriter(), error));
        Assert.Equal("", error.ToString());

        var user = Path.Combine(_root, "plugins");
        var store = new PluginStore(user, Path.Combine(_root, "bundled"), _key.Public);
        var read = store.ReadIndex(File.ReadAllBytes(index), File.ReadAllText(index + ".sig")).Plugins.Single();
        var dest = await store.InstallAsync(read, package, m => Task.FromResult(m.Id == "somafm" && m.Permissions.Network));
        Assert.NotNull(dest);
        Assert.True(File.Exists(Path.Combine(dest!, Path.GetFileName(dll))));
        Assert.True(File.Exists(Path.Combine(dest, PluginStore.Marker)));

        // One changed byte in the package is refused.
        package[^1] ^= 1;
        await Assert.ThrowsAsync<StoreException>(() => store.InstallAsync(read, package, _ => Task.FromResult(true)));
    }

    private static byte[] Zip(params (string Name, byte[] Bytes)[] files)
    {
        var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (name, bytes) in files)
            {
                using var e = zip.CreateEntry(name).Open();
                e.Write(bytes);
            }
        return stream.ToArray();
    }

    private sealed class CountingHandler(string? body) : HttpMessageHandler
    {
        public int Calls;
        public string? LastUrl;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            LastUrl = request.RequestUri?.ToString();
            if (body == null) throw new HttpRequestException("offline");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }
}
