using NullWave.ViewModels;
using Xunit;

namespace NullWave.Tests;

public class HeardTimeTests
{
    [Theory]
    [InlineData(-1f, 0.5f, 200, 0)]        // first report: only a starting point
    [InlineData(0.100f, 0.101f, 200, 0.2)] // normal playback
    [InlineData(0.1f, 0.9f, 200, 0)]       // seek forward, or an audiobook resuming
    [InlineData(0.9f, 0.1f, 200, 0)]       // seek back
    [InlineData(0.1f, 0.2f, 0, 0)]         // length unknown
    public void Only_small_forward_steps_count_as_listening(float from, float to, double duration, double expected)
        => Assert.Equal(expected, PlayerViewModel.HeardStep(from, to, duration), precision: 3);
}
