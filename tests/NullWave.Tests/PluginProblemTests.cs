using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using NullWave.Services.Plugins;
using NullWave.ViewModels;
using NullWave.ViewModels.Settings;
using Xunit;

namespace NullWave.Tests;

public sealed class PluginProblemTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"nw-problems-{Guid.NewGuid():N}");

    public PluginProblemTests() => Directory.CreateDirectory(_root);
    public void Dispose() => Directory.Delete(_root, recursive: true);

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
