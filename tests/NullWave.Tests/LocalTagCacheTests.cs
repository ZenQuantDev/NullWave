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

    [Fact]
    public void Album_number_and_media_type_come_from_the_first_read()
    {
        var path = Path.Combine(Path.GetTempPath(), "nw-tagcache-" + Guid.NewGuid().ToString("N") + ".mp3");
        File.WriteAllBytes(path, new byte[100]); // not a real song, so only the cache can answer
        try
        {
            var reader = new NullWave.Services.Metadata.LocalMetadataFetcher();
            LocalTagCache.Store(path, ("Part 1", "Reader", TimeSpan.Zero), ("Book", 7, NullWave.Models.MediaType.Audiobook, ["rock"]));

            Assert.Equal(("Book", 7), reader.FetchAlbumAndTrackNumber(path));
            Assert.Equal(NullWave.Models.MediaType.Audiobook, reader.DetectMediaType(path));

            Assert.Equal(["rock"], reader.FetchTags(path));

            File.WriteAllBytes(path, new byte[101]); // changed: the old answer must not be used
            Assert.Null(LocalTagCache.Details(path));
        }
        finally { File.Delete(path); }
    }
}
