using System;
using System.IO;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class LocalTagCacheTests
{
    [Fact]
    public void Tags_are_reused_until_the_file_changes()
    {
        var path = Path.Combine(Path.GetTempPath(), "nw-tagcache-" + Guid.NewGuid().ToString("N") + ".mp3");
        File.WriteAllBytes(path, new byte[100]);
        try
        {
            Assert.False(LocalTagCache.TryGet(path, out _));

            LocalTagCache.Store(path, ("Air", "Baby Jane", TimeSpan.FromSeconds(190)));
            Assert.True(LocalTagCache.TryGet(path, out var tags));
            Assert.Equal(("Air", "Baby Jane", TimeSpan.FromSeconds(190)), tags);

            File.WriteAllBytes(path, new byte[101]); // retagged or replaced: size differs
            Assert.False(LocalTagCache.TryGet(path, out _));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void A_missing_file_is_never_cached()
    {
        var path = Path.Combine(Path.GetTempPath(), "nw-tagcache-missing-" + Guid.NewGuid().ToString("N") + ".mp3");
        LocalTagCache.Store(path, ("x", "y", TimeSpan.Zero));
        Assert.False(LocalTagCache.TryGet(path, out _));
    }
}
