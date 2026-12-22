using System.Collections.Generic;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class KeepAwakeTests
{
    [Fact]
    public void Holds_only_while_playing_with_the_switch_on_and_asks_once_per_change()
    {
        var calls = new List<bool>();
        var awake = new KeepAwake(calls.Add);

        awake.Update(false, PlaybackState.Playing);
        Assert.Empty(calls);
        awake.Update(true, PlaybackState.Playing); // switched on during a song
        awake.Update(true, PlaybackState.Playing);
        awake.Update(true, PlaybackState.Paused);
        awake.Update(true, PlaybackState.Stopped);
        awake.Update(true, PlaybackState.Playing);
        awake.Update(false, PlaybackState.Playing); // switched off during a song

        Assert.Equal([true, false, true, false], calls);
    }
}
