using System;
using Avalonia;
using Microsoft.Extensions.Time.Testing;
using NullWave.Helpers;
using Xunit;

namespace NullWave.Tests;

public class IdleHiderTests
{
    private readonly FakeTimeProvider _clock = new();
    private readonly IdleHider _idle;
    private int _changes;

    public IdleHiderTests()
    {
        _idle = new IdleHider(_clock, TimeSpan.FromSeconds(3), work => work());
        _idle.Changed += () => _changes++;
    }

    private void Wait(double seconds) => _clock.Advance(TimeSpan.FromSeconds(seconds));

    [Fact]
    public void Hidden_after_three_seconds_without_movement_and_back_with_the_next_one()
    {
        Wait(2.9);
        Assert.False(_idle.Hidden);
        Wait(0.1);
        Assert.True(_idle.Hidden);

        _idle.Moved();
        Assert.False(_idle.Hidden);
        Assert.Equal(2, _changes);
    }

    // The timer and the clock are two different counters, and a timer can come a few milliseconds before its time.
    private sealed class EarlyTimers : FakeTimeProvider
    {
        public TimeSpan Behind;
        public override long GetTimestamp() => base.GetTimestamp() - Behind.Ticks;
    }

    [Fact]
    public void A_timer_that_comes_a_little_early_still_hides()
    {
        var clock = new EarlyTimers();
        using var idle = new IdleHider(clock, TimeSpan.FromSeconds(3), work => work());
        clock.Behind = TimeSpan.FromMilliseconds(5);
        clock.Advance(TimeSpan.FromSeconds(3));
        Assert.False(idle.Hidden);
        clock.Advance(TimeSpan.FromMilliseconds(20));
        Assert.True(idle.Hidden);
    }

    [Fact]
    public void Every_movement_starts_the_three_seconds_again()
    {
        Wait(2);
        _idle.Moved();
        Wait(2.9);
        Assert.False(_idle.Hidden);
        Wait(0.1);
        Assert.True(_idle.Hidden);
    }

    [Fact]
    public void Never_hidden_while_held_and_three_seconds_after_the_release()
    {
        _idle.SetHeld(true);
        Wait(60);
        Assert.False(_idle.Hidden);

        _idle.SetHeld(false);
        Wait(2.9);
        Assert.False(_idle.Hidden);
        Wait(0.1);
        Assert.True(_idle.Hidden);
    }

    [Fact]
    public void Holding_shows_what_was_hidden()
    {
        Wait(3);
        _idle.SetHeld(true);
        Assert.False(_idle.Hidden);
    }

    [Fact]
    public void A_shaking_table_does_not_count_but_a_slow_hand_does()
    {
        _idle.MovedTo(new Point(100, 100));
        Wait(3);
        _idle.MovedTo(new Point(102, 100));
        _idle.MovedTo(new Point(100, 101));
        Assert.True(_idle.Hidden);

        _idle.MovedTo(new Point(103, 100)); // 3 px from where it last counted
        Assert.False(_idle.Hidden);
    }

    [Fact]
    public void Nothing_happens_after_it_was_disposed()
    {
        _idle.Dispose();
        Wait(10);
        _idle.Moved();
        Wait(10);
        Assert.False(_idle.Hidden);
        Assert.Equal(0, _changes);
    }
}
