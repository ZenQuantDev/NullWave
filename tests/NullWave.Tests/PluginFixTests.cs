using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;
using NullWave.Services;
using NullWave.Services.Plugins;
using NullWave.Services.Security;
using NullWave.ViewModels.Settings;
using Avalonia.Controls;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")] // PreferencesService writes prefs.json in the shared test data dir
public sealed class PluginFixTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"nw-plugfix-{Guid.NewGuid():N}");
    private readonly PreferencesService _prefs = new();

    public PluginFixTests()
    {
        Directory.CreateDirectory(_root);
        _prefs.ResetToDefaults();
    }

    public void Dispose()
    {
        _prefs.ResetToDefaults();
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private static string Json(string version) => $$"""
        { "id": "test.fix", "name": "Fix", "version": "{{version}}", "author": "T", "description": "d",
          "kinds": ["Radio"], "entryPoint": "Test.Plugin, Missing" }
        """;

    private string Make(string folder, string version)
    {
        var dir = Path.Combine(_root, folder);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "plugin.json"), Json(version));
        return dir;
    }

    private static bool Marked(string dir) => File.Exists(Path.Combine(dir, PluginTrust.UninstallMarker));

    [Fact]
    public void An_update_marks_every_older_copy_and_installing_in_place_unmarks()
    {
        var users = Path.Combine(_root, "users");
        var first = PluginTrust.Install(Make("src1", "1.0.0"), PluginTrust.ReadManifest(Path.Combine(_root, "src1"), out _)!, users);
        var second = PluginTrust.Install(Make("src2", "1.1.0"), PluginTrust.ReadManifest(Path.Combine(_root, "src2"), out _)!, users);
        Assert.True(Marked(first));
        Assert.False(Marked(second));

        PluginTrust.MarkForUninstall(first);
        File.Delete(Path.Combine(second, PluginTrust.UninstallMarker));
        PluginTrust.Install(first, PluginTrust.ReadManifest(first, out _)!, users);

        Assert.False(Marked(first));
        Assert.True(Marked(second));
        Assert.Equal(first, Assert.Single(PluginTrust.UserPluginDirs("test.fix", users)));
    }

    [Fact]
    public void A_failed_update_keeps_the_working_copy()
    {
        if (!OperatingSystem.IsWindows()) return; // relies on a Windows file lock to break the copy
        var users = Path.Combine(_root, "users");
        var first = PluginTrust.Install(Make("src1", "1.0.0"), PluginTrust.ReadManifest(Path.Combine(_root, "src1"), out _)!, users);
        var source = Make("src2", "1.1.0");
        var manifest = PluginTrust.ReadManifest(source, out _)!;
        var locked = Path.Combine(source, "zz.dll");
        File.WriteAllText(locked, "x");

        using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.Throws<IOException>(() => PluginTrust.Install(source, manifest, users));

        Assert.False(Marked(first));
        Assert.Equal(first, Assert.Single(Directory.GetDirectories(users))); // no half-copied folder left
    }

    [Fact]
    public async Task A_user_copy_that_is_not_approved_does_not_hide_the_next_root()
    {
        var user = Path.Combine(_root, "user");
        var bundled = Path.Combine(_root, "bundled");
        Make(Path.Combine("user", "a"), "2.0.0");
        Make(Path.Combine("bundled", "a"), "1.0.0");
        var asked = new List<string>();

        await new PluginDiscovery(new[] { user, bundled }).DiscoverAndLoadAsync(
            _ => throw new InvalidOperationException(), isTrusted: (m, _) => { asked.Add(m.Version); return false; });

        Assert.Equal(new[] { "2.0.0", "1.0.0" }, asked);
    }

    [Theory]
    [InlineData("\"permissions\": { \"network\": true, \"allowedDomains\": null }")]
    [InlineData("\"settings\": null")]
    [InlineData("\"settings\": [ { \"key\": \"a\", \"kind\": \"Select\", \"label\": \"A\", \"options\": null } ]")]
    public void A_manifest_with_a_null_list_is_refused(string extra)
    {
        var manifest = JsonSerializer.Deserialize<PluginManifest>(
            Json("1.0.0").TrimEnd().TrimEnd('}') + ", " + extra + " }", PluginDiscovery.ManifestJsonOptions)!;

        Assert.NotNull(PluginDiscovery.ValidateManifest(manifest));
    }

    [Fact]
    public async Task A_user_plugin_cannot_use_a_built_in_name()
    {
        var user = Path.Combine(_root, "user");
        var dir = Make(Path.Combine("user", "a"), "1.0.0");
        File.WriteAllText(Path.Combine(dir, "plugin.json"), Json("1.0.0").Replace("test.fix", "LastFM"));
        var manifest = PluginTrust.ReadManifest(dir, out _)!;
        var discovery = new PluginDiscovery(new[] { user });

        await discovery.DiscoverAndLoadAsync(_ => throw new InvalidOperationException(), isTrusted: (_, _) => true);

        Assert.Equal("LastFM", Assert.Single(discovery.UsesBuiltInName).Id);
        Assert.Empty(discovery.NeedsApproval);
        Assert.Throws<InvalidOperationException>(() => PluginTrust.Install(dir, manifest, Path.Combine(_root, "dest")));
    }

    [Fact]
    public void A_user_plugin_cannot_reach_other_keys_by_naming_them()
    {
        var store = new KeyStoreService(Path.Combine(_root, "keys.enc"), new byte[32]);
        store.SaveKey("Identity:PrivateKey", "pairing-key");
        store.SaveKey("LastFm", "mine");
        var manifest = Manifest() with
        {
            Permissions = new PluginPermissions { AccessApiKeys = true, ApiKeys = new[] { "Identity:PrivateKey", "LastFm" } }
        };
        var host = new PluginHost(_prefs, store, manifest);

        Assert.Null(host.GetApiKey("Identity:PrivateKey"));
        Assert.Null(host.GetApiKey("LastFm"));
        host.SetApiKey("LastFm", "theirs");

        Assert.Equal("theirs", host.GetApiKey("LastFm"));
        Assert.Equal("mine", store.GetKey("LastFm"));
        store.DeleteKeys("Plugin:test.fix:");
        Assert.Null(host.GetApiKey("LastFm"));
        Assert.Equal("pairing-key", store.GetKey("Identity:PrivateKey"));
    }

    [Fact]
    public void The_built_in_names_match_the_plugins_folder()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !Directory.Exists(Path.Combine(root.FullName, "plugins", "NullWave.Plugins.Contracts"))) root = root.Parent;
        Assert.NotNull(root);
        var ids = Directory.GetDirectories(Path.Combine(root!.FullName, "plugins"))
            .Select(d => Path.Combine(d, "plugin.json")).Where(File.Exists)
            .Select(f => JsonDocument.Parse(File.ReadAllText(f)).RootElement.GetProperty("id").GetString()!)
            .Append("yt-dlp");

        Assert.Equal(ids.Order(StringComparer.Ordinal), PluginTrust.BuiltInIds.Order(StringComparer.Ordinal));
    }

    private static PluginManifest Manifest(params PluginSettingField[] settings) =>
        new("test.fix", "Fix", "T", "1.0.0", "d", new[] { ProviderKind.Radio }, false, PluginAvailability.Installed)
        { Settings = settings };

    private PluginHost Host(PluginManifest manifest) =>
        new(_prefs, new KeyStoreService(Path.Combine(_root, "keys.enc")), manifest);

    [Fact]
    public void A_secret_box_says_when_it_has_just_saved()
    {
        var field = new PluginSettingField("token", PluginSettingKind.Secret, "Token");
        var box = new PluginSettingViewModel(field, Host(Manifest(field)));
        var told = new System.Collections.Generic.List<string?>();
        box.PropertyChanged += (_, e) => told.Add(e.PropertyName);
        Assert.False(box.HasStoredSecret);

        box.Text = "abc";

        Assert.True(box.HasStoredSecret);
        Assert.Contains(nameof(PluginSettingViewModel.HasStoredSecret), told);
    }

    [Fact]
    public void Spaces_in_a_secret_box_keep_the_stored_secret()
    {
        var field = new PluginSettingField("token", PluginSettingKind.Secret, "Token");
        var host = Host(Manifest(field));
        host.SetSetting("token", "abc");

        new PluginSettingViewModel(field, host).Text = "   ";

        Assert.Equal("abc", host.GetSetting<string>("token"));
    }

    private sealed class TestPlugin(Action<IPluginHost, int> onInit) : IPlugin
    {
        public int Inits;
        public string Id => "test.fix";
        public string Name => "Fix";
        public string Description => "d";
        public PluginState State { get; set; } = PluginState.Available;
        public bool IsEnabled { get; set; } = true;

        public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default)
        {
            onInit(host, Interlocked.Increment(ref Inits));
            return Task.FromResult(true);
        }

        public Task ShutdownAsync(CancellationToken ct = default) => Task.CompletedTask;
    }

    [Fact]
    public Task Saving_a_setting_while_initializing_does_not_start_it_again() => SettingsViewBindingTests.Session.Dispatch(async () =>
    {
        var plugin = new TestPlugin((host, run) => { if (run < 5) host.SetSetting("lastRun", run.ToString()); });
        var manifest = Manifest();
        using var row = new PluginRowViewModel(plugin, _ => { }, manifest, Host(manifest));

        row.Reinitialize();
        await Task.Delay(500);

        Assert.Equal(1, plugin.Inits);
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task A_blocking_initialize_does_not_hold_the_window() => SettingsViewBindingTests.Session.Dispatch(async () =>
    {
        var plugin = new TestPlugin((_, _) => Thread.Sleep(5000)); // a blocked window thread would take all 5 s; a loaded CI runner only a couple
        var manifest = Manifest();
        using var row = new PluginRowViewModel(plugin, _ => { }, manifest, Host(manifest));

        var watch = Stopwatch.StartNew();
        row.Reinitialize();
        await Task.Delay(100); // only comes back on time while the window thread stays free

        Assert.True(watch.ElapsedMilliseconds < 3000, $"{watch.ElapsedMilliseconds} ms");
        await Task.Delay(5500); // let it finish before the row is disposed
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task The_confirm_dialog_grows_to_show_the_whole_warning() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var dialog = new NullWave.Views.ConfirmDialog("t", string.Join(Environment.NewLine, Enumerable.Repeat("A permission line", 12)));
        dialog.Show();
        var text = dialog.FindControl<Avalonia.Controls.TextBlock>("MessageText")!;
        var scroll = Avalonia.VisualTree.VisualExtensions.FindAncestorOfType<Avalonia.Controls.ScrollViewer>(text)!;
        Assert.True(dialog.Bounds.Height > 160, $"{dialog.Bounds.Height}");
        Assert.True(scroll.Viewport.Height >= text.Bounds.Height, $"{scroll.Viewport.Height} < {text.Bounds.Height}");
        dialog.Close();
    }, CancellationToken.None);
}
