using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using NullWave.Services.Plugins;
using NullWave.Services.Plugins.Store;
using NullWave.StoreSign;

namespace NullWave.Tests;

public class PluginStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"nw-store-test-{Guid.NewGuid():N}");
    private readonly (string Private, string Public) _key = StoreSignature.GenerateKeyPair(); // throwaway
    private string User => Path.Combine(_root, "plugins");
    private string Bundled => Path.Combine(_root, "bundled");
    private PluginStore Store => new(User, Bundled, _key.Public);
    private static Task<bool> Yes(PluginManifest _) => Task.FromResult(true);

    public PluginStoreTests()
    {
        Directory.CreateDirectory(User);
        Directory.CreateDirectory(Bundled);
    }

    public void Dispose()
    {
        // A killed child may hold its DLL for a moment.
        for (var attempt = 0; ; attempt++)
        {
            try { Directory.Delete(_root, recursive: true); return; }
            catch (Exception ex) when (attempt < 20 && ex is IOException or UnauthorizedAccessException) { System.Threading.Thread.Sleep(100); }
        }
    }

    private static string Manifest(string id = "testradio", string version = "1.0.0", string kind = "Radio",
        string extra = "", string permissions = "\"network\": true, \"allowedDomains\": [\"example.com\"]") =>
        $$"""
        { "id": "{{id}}", "name": "Test Radio", "version": "{{version}}", "author": "t", "description": "d",
          "kinds": ["{{kind}}"], "entryPoint": "TestRadioPlugin.TestRadio, TestRadioPlugin",
          "permissions": { {{permissions}} } {{extra}} }
        """;

    private static byte[] Zip(params (string Name, byte[] Bytes)[] files)
    {
        var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (name, bytes) in files)
            {
                using var entry = zip.CreateEntry(name).Open();
                entry.Write(bytes);
            }
        return stream.ToArray();
    }

    private static byte[] Package(string manifest) => Zip(("plugin.json", Encoding.UTF8.GetBytes(manifest)));

    private StoreEntry Entry(byte[] package, string id = "testradio", string version = "1.0.0")
    {
        var hash = SHA256.HashData(package);
        return new StoreEntry(id, "Test Radio", "t", version, "d", [ProviderKind.Radio], "https://example.com/p.zip",
            Convert.ToHexString(hash), StoreSignature.Sign(hash, _key.Private)) { AllowedDomains = ["example.com"] };
    }

    private async Task<string> Refused(StoreEntry entry, byte[] package) =>
        (await Assert.ThrowsAsync<StoreException>(() => Store.InstallAsync(entry, package, Yes))).Message;

    [Fact]
    public async Task A_missing_key_refuses_everything()
    {
        Assert.True(StoreSignature.IsPublicKey(StoreSignature.PublicKey));
        var store = new PluginStore(User, Bundled, "not-a-key");
        var json = "{\"formatVersion\":1,\"plugins\":[]}"u8.ToArray();
        var index = Assert.ThrowsAny<StoreException>(() => store.ReadIndex(json, StoreSignature.Sign(json, _key.Private)));
        Assert.Equal(PluginStore.NotConfigured, index.Message);
        var package = Package(Manifest());
        var install = await Assert.ThrowsAsync<StoreException>(() => store.InstallAsync(Entry(package), package, Yes));
        Assert.Equal(PluginStore.NotConfigured, install.Message);
    }

    [Fact]
    public void Index_signature_verifies_and_rejects_tampering_and_wrong_keys()
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(new StoreIndex(1, [Entry(Package(Manifest()))]), PluginDiscovery.ManifestJsonOptions);
        var signature = StoreSignature.Sign(json, _key.Private);
        Assert.Equal("testradio", Assert.Single(Store.ReadIndex(json, signature).Plugins).Id);

        var tampered = (byte[])json.Clone();
        tampered[^2] ^= 1;
        Assert.ThrowsAny<StoreException>(() => Store.ReadIndex(tampered, signature));
        Assert.ThrowsAny<StoreException>(() => Store.ReadIndex(json, StoreSignature.Sign(json, StoreSignature.GenerateKeyPair().PrivateKey)));
        Assert.ThrowsAny<StoreException>(() => Store.ReadIndex(json, "not base64"));
    }

    [Fact]
    public void An_index_entry_with_an_unknown_kind_is_skipped_and_the_rest_are_kept()
    {
        var good = JsonSerializer.Serialize(Entry(Package(Manifest())), PluginDiscovery.ManifestJsonOptions);
        var newer = good.Replace("\"testradio\"", "\"newer\"").Replace("\"Radio\"", "\"Teleport\"");
        var json = Encoding.UTF8.GetBytes($"{{\"formatVersion\":1,\"plugins\":[{newer},{good}]}}");

        var index = Store.ReadIndex(json, StoreSignature.Sign(json, _key.Private));

        Assert.Equal("testradio", Assert.Single(index.Plugins).Id);
    }

    [Fact]
    public async Task A_store_install_of_a_kind_without_its_own_process_is_listed_as_a_problem()
    {
        var dir = Path.Combine(User, "testradio");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "plugin.json"), Manifest(kind: "Download"));
        File.WriteAllText(Path.Combine(dir, PluginStore.Marker), "");
        var discovery = new PluginDiscovery(User);

        Assert.Empty(await discovery.DiscoverAndLoadAsync(_ => throw new InvalidOperationException()));

        Assert.Equal("StoreKind", Assert.Single(discovery.Failures).Reason);
    }

    [Fact]
    public async Task Package_must_match_the_hash_and_the_signature()
    {
        var package = Package(Manifest());
        var entry = Entry(package);
        Assert.Contains("SHA-256", await Refused(entry, Package(Manifest() + " ")));
        var other = StoreSignature.Sign(SHA256.HashData(package), StoreSignature.GenerateKeyPair().PrivateKey);
        Assert.Contains("signature", await Refused(entry with { Signature = other }, package));
        Assert.Empty(Directory.GetDirectories(User));
    }

    [Theory]
    [InlineData("../evil.txt")]
    [InlineData("a/../../evil.txt")]
    [InlineData("..\\evil.txt")]
    [InlineData("/etc/evil")]
    [InlineData("C:/evil.txt")]
    [InlineData("a./evil.txt")]
    [InlineData(".nullwave-uninstall")]
    public async Task Unsafe_zip_paths_are_refused(string name)
    {
        var package = Zip(("plugin.json", Encoding.UTF8.GetBytes(Manifest())), (name, [1]));
        await Refused(Entry(package), package);
        Assert.DoesNotContain(Directory.GetDirectories(_root), d => d.Contains("staging"));
        Assert.False(File.Exists(Path.Combine(_root, "evil.txt")));
        Assert.Empty(Directory.GetDirectories(User));
    }

    [Fact]
    public async Task Size_and_file_count_limits_hold()
    {
        var bomb = Zip(("big.bin", new byte[PluginStore.MaxExtractedBytes + 1]));
        Assert.Contains("too much", await Refused(Entry(bomb), bomb));
        var many = Zip(Enumerable.Range(0, PluginStore.MaxFiles + 1).Select(i => ($"f{i}", Array.Empty<byte>())).ToArray());
        Assert.Contains("too many", await Refused(Entry(many), many));
        var huge = new byte[PluginStore.MaxPackageBytes + 1];
        Assert.Contains("too large", await Refused(Entry(huge), huge));
    }

    [Fact]
    public async Task Version_kind_and_permission_rules()
    {
        var package = Package(Manifest());
        Assert.Contains("newer", await Refused(Entry(package) with { MinHostVersion = "99.0.0" }, package));
        Assert.Contains("plugin API", await Refused(Entry(package) with { ApiVersion = "2.0" }, package));
        Assert.Contains("kind", await Refused(Entry(package) with { Kinds = [ProviderKind.Download] }, package));
        Assert.Contains("does not match", await Refused(Entry(package) with { Kinds = [ProviderKind.Weather] }, package));

        foreach (var (manifest, expected) in new[]
                 {
                     (Manifest(extra: ", \"minHostVersion\": \"99.0.0\""), "newer"),
                     (Manifest(kind: "Weather"), "does not match"),
                     (Manifest(permissions: "\"readLibrary\": true"), "network access"),
                     (Manifest(version: "2.0.0"), "does not match"),
                 })
        {
            var bad = Package(manifest);
            Assert.Contains(expected, await Refused(Entry(bad), bad));
        }
        // The row showed other websites (or none) than the package asks for.
        Assert.Contains("websites", await Refused(Entry(package) with { AllowedDomains = ["other.example"] }, package));
        Assert.Contains("websites", await Refused(Entry(package) with { AllowedDomains = null }, package));
        var escape = Package(Manifest(id: "../x"));
        await Refused(Entry(escape, id: "../x"), escape);
    }

    [Fact]
    public async Task Install_update_uninstall_leaves_bundled_and_manual_plugins_alone()
    {
        var v1 = Package(Manifest());
        Assert.Null(await Store.InstallAsync(Entry(v1), v1, _ => Task.FromResult(false)));
        Assert.Empty(Directory.GetDirectories(User));

        var first = await Store.InstallAsync(Entry(v1), v1, Yes);
        Assert.True(File.Exists(Path.Combine(first!, PluginStore.Marker)));

        var v2 = Package(Manifest(version: "1.1.0"));
        var second = await Store.InstallAsync(Entry(v2, version: "1.1.0"), v2, Yes);
        Assert.NotEqual(first, second);
        Assert.True(File.Exists(Path.Combine(first!, PluginTrust.UninstallMarker)));
        Assert.Contains("newer version", await Refused(Entry(v1), v1));

        Assert.True(Store.Uninstall("testradio"));
        PluginTrust.SweepUninstalled(User);
        Assert.Empty(Directory.GetDirectories(User));
        Assert.False(Store.Uninstall("testradio"));

        var taken = Path.Combine(User, "testradio");
        Directory.CreateDirectory(taken);
        File.WriteAllText(Path.Combine(taken, "keep.txt"), "x");
        Assert.Contains("already in use", await Refused(Entry(v1), v1));
        Assert.Equal(["keep.txt"], Directory.GetFiles(taken).Select(Path.GetFileName));
        Directory.Delete(taken, recursive: true);

        Directory.CreateDirectory(Path.Combine(User, "mine"));
        File.WriteAllText(Path.Combine(User, "mine", "plugin.json"), Manifest());
        Assert.Contains("by hand", await Refused(Entry(v1), v1));
        Assert.False(Store.Uninstall("testradio"));

        Directory.CreateDirectory(Path.Combine(Bundled, "b"));
        File.WriteAllText(Path.Combine(Bundled, "b", "plugin.json"), Manifest(id: "TestRadio"));
        Assert.Contains("ships with NullWave", await Refused(Entry(v1), v1));
    }

    [Fact]
    public void Sign_tool_round_trip()
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var keyFile = Path.Combine(_root, "store.key");
        Assert.Equal(0, StoreSignTool.Run(["keygen", "--out", keyFile], null, output, error));
        var publicKey = output.ToString().Trim().Split(' ')[^1];

        var index = Path.Combine(_root, "plugins.json");
        File.WriteAllText(index, "{\"formatVersion\":1,\"plugins\":[]}");
        Assert.Equal(0, StoreSignTool.Run(["sign-index", index, "--key-file", keyFile], null, output, error));
        var store = new PluginStore(User, Bundled, publicKey);
        Assert.Empty(store.ReadIndex(File.ReadAllBytes(index), File.ReadAllText(index + ".sig")).Plugins);

        var zip = Path.Combine(_root, "p.zip");
        File.WriteAllBytes(zip, Package(Manifest()));
        output.GetStringBuilder().Clear();
        Assert.Equal(0, StoreSignTool.Run(["sign-package", zip], File.ReadAllText(keyFile), output, error));
        var fields = JsonDocument.Parse("{" + output + "}").RootElement;
        var hash = SHA256.HashData(File.ReadAllBytes(zip));
        Assert.Equal(Convert.ToHexString(hash), fields.GetProperty("sha256").GetString(), ignoreCase: true);
        Assert.True(StoreSignature.Verify(hash, fields.GetProperty("signature").GetString(), publicKey));

        // No key on the command line, no overwrite, no key inside a git repository.
        var secret = File.ReadAllText(keyFile);
        Assert.NotEqual(0, StoreSignTool.Run(["sign-index", index, "--key", secret], null, output, error));
        Assert.DoesNotContain(secret, error.ToString());
        Assert.Equal(1, StoreSignTool.Run(["keygen", "--out", keyFile], null, output, error));
        Directory.CreateDirectory(Path.Combine(_root, ".git"));
        Assert.Equal(1, StoreSignTool.Run(["keygen", "--out", Path.Combine(_root, "other.key")], null, output, error));
    }

    // --- Out of process ---

    private string PluginDir(string kind = "Radio", string? permissions = null)
    {
        var dir = Path.Combine(User, "testradio");
        Directory.CreateDirectory(dir);
        var dll = Path.Combine(dir, "TestRadioPlugin.dll");
        if (!File.Exists(dll)) File.Copy(Path.Combine(AppContext.BaseDirectory, "TestRadioPlugin.dll"), dll);
        File.WriteAllText(Path.Combine(dir, "plugin.json"), permissions == null ? Manifest(kind: kind) : Manifest(kind: kind, permissions: permissions));
        File.WriteAllText(Path.Combine(dir, PluginStore.Marker), "x");
        return dir;
    }

    private static PluginHost Host(PluginManifest manifest) => new(null!, null!, manifest);

    private async Task<StoreRadioProvider> StartAsync(int timeoutSeconds = 30, int maxMessage = 1 << 20, string? permissions = null)
    {
        var dir = PluginDir(permissions: permissions);
        var manifest = PluginTrust.ReadManifest(dir, out _)!;
        var provider = new StoreRadioProvider(new StorePlugin(manifest, dir) { CallTimeout = TimeSpan.FromSeconds(timeoutSeconds), MaxMessage = maxMessage });
        Assert.True(await provider.InitializeAsync(Host(manifest)));
        return provider;
    }

    [Fact]
    public async Task Child_process_round_trip()
    {
        Environment.SetEnvironmentVariable("NULLWAVE_LASTFM_KEY", "secret-not-for-plugins");
        StoreRadioProvider? provider = null;
        try
        {
            provider = await StartAsync();
            var found = Assert.Single(await provider.SearchStationsAsync("jazz\nline \"two\" é"));
            Assert.Equal("jazz\nline \"two\" é", found.Name);
            Assert.Equal(7, found.ClickCount);
            Assert.Equal(3, (await provider.GetTopStationsAsync(3)).Count);
            Assert.Equal("one", (await provider.GetStationAsync("1"))!.Name);
            Assert.Null(await provider.GetStationAsync("2"));
            Assert.Equal("https://example.com/stream", await provider.ResolveStreamUrlAsync("1"));
            Assert.Null(Assert.Single(await provider.SearchStationsAsync("file")).StreamUrl);
            Assert.Equal("none", Assert.Single(await provider.SearchStationsAsync("env")).Name);

            var blocked = await Assert.ThrowsAsync<System.Net.Http.HttpRequestException>(() => provider.SearchStationsAsync("blocked"));
            Assert.Contains("allowedDomains", blocked.Message);
        }
        finally
        {
            Environment.SetEnvironmentVariable("NULLWAVE_LASTFM_KEY", null);
            if (provider != null) await provider.ShutdownAsync();
        }
    }

    /// <summary>The child has no HTTP of its own to lean on: the app makes the request, under the plugin's allowedDomains.</summary>
    [Fact]
    public async Task The_app_makes_the_plugins_http_requests_and_refuses_what_is_too_big()
    {
        using var server = new System.Net.HttpListener();
        var port = System.Net.Sockets.TcpListener.Create(0).LocalEndpoint is System.Net.IPEndPoint ep ? ep.Port : 0;
        for (var i = 0; i < 20 && !server.IsListening; i++)
        {
            var probe = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0); probe.Start();
            port = ((System.Net.IPEndPoint)probe.LocalEndpoint).Port; probe.Stop();
            server.Prefixes.Clear(); server.Prefixes.Add($"http://127.0.0.1:{port}/");
            try { server.Start(); } catch (System.Net.HttpListenerException) { }
        }
        Assert.True(server.IsListening);
        _ = Task.Run(async () =>
        {
            while (server.IsListening)
            {
                var context = await server.GetContextAsync();
                var big = context.Request.Url!.AbsolutePath == "/big";
                var bytes = System.Text.Encoding.UTF8.GetBytes(big ? new string('a', 1_000_000) : context.Request.Url!.AbsolutePath == "/mid" ? new string('a', 700_000) : "from the app é");
                try
                {
                    // More than the app passes on, in pieces: it stops reading at its limit.
                    for (var i = 0; i < (big ? 40 : 1); i++) context.Response.OutputStream.Write(bytes);
                    context.Response.Close();
                }
                catch (System.Net.HttpListenerException) { }
            }
        });

        var provider = await StartAsync(permissions: "\"network\": true, \"allowedDomains\": [\"127.0.0.1\"]");
        try
        {
            Assert.Equal("from the app é", Assert.Single(await provider.SearchStationsAsync($"fetch:http://127.0.0.1:{port}/ok")).Name);
            // Larger than one message: it arrives in pieces.
            Assert.Equal("700000", Assert.Single(await provider.SearchStationsAsync($"length:http://127.0.0.1:{port}/mid")).Name);
            var big = await Assert.ThrowsAsync<System.Net.Http.HttpRequestException>(() => provider.SearchStationsAsync($"fetch:http://127.0.0.1:{port}/big"));
            Assert.Contains("too large", big.Message);
        }
        finally { await provider.ShutdownAsync(); server.Stop(); }
    }

    [Fact]
    public async Task The_plugin_row_says_how_far_a_store_plugin_is_confined()
    {
        if (!OperatingSystem.IsWindows()) return;
        var provider = await StartAsync();
        try
        {
            var manifest = PluginTrust.ReadManifest(PluginDir(), out _)!;
            var loc = NullWave.Services.LocalizationService.Instance;
            var row = await SettingsViewBindingTests.Session.Dispatch(() =>
            {
                using var r = new NullWave.ViewModels.Settings.PluginRowViewModel(provider, _ => { }, manifest, Host(manifest));
                return (r.HasIsolationText, r.IsolationText, r.IsolationTip);
            }, default);
            Assert.True(row.HasIsolationText);
            Assert.Equal(loc["Plugin_Isolation_Confined"], row.IsolationText);
            Assert.NotEqual("Plugin_Isolation_Confined_Tip", row.IsolationTip);   // a real sentence, not the missing-key fallback
        }
        finally { await provider.ShutdownAsync(); }
    }

    /// <summary>The AppContainer layer (Windows): no files outside its folders and no network, even to this machine.</summary>
    [Fact]
    public async Task On_Windows_the_child_runs_in_an_AppContainer_and_reaches_no_other_file_and_no_socket()
    {
        if (!OperatingSystem.IsWindows()) return;
        var secret = Path.Combine(User, "secret.txt");   // beside the plugin folder, never granted
        File.WriteAllText(secret, "keys");
        var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        var provider = await StartAsync();
        try
        {
            Assert.Equal((ConfinementTier?)ConfinementTier.AppContainer, provider.Tier);
            Assert.Equal("denied", Assert.Single(await provider.SearchStationsAsync("read:" + secret)).Name);
            Assert.Equal("denied", Assert.Single(await provider.SearchStationsAsync("connect:" + port)).Name);
            Assert.False(listener.Pending());
            Assert.Equal("refused", Assert.Single(await provider.SearchStationsAsync("spawn")).Name);
        }
        finally { await provider.ShutdownAsync(); listener.Stop(); }
    }

    /// <summary>The Job Object layer (Windows): no second process, no memory past the ceiling, and nothing escapes it.</summary>
    [Fact]
    public async Task On_Windows_the_child_cannot_start_processes_or_pass_the_memory_ceiling()
    {
        if (!OperatingSystem.IsWindows()) return;
        StoreRadioProvider? provider = null;
        try
        {
            provider = await StartAsync();
            Assert.Equal("refused", Assert.Single(await provider.SearchStationsAsync("spawn")).Name);
            try { Assert.Equal("limited", Assert.Single(await provider.SearchStationsAsync("memory")).Name); }
            catch (InvalidOperationException) { }   // the runtime may also give up on the allocation; either way it never got the memory
            catch (System.IO.IOException) { }
        }
        finally { if (provider != null) await provider.ShutdownAsync(); }
    }

    [Theory]
    [InlineData("crash", 30)]
    [InlineData("hang", 5)]
    [InlineData("huge", 30)]
    public async Task A_bad_child_fails_the_call_and_the_next_one_gets_a_new_process(string behaviour, int timeoutSeconds)
    {
        var provider = await StartAsync(timeoutSeconds, maxMessage: 20_000);
        try
        {
            var failure = await Record.ExceptionAsync(() => provider.SearchStationsAsync(behaviour));
            Assert.True(failure is IOException or TimeoutException, failure?.ToString());
            Assert.Equal("again", Assert.Single(await provider.SearchStationsAsync("again")).Name);
        }
        finally
        {
            await provider.ShutdownAsync();
        }
    }

    [Fact]
    public async Task Discovery_runs_store_plugins_out_of_process_and_refuses_other_kinds()
    {
        PluginDir();
        var discovery = new PluginDiscovery(User, TimeSpan.FromSeconds(30));
        var (_, plugin) = Assert.Single(await discovery.DiscoverAndLoadAsync(Host));
        Assert.IsType<StoreRadioProvider>(plugin);
        await plugin.ShutdownAsync();

        PluginDir(kind: "Download");
        Assert.Empty(await discovery.DiscoverAndLoadAsync(Host));
    }
}
