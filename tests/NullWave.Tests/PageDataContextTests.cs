using System;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace NullWave.Tests;

/// <summary>
/// The page host hands each page a DataContext; it must be the type the page's compiled bindings
/// expect. Playlists got PlaylistViewModel while PlaylistsView binds MainViewModel, so every binding
/// on the page failed (blank name, both badges, rename bar open).
/// </summary>
public class PageDataContextTests
{
    [Theory]
    [InlineData("Playlists", "Views/Controls/PlaylistsView.axaml", "vm")]
    [InlineData("FileBrowser", "Views/Controls/FileBrowserView.axaml", "vm.FileBrowser")]
    public void Page_gets_the_DataContext_its_bindings_are_compiled_for(string pageKey, string view, string expected)
    {
        var root = FindRepoRoot();
        var host = File.ReadAllText(Path.Combine(root, "Views/MainWindow.axaml.cs"));
        var given = Regex.Match(host, $"\"{pageKey}\" => (vm[\\w.]*),").Groups[1].Value;
        Assert.Equal(expected, given);

        var dataType = Regex.Match(File.ReadAllText(Path.Combine(root, view)), "x:DataType=\"vm:(\\w+)\"").Groups[1].Value;
        Assert.Equal(expected == "vm" ? "MainViewModel" : "FileBrowserViewModel", dataType);
    }

    private static string FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, "NullWave.csproj"))) dir = Path.GetDirectoryName(dir);
        return dir ?? throw new InvalidOperationException("Repo root not found.");
    }
}
