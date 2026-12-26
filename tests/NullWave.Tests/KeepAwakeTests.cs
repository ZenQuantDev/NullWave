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
        var awake = new KeepAwake((system, _) => calls.Add(system));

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

    [Fact]
    public void The_screen_stays_on_only_while_the_page_is_open_and_music_plays()
    {
        var calls = new List<(bool, bool)>();
        var awake = new KeepAwake((system, screen) => calls.Add((system, screen)));

        awake.Update(false, PlaybackState.Playing);               // switch off, page closed
        awake.Update(false, PlaybackState.Playing, screen: true); // page open
        awake.Update(false, PlaybackState.Paused, screen: true);
        awake.Update(true, PlaybackState.Playing);                // only the existing switch
        awake.Update(true, PlaybackState.Playing, screen: true);  // the page opens during the song
        awake.Update(true, PlaybackState.Playing);                // and closes

        Assert.Equal([(true, true), (false, false), (true, false), (true, true), (true, false)], calls);
    }
}
