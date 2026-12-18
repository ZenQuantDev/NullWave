using System;
using System.IO;
using System.Linq;
using Xunit;

namespace NullWave.Tests;

/// <summary>
/// Keeps SQLite behind one door. Only the database service and the record classes may use the SQLite library, so a
/// future change of storage touches that folder and nothing else (see "Storage: why SQLite" in docs/PLANS.md).
/// </summary>
public class StorageBoundaryTests
{
    // Folders and files allowed to name SQLite types (relative to the repository root, forward slashes).
    private static readonly string[] Allowed =
    [
        "Services/Database/",
        "Models/Records/",
        "Models/Playlists/PlaylistFolderRecord.cs",
    ];

    [Fact]
    public void Only_the_database_layer_uses_the_sqlite_library()
    {
        var root = FindRepoRoot();
        var offenders = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'))
            .Where(rel => !rel.StartsWith("tests/") && !rel.StartsWith("tools/") && !rel.StartsWith("plugins/")
                          && !rel.Contains("/obj/") && !rel.Contains("/bin/") && !rel.StartsWith("obj/") && !rel.StartsWith("bin/"))
            .Where(rel => !Allowed.Any(a => rel.StartsWith(a, StringComparison.Ordinal)))
            .Where(rel => File.ReadAllText(Path.Combine(root, rel)).Contains("using SQLite;", StringComparison.Ordinal))
            .ToList();

        Assert.True(offenders.Count == 0,
            "These files use the SQLite library outside the database layer: " + string.Join(", ", offenders)
            + ". Put the query in Services/Database and call it from there.");
    }

    private static string FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir, "NullWave.csproj"))) return dir;
            dir = Path.GetDirectoryName(dir);
        }
        throw new InvalidOperationException("Repository root not found.");
    }
}
