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
        Assert.Equal(new[] { "--aout=directsound", "--file-caching=200", "--no-video", "--quiet", "--audio-replay-gain-mode=track",
            "--audio-replay-gain-default=0", "--audio-replay-gain-preamp=0" }, AudioSettings.EngineArgs(new Preferences(), windows: true));
        Assert.Equal(new[] { "--no-video", "--quiet" },
            AudioSettings.EngineArgs(new Preferences { ReplayGainMode = "Off" }, windows: false));
    }

    [Fact]
    public void ReplayGain_becomes_start_options_and_mono_does_not()
    {
        var args = AudioSettings.EngineArgs(new Preferences { ReplayGainMode = "Album", ReplayGainPreampDb = 9.5f, MonoAudio = true }, windows: false);
        Assert.Contains("--audio-replay-gain-mode=album", args);
        Assert.Contains("--audio-replay-gain-preamp=6", args); // clamped to +6
        Assert.DoesNotContain(args, a => a.Contains("mono")); // mono is set on the players: the audio filter never loaded
    }

    [Fact]
    public void The_top_of_the_preamp_slider_is_the_last_value_that_changes_the_sound() =>
        Assert.True(AudioSettings.VlcPreamp(AudioSettings.MaxPreampDb) < AudioSettings.MaxDb + 0.01f
            && AudioSettings.VlcPreamp(AudioSettings.MaxPreampDb - 1) < AudioSettings.VlcPreamp(AudioSettings.MaxPreampDb));

    [Theory]
    [InlineData(0f, 12f)]      // the shown 0 dB is VLC's +12 dB: a flat equalizer keeps the level
    [InlineData(-6f, 6f)]
    [InlineData(5f, 17f)]
    [InlineData(10f, 20f)]     // capped at +20 dB
    [InlineData(99f, 20f)]
    [InlineData(-99f, -8f)]    // the user value is clamped to -20 first
    [InlineData(float.NaN, 12f)]
    public void Vlc_preamp_adds_the_twelve_decibels_the_equalizer_takes_off(float user, float expected) =>
        Assert.Equal(expected, AudioSettings.VlcPreamp(user));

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
