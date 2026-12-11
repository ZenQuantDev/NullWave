using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class HiddenFeatureTests
{
    [Fact]
    public void Only_the_built_in_lyrics_plugin_loses_its_row()
    {
        DevMode.ShowV07Features = false;
        var lrclib = new NullWave.Plugins.Contracts.PluginManifest("lrclib", "LRCLIB", "N", "1.0.0", "d",
            [NullWave.Plugins.Contracts.ProviderKind.Lyrics], false, NullWave.Plugins.Contracts.PluginAvailability.Installed);

        Assert.True(DevMode.IsHidden(lrclib));
        Assert.False(DevMode.IsHidden(lrclib with { Id = "someone.lyrics" }));
    }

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
