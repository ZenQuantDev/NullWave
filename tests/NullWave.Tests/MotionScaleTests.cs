using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class MotionScaleTests
{
    [Theory]
    [InlineData(200, 0, 0)]
    [InlineData(200, 1, 200)]
    [InlineData(200, 1.5, 300)]
    [InlineData(200, -3, 0)]   // never negative
    public void Scale_multiplies_the_designed_duration(int ms, double factor, int expectedMs)
        => Assert.Equal(TimeSpan.FromMilliseconds(expectedMs), MotionScale.Scale(TimeSpan.FromMilliseconds(ms), factor));

    [Fact]
    public void System_mode_is_normal_or_reduced_never_relaxed()
        => Assert.Contains(MotionScale.FromMode("system"), new[] { 0.0, 1.0 });

    [Theory]
    [InlineData("reduced", 0)]
    [InlineData("Relaxed", 1.5)]
    [InlineData("normal", 1)]
    [InlineData("junk", 1)]
    [InlineData(null, 1)]
    public void Mode_maps_to_a_factor_and_unknown_means_normal(string? mode, double expected)
        => Assert.Equal(expected, MotionScale.FromMode(mode));
}
