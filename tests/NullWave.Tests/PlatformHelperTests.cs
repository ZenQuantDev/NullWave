using System.IO;
using NullWave.Helpers;
using Xunit;

namespace NullWave.Tests;

public sealed class PlatformHelperTests
{
    // The tool probe resolves a name, then runs it, and running resolves again: a found path must survive that.
    [Fact]
    public void Resolving_an_already_resolved_path_returns_it_unchanged()
    {
        var file = Path.Combine(Path.GetTempPath(), $"nw-tool-{System.Guid.NewGuid():N}.exe");
        File.WriteAllText(file, "");
        try { Assert.Equal(file, PlatformHelper.ResolveExecutable(file)); }
        finally { File.Delete(file); }
    }
}
