using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using NullWave.Services.Plugins.Store;
using NullWave.Store.LautFm;
using NullWave.Store.SomaFm;
using NullWave.StoreSign;
using Xunit;

namespace NullWave.Tests;

/// <summary>
/// The store with more than one real plugin, the way the maintainer will run it: two plugins in one signed list,
/// an update, and packages the app must refuse. Throwaway keys only.
/// </summary>
public sealed class StoreChainTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "nw-chain-" + Guid.NewGuid().ToString("N"));
    private readonly (string Private, string Public) _key = StoreSignature.GenerateKeyPair();

    public StoreChainTests() => Directory.CreateDirectory(_root);
    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

    private string User => Path.Combine(_root, "plugins");
    private PluginStore Store => new(User, Path.Combine(_root, "bundled"), _key.Public);

    /// <summary>A package from a real store plugin, with the manifest optionally changed.</summary>
    private static byte[] Package(Type plugin, string manifestFile, Action<JsonObject>? edit = null)
    {
        var manifest = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, manifestFile)))!.AsObject();
        edit?.Invoke(manifest);
        var dll = plugin.Assembly.Location;
        var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            using (var e = zip.CreateEntry("plugin.json").Open()) e.Write(Encoding.UTF8.GetBytes(manifest.ToJsonString()));
            using (var e = zip.CreateEntry(Path.GetFileName(dll)).Open()) e.Write(File.ReadAllBytes(dll));
        }
        return stream.ToArray();
    }

    private Dictionary<string, object> Entry(byte[] package, string id, string version)
    {
        var hash = SHA256.HashData(package);
        return new()
        {
            ["id"] = id, ["name"] = id, ["author"] = "ZenQuant", ["version"] = version, ["description"] = "d",
            ["kinds"] = new[] { "Radio" },
            ["downloadUrl"] = $"https://github.com/ZenQuantDev/NullWave-plugins/releases/download/{id}-{version}/{id}-{version}.zip",
            ["sha256"] = Convert.ToHexString(hash).ToLowerInvariant(), ["signature"] = StoreSignature.Sign(hash, _key.Private),
            ["apiVersion"] = "1.2", ["minHostVersion"] = "0.6.6", ["license"] = "MIT",
            ["allowedDomains"] = StoreVerify.PackageDomains(package),
        };
    }

    private (string Path, StoreIndex Index) SignedIndex(params Dictionary<string, object>[] entries)
    {
        var path = Path.Combine(_root, "plugins.json");
        File.WriteAllText(path, JsonSerializer.Serialize(new { formatVersion = 1, serial = 1, plugins = entries }));
        File.WriteAllText(path + ".sig", StoreSignature.Sign(File.ReadAllBytes(path), _key.Private));
        var err = new StringWriter();
        Assert.True(StoreSignTool.Run(["verify-index", path, "--public-key", _key.Public], null, new StringWriter(), err) == 0, err.ToString());
        return (path, Store.ReadIndex(File.ReadAllBytes(path), File.ReadAllText(path + ".sig")));
    }

    private static Task<bool> Yes(NullWave.Plugins.Contracts.PluginManifest _) => Task.FromResult(true);

    [Fact]
    public async Task Two_plugins_install_from_one_signed_list_and_an_update_replaces_the_old_version()
    {
        var soma = Package(typeof(SomaFmPlugin), "somafm-plugin.json");
        var laut = Package(typeof(LautFmPlugin), "lautfm-plugin.json");
        var soma101 = Package(typeof(SomaFmPlugin), "somafm-plugin.json", m => m["version"] = "1.0.1");
        var (_, index) = SignedIndex(Entry(soma, "somafm", "1.0.0"), Entry(laut, "lautfm", "1.0.0"), Entry(soma101, "somafm", "1.0.1"));
        Assert.Equal(3, index.Plugins.Count);

        Assert.NotNull(await Store.InstallAsync(index.Plugins[0], soma, Yes));
        Assert.NotNull(await Store.InstallAsync(index.Plugins[1], laut, Yes));
        var updated = await Store.InstallAsync(index.Plugins[2], soma101, Yes);
        Assert.NotNull(updated);
        Assert.Contains("1.0.1", File.ReadAllText(Path.Combine(updated!, "plugin.json")));

        // Going back to 1.0.0 is refused, and so is a package swapped between two entries.
        Assert.Contains("newer", (await Assert.ThrowsAsync<StoreException>(() => Store.InstallAsync(index.Plugins[0], soma, Yes))).Message);
        await Assert.ThrowsAsync<StoreException>(() => Store.InstallAsync(index.Plugins[1], soma, Yes));
    }

    public static TheoryData<string, string> Refused => new()
    {
        { "accessApiKeys", "network" },
        { "executeProcesses", "network" },
        { "kind", "radio" },
        { "id", "match" },
    };

    [Theory]
    [MemberData(nameof(Refused))]
    public async Task Packages_asking_for_more_than_the_store_allows_are_refused(string change, string expected)
    {
        var package = Package(typeof(SomaFmPlugin), "somafm-plugin.json", m =>
        {
            switch (change)
            {
                case "kind": m["kinds"] = new JsonArray("Lyrics"); break;
                case "id": m["id"] = "someone-else"; break;
                default: m["permissions"]![change] = true; break;
            }
        });
        var (_, index) = SignedIndex(Entry(package, "somafm", "1.0.0"));
        var message = (await Assert.ThrowsAsync<StoreException>(() => Store.InstallAsync(index.Plugins[0], package, Yes))).Message;
        Assert.Contains(expected, message, StringComparison.OrdinalIgnoreCase);
        Assert.False(Directory.Exists(Path.Combine(User, "somafm")));
    }
}
