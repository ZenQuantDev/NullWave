using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class HiddenFeatureTests
{
    [Fact]
    public void Held_back_audio_settings_do_not_reach_the_engine()
    {
        var saved = new Preferences { ReplayGainMode = "Track", MonoAudio = true, EqualizerEnabled = true, AudioOutputDevice = "x" };
        DevMode.ShowV07Features = false; // also when the shell sets NULLWAVE_DEV

        var used = AudioSettings.Effective(saved);

        Assert.Equal(new[] { "--no-video", "--quiet" }, AudioSettings.EngineArgs(used, windows: false));
        Assert.False(used.EqualizerEnabled);
        Assert.Empty(used.AudioOutputDevice);
    }
}
