using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;
using NullWave.Services;
using NullWave.Services.Plugins;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")] // PreferencesService writes prefs.json in the shared test data dir
public class PluginTrustTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"nw-trust-{Guid.NewGuid():N}");
    private readonly PreferencesService _prefs = new();

    private const string Manifest = """
        { "id": "test.trust", "name": "Trust Test", "version": "1.0.0", "author": "Tester",
          "description": "d", "kinds": ["Radio"], "entryPoint": "Test.Plugin, TrustTest",
          "permissions": { "network": true, "accessApiKeys": true, "apiKeys": ["OpenWeather"] } }
        """;

    public PluginTrustTests()
    {
        Directory.CreateDirectory(_root);
        _prefs.ResetToDefaults();
    }

    public void Dispose()
    {
        _prefs.ResetToDefaults();
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private string MakePlugin(string folder)
    {
        var dir = Path.Combine(_root, folder);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "plugin.json"), Manifest);
        File.WriteAllBytes(Path.Combine(dir, "TrustTest.dll"), new byte[] { 1, 2, 3 });
        return dir;
    }

    [Fact]
    public void A_user_plugin_runs_only_after_approval_and_only_while_unchanged()
    {
        var dir = MakePlugin("trust");
        var manifest = PluginTrust.ReadManifest(dir, out _)!;

        Assert.False(PluginTrust.IsTrusted(_prefs.Current, manifest, dir));

        PluginTrust.Approve(_prefs, manifest.Id, dir);
        Assert.True(PluginTrust.IsTrusted(_prefs.Current, manifest, dir));

        File.WriteAllBytes(Path.Combine(dir, "TrustTest.dll"), new byte[] { 1, 2, 4 });   // swapped DLL
        Assert.False(PluginTrust.IsTrusted(_prefs.Current, manifest, dir));

        PluginTrust.Approve(_prefs, manifest.Id, dir);
        File.WriteAllBytes(Path.Combine(dir, "Extra.dll"), new byte[] { 9 });              // added DLL
        Assert.False(PluginTrust.IsTrusted(_prefs.Current, manifest, dir));

        PluginTrust.Revoke(_prefs, manifest.Id);
        Assert.False(PluginTrust.IsApproved(_prefs.Current, manifest.Id, dir));
    }

    [Fact]
    public async Task Discovery_does_not_load_an_unapproved_plugin_and_reports_it()
    {
        MakePlugin("trust");
        var discovery = new PluginDiscovery(new[] { _root });

        var loaded = await discovery.DiscoverAndLoadAsync(
            _ => throw new InvalidOperationException("plugin code must not run"),
            isTrusted: (_, _) => false);

        Assert.Empty(loaded);
        Assert.Equal("test.trust", Assert.Single(discovery.NeedsApproval).Manifest.Id);
    }

    [Fact]
    public void Install_copies_under_the_plugin_id_and_uninstall_removes_it_at_next_start()
    {
        var source = MakePlugin("downloaded-somewhere");
        var userRoot = Path.Combine(_root, "user-plugins");
        var manifest = PluginTrust.ReadManifest(source, out _)!;

        var dest = PluginTrust.Install(source, manifest, userRoot);

        Assert.Equal(Path.Combine(userRoot, "test.trust"), dest);
        Assert.Equal(PluginTrust.Fingerprint(source), PluginTrust.Fingerprint(dest));
        Assert.Equal(dest, PluginTrust.FindUserPluginDir("test.trust", userRoot));

        PluginTrust.MarkForUninstall(dest);
        Assert.Null(PluginTrust.FindUserPluginDir("test.trust", userRoot));
        PluginTrust.SweepUninstalled(userRoot);
        Assert.False(Directory.Exists(dest));
    }

    [Fact]
    public void Folders_without_a_valid_manifest_are_refused()
    {
        var empty = Path.Combine(_root, "empty");
        Directory.CreateDirectory(empty);

        Assert.Null(PluginTrust.ReadManifest(empty, out var error));
        Assert.NotNull(error);
    }

    [Fact]
    public void The_prompt_lists_every_declared_permission()
    {
        var manifest = PluginTrust.ReadManifest(MakePlugin("trust"), out _)!;
        var text = PluginTrust.DescribePermissions(manifest, key => key);

        Assert.Contains("Plugin_Trust_Network", text);
        Assert.Contains("Plugin_Trust_ApiKeys", text);
        Assert.Contains("Plugin_Trust_Warning", text);
        Assert.DoesNotContain("Plugin_Trust_Processes", text);
        Assert.EndsWith("Plugin_Trust_WarningStore", PluginTrust.DescribePermissions(manifest, key => key, fromStore: true)); // not "runs inside NullWave"
    }
}
