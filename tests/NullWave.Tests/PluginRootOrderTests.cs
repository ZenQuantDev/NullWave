using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Plugins.Contracts;
using NullWave.Services.Plugins;
using Xunit;

namespace NullWave.Tests;

public class PluginRootOrderTests : IDisposable
{
    private readonly string _root;

    public PluginRootOrderTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "nw-roots-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    [Fact]
    public void User_root_is_probed_before_bundled_root()
    {
        Assert.Equal(NullWavePaths.PluginsDir, NullWavePaths.PluginRoots[0]);
        Assert.Equal(NullWavePaths.BundledPluginsDir, NullWavePaths.PluginRoots[1]);
    }

    [Fact]
    public void Directories_are_enumerated_in_root_order()
    {
        var user = Path.Combine(_root, "user");
        var bundled = Path.Combine(_root, "bundled");
        Directory.CreateDirectory(Path.Combine(user, "RadioBrowser"));
        Directory.CreateDirectory(Path.Combine(bundled, "RadioBrowser"));
        Directory.CreateDirectory(Path.Combine(bundled, "OpenWeather"));

        var directories = PluginDiscovery.EnumeratePluginDirectories(new[] { user, bundled }).ToArray();

        Assert.Equal(3, directories.Length);
        Assert.StartsWith(user, directories[0], StringComparison.OrdinalIgnoreCase);
        Assert.StartsWith(bundled, directories[1], StringComparison.OrdinalIgnoreCase);
        Assert.StartsWith(bundled, directories[2], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Missing_and_empty_roots_are_skipped()
    {
        var missing = Path.Combine(_root, "nope");
        var empty = Path.Combine(_root, "empty");
        Directory.CreateDirectory(empty);

        Assert.Empty(PluginDiscovery.EnumeratePluginDirectories(new[] { missing, empty, "" }));
    }

    [Fact]
    public async Task The_first_root_wins_when_two_plugins_share_an_id()
    {
        var user = Path.Combine(_root, "user");
        var bundled = Path.Combine(_root, "bundled");
        var userPlugin = Path.Combine(user, "shared");
        var bundledPlugin = Path.Combine(bundled, "shared");
        Directory.CreateDirectory(userPlugin);
        Directory.CreateDirectory(bundledPlugin);

        var assemblyPath = typeof(PluginRootPrecedenceFixture).Assembly.Location;
        var assemblyName = Path.GetFileName(assemblyPath);
        File.Copy(assemblyPath, Path.Combine(userPlugin, assemblyName));
        File.Copy(assemblyPath, Path.Combine(bundledPlugin, assemblyName));
        await File.WriteAllTextAsync(
            Path.Combine(userPlugin, "plugin.json"),
            CreateManifest("User copy", assemblyName));
        await File.WriteAllTextAsync(
            Path.Combine(bundledPlugin, "plugin.json"),
            CreateManifest("Bundled copy", assemblyName));

        var discovery = new PluginDiscovery(new[] { user, bundled });
        var plugins = await discovery.DiscoverAndLoadAsync(
            _ => throw new InvalidOperationException("Disabled plugins must not request a host."),
            enabledState: _ => false);

        Assert.Single(plugins);
        Assert.Equal("User copy", plugins[0].Manifest.Name);
        discovery.UnloadAll();
    }

    [Fact]
    public async Task A_plugin_that_is_not_configured_yet_stays_loaded_as_Unavailable()
    {
        var dir = Path.Combine(_root, "user", "needs-key");
        Directory.CreateDirectory(dir);
        var assemblyPath = typeof(NotConfiguredPluginFixture).Assembly.Location;
        var assemblyName = Path.GetFileName(assemblyPath);
        File.Copy(assemblyPath, Path.Combine(dir, assemblyName));
        await File.WriteAllTextAsync(Path.Combine(dir, "plugin.json"),
            CreateManifest("Needs key", assemblyName, "needs.key", nameof(NotConfiguredPluginFixture)));

        var discovery = new PluginDiscovery(new[] { Path.Combine(_root, "user") });
        var plugins = await discovery.DiscoverAndLoadAsync(
            manifest => new PluginHost(new NullWave.Services.PreferencesService(),
                new NullWave.Services.Security.KeyStoreService(Path.Combine(_root, "keys.enc")), manifest),
            enabledState: _ => true);

        Assert.Single(plugins);
        Assert.Equal(PluginState.Unavailable, plugins[0].Plugin.State);
        discovery.UnloadAll();
    }

    [Fact]
    public async Task Plugins_start_at_the_same_time()
    {
        var root = Path.Combine(_root, "together");
        var assemblyPath = typeof(MeetingPluginFixture).Assembly.Location;
        var assemblyName = Path.GetFileName(assemblyPath);
        foreach (var id in new[] { "meet.one", "meet.two" })
        {
            var dir = Path.Combine(root, id);
            Directory.CreateDirectory(dir);
            File.Copy(assemblyPath, Path.Combine(dir, assemblyName));
            await File.WriteAllTextAsync(Path.Combine(dir, "plugin.json"),
                CreateManifest(id, assemblyName, id, nameof(MeetingPluginFixture)));
        }

        // Each plugin waits for the other: started one after another, the first one would time out.
        using var meeting = new CountdownEvent(2);
        AppContext.SetData(MeetingPluginFixture.Key, meeting);
        var discovery = new PluginDiscovery(root) { BuiltInRoot = root };
        var plugins = await discovery.DiscoverAndLoadAsync(
            manifest => new PluginHost(new NullWave.Services.PreferencesService(),
                new NullWave.Services.Security.KeyStoreService(Path.Combine(_root, "keys.enc")), manifest),
            enabledState: _ => true);

        Assert.Equal(new[] { "meet.one", "meet.two" }, plugins.Select(p => p.Manifest.Id));
        Assert.All(plugins, p => Assert.Equal(PluginState.Available, p.Plugin.State));
        discovery.UnloadAll();
    }

    [Fact]
    public async Task A_constructor_that_hangs_does_not_keep_the_other_plugins_from_loading()
    {
        var root = Path.Combine(_root, "hanging");
        var assemblyPath = typeof(HangingConstructorFixture).Assembly.Location;
        var assemblyName = Path.GetFileName(assemblyPath);
        foreach (var (id, type) in new[] { ("hangs", nameof(HangingConstructorFixture)), ("shared.plugin", nameof(PluginRootPrecedenceFixture)) })
        {
            var dir = Path.Combine(root, id);
            Directory.CreateDirectory(dir);
            File.Copy(assemblyPath, Path.Combine(dir, assemblyName));
            await File.WriteAllTextAsync(Path.Combine(dir, "plugin.json"), CreateManifest(id, assemblyName, id, type));
        }

        using var release = new ManualResetEventSlim(false);
        AppContext.SetData(HangingConstructorFixture.Key, release);
        var discovery = new PluginDiscovery(new[] { root }, TimeSpan.FromSeconds(5)) { BuiltInRoot = root };
        try
        {
            var plugins = await discovery.DiscoverAndLoadAsync(
                manifest => new PluginHost(new NullWave.Services.PreferencesService(),
                    new NullWave.Services.Security.KeyStoreService(Path.Combine(_root, "keys.enc")), manifest),
                enabledState: _ => true).WaitAsync(TimeSpan.FromSeconds(30));

            Assert.Equal("shared.plugin", Assert.Single(plugins).Manifest.Id);
            Assert.Equal("TimedOut", Assert.Single(discovery.Failures).Reason);
        }
        finally
        {
            release.Set();
            discovery.UnloadAll();
        }
    }

    private static string CreateManifest(string name, string assemblyFile,
        string id = "shared.plugin", string type = nameof(PluginRootPrecedenceFixture))
    {
        var assemblyName = Path.GetFileNameWithoutExtension(assemblyFile);
        var manifest = new PluginManifest(
            id,
            name,
            "NullWave.Tests",
            "1.0.0",
            "Root precedence test fixture",
            new[] { ProviderKind.Radio },
            false,
            PluginAvailability.Installed)
        {
            EntryPoint = $"NullWave.Tests.{type}, {assemblyName}"
        };
        return JsonSerializer.Serialize(manifest, PluginDiscovery.ManifestJsonOptions);
    }
}

public sealed class PluginRootPrecedenceFixture : IPlugin
{
    public string Id => "shared.plugin";
    public string Name => "Root precedence test fixture";
    public string Description => "Plugin discovery test fixture";
    public PluginState State { get; set; }
    public bool IsEnabled { get; set; }

    public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default)
        => Task.FromResult(true);

    public Task ShutdownAsync(CancellationToken ct = default) => Task.CompletedTask;
}

/// <summary>Its constructor blocks until the test lets go.</summary>
public sealed class HangingConstructorFixture : IPlugin
{
    public const string Key = "nullwave.tests.hanging"; // AppContext data is shared across load contexts

    public HangingConstructorFixture() => (AppContext.GetData(Key) as ManualResetEventSlim)?.Wait(TimeSpan.FromSeconds(20));

    public string Id => "hangs";
    public string Name => "Hanging fixture";
    public string Description => "Plugin discovery test fixture";
    public PluginState State { get; set; }
    public bool IsEnabled { get; set; }

    public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default) => Task.FromResult(true);
    public Task ShutdownAsync(CancellationToken ct = default) => Task.CompletedTask;
}

/// <summary>Is ready only if another copy of itself is initializing at the same moment.</summary>
public sealed class MeetingPluginFixture : IPlugin
{
    public const string Key = "nullwave.tests.meeting"; // AppContext data is shared across load contexts

    public string Id => "meet";
    public string Name => "Meeting fixture";
    public string Description => "Plugin discovery test fixture";
    public PluginState State { get; set; }
    public bool IsEnabled { get; set; }

    public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default)
    {
        var meeting = (CountdownEvent)AppContext.GetData(Key)!;
        meeting.Signal();
        var met = meeting.Wait(TimeSpan.FromSeconds(5), ct);
        State = met ? PluginState.Available : PluginState.Error;
        return Task.FromResult(met);
    }

    public Task ShutdownAsync(CancellationToken ct = default) => Task.CompletedTask;
}

/// <summary>Loads fine but has no key yet: reports false and stays Unavailable.</summary>
public sealed class NotConfiguredPluginFixture : IPlugin
{
    public string Id => "needs.key";
    public string Name => "Needs key";
    public string Description => "Plugin discovery test fixture";
    public PluginState State { get; set; }
    public bool IsEnabled { get; set; }

    public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default)
    {
        State = PluginState.Unavailable;
        return Task.FromResult(false);
    }

    public Task ShutdownAsync(CancellationToken ct = default) => Task.CompletedTask;
}
