using System.Linq;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class AudioSettingsTests
{
    [Fact]
    public void Default_options_use_track_gain_and_leave_untagged_files_alone()
    {
        Assert.Equal(new[] { "--aout=directsound", "--no-video", "--quiet", "--audio-replay-gain-mode=track",
            "--audio-replay-gain-default=0", "--audio-replay-gain-preamp=0" }, AudioSettings.EngineArgs(new Preferences(), windows: true));
        Assert.Equal(new[] { "--no-video", "--quiet" },
            AudioSettings.EngineArgs(new Preferences { ReplayGainMode = "Off" }, windows: false));
    }

    [Fact]
    public void ReplayGain_and_mono_become_start_options()
    {
        var args = AudioSettings.EngineArgs(new Preferences { ReplayGainMode = "Album", ReplayGainPreampDb = 9.5f, MonoAudio = true }, windows: false);
        Assert.Contains("--audio-replay-gain-mode=album", args);
        Assert.Contains("--audio-replay-gain-preamp=6", args); // clamped to +6
        Assert.Contains("--audio-filter=mono", args);
    }

    [Fact]
    public void Presets_have_ten_bands_and_custom_bands_are_padded_and_clamped()
    {
        Assert.All(AudioSettings.Presets.Values, bands => Assert.Equal(AudioSettings.BandCount, bands.Length));
        Assert.Equal(AudioSettings.BandCount, AudioSettings.BandLabels.Length);
        var custom = AudioSettings.BandsFor("Custom", new[] { 30f, float.NaN, -3f });
        Assert.Equal(new[] { 20f, 0f, -3f }, custom.Take(3));
        Assert.Equal(AudioSettings.BandCount, custom.Length);
        Assert.Equal(AudioSettings.Presets["Rock"], AudioSettings.BandsFor("Rock", null));
    }

    [Theory]
    [InlineData("Live at Leeds", 3, "live at leeds ", 4, true)]
    [InlineData("Live at Leeds", 3, "Live at Leeds", 5, false)]  // a jump: not a continuation
    [InlineData("Live at Leeds", 3, "Other", 4, false)]
    [InlineData("", 3, "", 4, false)]                           // no album tag
    [InlineData("Album", 0, "Album", 1, false)]                 // no track numbers
    public void Only_the_next_track_of_the_same_album_skips_the_crossfade(string album, int n, string next, int nextN, bool expected) =>
        Assert.Equal(expected, AudioSettings.ContinuesAlbum(album, n, next, nextN));
}
