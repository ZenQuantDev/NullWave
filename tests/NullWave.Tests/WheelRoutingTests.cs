using NullWave.Helpers.Attached;
using Xunit;

namespace NullWave.Tests;

public class WheelRoutingTests
{
    [Theory]
    [InlineData(0, 300, -120, true)]    // top of a long dropdown, wheel down: it scrolls
    [InlineData(0, 300, 120, false)]    // already at the top, wheel up: pass it on
    [InlineData(300, 300, -120, false)] // already at the bottom, wheel down: pass it on
    [InlineData(150, 300, 120, true)]
    [InlineData(0, 0, -120, false)]     // short dropdown with nothing to scroll
    public void A_list_takes_the_wheel_only_when_it_can_move_that_way(double offset, double maxY, double delta, bool expected)
        => Assert.Equal(expected, SmoothScrollBehavior.CanMove(offset, maxY, delta));
}
