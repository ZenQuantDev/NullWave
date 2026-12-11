using System;
using System.IO;
using System.Linq;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using SQLite;
using Xunit;

namespace NullWave.Tests;

public sealed class DataSafetyTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("nw-safe-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { }
    }

    [Theory]
    [InlineData("Мой", "Мои")]
    [InlineData("ハート", "ハード")]
    [InlineData("バス", "ハス")]
    [InlineData("?", "!")]
    public void Different_names_stay_different(string a, string b)
        => Assert.NotEqual(TrackNormalizer.NormalizeForCompare(a), TrackNormalizer.NormalizeForCompare(b));

    [Theory]
    [InlineData("Beyoncé", "beyonce")]
    [InlineData("Ёлка", "елка")]
    public void Accents_still_fold(string a, string b)
        => Assert.Equal(TrackNormalizer.NormalizeForCompare(a), TrackNormalizer.NormalizeForCompare(b));

    [Fact]
    public void A_staged_restore_includes_what_was_only_in_the_journal()
    {
        var live = Path.Combine(_dir, "live.db");
        var backup = Path.Combine(_dir, "library-backup.db");
        using (var db = new SQLiteConnection(live))
        {
            db.ExecuteScalar<string>("PRAGMA journal_mode=WAL;");
            db.Execute("CREATE TABLE Tracks (Id INTEGER);");
            db.Execute("INSERT INTO Tracks VALUES (1);");
            File.Copy(live, backup);                       // as the rolling backup does,
            File.Copy(live + "-wal", backup + "-wal");     // while the rows are still in the journal
        }
        var staged = Path.Combine(_dir, "staged.db");

        DatabaseService.StageRestore(backup, staged);

        Assert.False(File.Exists(staged + "-wal"));
        using var result = new SQLiteConnection(staged);
        Assert.Equal(1, result.ExecuteScalar<int>("SELECT count(*) FROM Tracks;"));
    }
}
