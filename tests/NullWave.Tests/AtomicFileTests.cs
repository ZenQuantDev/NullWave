using System;
using System.IO;
using NullWave.Helpers;
using Xunit;

namespace NullWave.Tests;

/// <summary>Small files of the data folder are written beside the old one and then put in its place.</summary>
public sealed class AtomicFileTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "nw-atomic-" + Guid.NewGuid().ToString("N"));

    public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true); }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Writes_into_a_new_folder_and_replaces_what_was_there(bool flush)
    {
        var path = Path.Combine(_dir, "sub", "state.json");

        AtomicFile.Write(path, "a much longer first text", flush);
        AtomicFile.Write(path, "ünï", flush);

        Assert.Equal("ünï"u8.ToArray(), File.ReadAllBytes(path)); // no byte order mark
        Assert.Equal([path], Directory.GetFiles(Path.GetDirectoryName(path)!));
    }

    [Fact]
    public void A_failed_write_reports_it_and_leaves_no_temporary_file()
    {
        var path = Path.Combine(_dir, "state.json");
        Directory.CreateDirectory(path); // a folder with that name cannot be replaced by a file

        Assert.ThrowsAny<Exception>(() => AtomicFile.Write(path, "text"));

        Assert.Empty(Directory.GetFiles(_dir));
        Assert.True(Directory.Exists(path));
    }

    [Fact]
    public void Deleting_a_file_in_use_or_no_file_at_all_is_no_error()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "held.tmp");
        using (File.Open(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None)) PathHelper.TryDelete(path);
        PathHelper.TryDelete(path);
        PathHelper.TryDelete(path);
        PathHelper.TryDelete(null);
        Assert.False(File.Exists(path));
    }
}
