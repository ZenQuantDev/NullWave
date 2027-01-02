using NullWave.Helpers;
using Xunit;

namespace NullWave.Tests;

public sealed class WaveShapeTests
{
    [Fact]
    public void It_rises_while_playing_and_rests_flat_when_paused()
    {
        var wave = new WaveShape();
        Assert.False(wave.Advance(0.03, playing: false)); // flat and still: nothing to draw again

        for (var i = 0; i < 60; i++) Assert.True(wave.Advance(0.03, playing: true));
        Assert.InRange(wave.Amp, WaveShape.MaxAmp * 0.95, WaveShape.MaxAmp);
        for (var x = 0.0; x < 300; x += 2.5) Assert.InRange(wave.Height(x, wave.Amp, 0, 1), 0, WaveShape.MaxAmp);

        var steps = 0;
        while (wave.Advance(0.03, playing: false)) Assert.True(++steps < 100, "It never comes to rest.");
        Assert.Equal(0, wave.Amp);
    }

    // NullWave says the place in steps of a second; in between the line glides by itself.
    [Theory]
    [InlineData(0.500, 0.505, 200, 0.500)] // less than a step and a half away: no jump back or forward
    [InlineData(0.500, 0.495, 200, 0.500)]
    [InlineData(0.500, 0.700, 200, 0.700)] // moved inside the song
    [InlineData(0.900, 0.000, 200, 0.000)] // the next song
    [InlineData(0.5000, 0.5001, 36000, 0.5001)] // ten hours: a step is a second there too
    public void The_gliding_line_jumps_only_when_it_is_wrong(double shown, double told, double seconds, double now) =>
        Assert.Equal(now, WaveShape.Follow(shown, told, seconds));
}