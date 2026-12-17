using System;
using System.IO;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public sealed class EncryptedBackupTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("nw-enc-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void Only_the_right_password_and_an_unchanged_file_open_it()
    {
        var db = Path.Combine(_dir, "mine.db");
        File.WriteAllText(db, "library bytes");
        File.WriteAllText(SettingsSnapshot.PathFor(db), "settings bytes");
        var target = Path.Combine(_dir, "mine" + EncryptedBackup.Extension);

        EncryptedBackup.Create(db, target, "correct horse");

        Assert.DoesNotContain("library bytes", File.ReadAllText(target));
        var opened = EncryptedBackup.Open(target, "correct horse", Path.Combine(_dir, "out"));
        Assert.Equal("library bytes", File.ReadAllText(opened!));
        Assert.Equal("settings bytes", File.ReadAllText(SettingsSnapshot.PathFor(opened!)));
        Assert.Null(EncryptedBackup.Open(target, "wrong horse", Path.Combine(_dir, "out2")));

        var bytes = File.ReadAllBytes(target);
        bytes[^1] ^= 1;
        File.WriteAllBytes(target, bytes);
        Assert.Null(EncryptedBackup.Open(target, "correct horse", Path.Combine(_dir, "out3")));
    }
}
