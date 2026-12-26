using System;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class DuckRuleTests
{
    private readonly DuckRule _rule = new();
    private int _now;

    /// <summary>A reading every 100 ms; gives the last factor.</summary>
    private float Run(float peak, int ms)
    {
        var last = 1f;
        for (var end = _now + ms; _now < end; _now += 100) last = _rule.Next(peak, TimeSpan.FromMilliseconds(_now));
        return last;
    }

    [Fact] public void A_click_does_nothing() { Run(0.5f, 100); Assert.Equal(1f, Run(0f, 2000)); }
    [Fact] public void Talking_lowers_the_music() => Assert.Equal(0.3f, Run(0.5f, 500), 2);
    [Fact] public void Noise_below_the_limit_does_nothing() => Assert.Equal(1f, Run(0.019f, 3000));
    [Fact] public void Short_pauses_do_not_pump() { Run(0.5f, 500); Assert.Equal(0.3f, Run(0f, 1400), 2); }
    [Fact] public void After_silence_it_comes_back() { Run(0.5f, 500); Assert.Equal(1f, Run(0f, 2500), 2); }

    [Fact]
    public void Words_with_gaps_are_talking()
    {
        for (var i = 0; i < 5; i++) { Run(0.5f, 100); Run(0f, 100); }
        Assert.Equal(0.3f, Run(0.5f, 100), 2);
    }

    [Fact]
    public void Clicks_far_apart_are_not_talking()
    {
        for (var i = 0; i < 5; i++) { Assert.Equal(1f, Run(0.5f, 100)); Assert.Equal(1f, Run(0f, 900)); }
    }

    [Fact]
    public void It_never_jumps()
    {
        // no step is larger than the 0.2 s way down allows
        var last = 1f;
        for (var t = 0; t < 5000; t += 100)
        {
            var f = _rule.Next(t < 1500 ? 0.5f : 0f, TimeSpan.FromMilliseconds(t));
            Assert.InRange(Math.Abs(f - last), 0, 0.36f);
            last = f;
        }
        Assert.Equal(1f, last);
    }

    [Fact] public void A_long_gap_between_readings_ends_untouched() { Run(0.5f, 500); Assert.Equal(1f, _rule.Next(0f, TimeSpan.FromMinutes(10))); }

    [Fact]
    public void Reset_starts_again()
    {
        Run(0.5f, 500);
        _rule.Reset();
        Assert.Equal(1f, _rule.Next(0f, TimeSpan.FromMilliseconds(_now)));
    }
}
