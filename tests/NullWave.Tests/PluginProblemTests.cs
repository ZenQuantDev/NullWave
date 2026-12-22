using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using NullWave.Services;
using NullWave.Services.Security;
using NullWave.Services.Plugins;
using NullWave.ViewModels;
using NullWave.ViewModels.Settings;
using Xunit;

namespace NullWave.Tests;

public sealed class PluginProblemTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"nw-problems-{Guid.NewGuid():N}");

    public PluginProblemTests() => Directory.CreateDirectory(_root);
    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { } // Windows holds a loaded DLL until it is collected
    }

    private void Make(string folder, string json)
    {
        Directory.CreateDirectory(Path.Combine(_root, folder));
        File.WriteAllText(Path.Combine(_root, folder, "plugin.json"), json);
    }

    [Fact]
    public async Task A_plugin_that_cannot_load_is_listed_with_its_reason()
    {
        Make("a-broken", "{");
        Make("b-nodll", """{ "id": "t.nodll", "name": "No dll", "version": "1.0.0", "author": "T", "description": "d", "kinds": ["Radio"], "entryPoint": "A.B, Missing" }""");
        var discovery = new PluginDiscovery(new[] { _root });

        await discovery.DiscoverAndLoadAsync(_ => throw new InvalidOperationException(), isTrusted: (_, _) => true);

        Assert.Equal(new[] { "Manifest", "FileMissing" }, discovery.Failures.Select(f => f.Reason));
        Assert.Equal("a-broken", discovery.Failures[0].Name);
        Assert.Contains("Missing.dll", new PluginProblemViewModel(discovery.Failures[1]).Reason);
    }

    [Fact]
    public async Task A_plugin_whose_files_cannot_be_read_is_listed_too()
    {
        Make("locked", "{}");
        var discovery = new PluginDiscovery(new[] { _root });
        using (new FileStream(Path.Combine(_root, "locked", "plugin.json"), FileMode.Open, FileAccess.Read, FileShare.None))
            await discovery.DiscoverAndLoadAsync(_ => throw new InvalidOperationException());

        Assert.Equal("Start", Assert.Single(discovery.Failures).Reason);
    }

    [Fact]
    public async Task A_plugin_can_be_unloaded_and_loaded_again_while_running()
    {
        var dir = Path.Combine(_root, "shared");
        Directory.CreateDirectory(dir);
        var assembly = typeof(PluginRootPrecedenceFixture).Assembly.Location;
        File.Copy(assembly, Path.Combine(dir, Path.GetFileName(assembly)));
        Make("shared", """{ "id": "shared.plugin", "name": "Shared", "version": "1.0.0", "author": "T", "description": "d", "kinds": ["Radio"], "entryPoint": "NullWave.Tests.PluginRootPrecedenceFixture, NullWave.Tests" }""");
        using var prefs = new PreferencesService();
        var manager = new PluginManager();
        var runtime = new PluginRuntime(manager, new ProviderRegistry(prefs), new PluginDiscovery(new[] { _root }),
            new PluginHostFactory(prefs, new KeyStoreService(Path.Combine(_root, "keys.enc")), null!),
            _ => true, (_, _) => true);

        Assert.True(await runtime.LoadAsync(dir));
        var first = manager.GetById("shared.plugin");
        await runtime.UnloadAsync("shared.plugin");
        Assert.Null(manager.GetById("shared.plugin"));
        Assert.True(await runtime.LoadAsync(dir));
        Assert.NotSame(first, manager.GetById("shared.plugin"));
    }

    [Fact]
    public async Task An_unloaded_plugins_event_handlers_are_detached()
    {
        var hub = new PlaybackEventHub();
        var calls = 0;
        hub.TrackStarted += _ => calls++;

        hub.Drop(typeof(PluginProblemTests).Assembly);
        await hub.RaiseTrackStarted(null!);

        Assert.Equal(0, calls);
    }

    [Fact]
    public void A_zipped_folder_is_unpacked_to_where_plugin_json_is()
    {
        Make(Path.Combine("source", "MyPlugin"), "{}");
        Directory.CreateDirectory(Path.Combine(_root, "source", "__MACOSX"));
        File.WriteAllText(Path.Combine(_root, "source", "__MACOSX", "junk"), "x");
        var zip = Path.Combine(_root, "p.zip");
        ZipFile.CreateFromDirectory(Path.Combine(_root, "source"), zip);

        var folder = PluginInstallFlow.Unpack(zip, Path.Combine(_root, "out"));

        Assert.True(File.Exists(Path.Combine(folder, "plugin.json")));
    }
}
