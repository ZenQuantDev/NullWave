using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class FadeCurveTests
{
    [Fact]
    public void Equal_power_crossfade_keeps_the_loudness_constant()
    {
        float previousIn = -1;
        for (var i = 0; i <= 20; i++)
        {
            var p = i / 20f;
            var gainOut = 1 - FadeCurve.Ease(p, fadingIn: false, equalPower: true);
            var gainIn = FadeCurve.Ease(p, fadingIn: true, equalPower: true);
            Assert.Equal(1f, gainOut * gainOut + gainIn * gainIn, 4);
            Assert.True(gainIn >= previousIn);
            previousIn = gainIn;
        }
        Assert.Equal(0f, FadeCurve.Ease(0, true, true), 5);
        Assert.Equal(1f, FadeCurve.Ease(1, false, true), 5);
    }

    [Fact]
    public void Quadratic_stays_the_pause_fade() => Assert.Equal(0.25f, FadeCurve.Ease(0.5f, true, equalPower: false), 5);
}
