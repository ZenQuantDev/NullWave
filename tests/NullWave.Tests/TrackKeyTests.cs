using NullWave.Models;
using Xunit;

namespace NullWave.Tests;

public class TrackKeyTests
{
    // The fingerprint value is SHA-256("abc"), written out so that the key can never change unnoticed.
    [Theory]
    [InlineData("AB-12", "abc", "FF00", "mb:ab-12")]
    [InlineData(null, "abc", "FF00", "fp:ba7816bf8f01cfea414140de5dae2223")]
    [InlineData(" ", "", "FF00", "sha:ff00")]
    [InlineData(null, null, null, null)]
    public void The_best_known_key_wins(string? recording, string? fingerprint, string? hash, string? expected) =>
        Assert.Equal(expected, TrackKey.For(new Track { MbRecordingId = recording, Fingerprint = fingerprint, ContentHash = hash }));

    [Fact]
    public void Fingerprints_that_differ_only_in_case_are_different_songs() =>
        Assert.NotEqual(TrackKey.For(new Track { Fingerprint = "AQAa" }), TrackKey.For(new Track { Fingerprint = "AQAA" }));
}
