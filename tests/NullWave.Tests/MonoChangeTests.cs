using LibVLCSharp.Shared;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class MonoChangeTests
{
    private const AudioOutputChannel Mono = (AudioOutputChannel)7;

    [Theory]
    [InlineData(0, true)]    // no audio output yet
    [InlineData(-1, true)]   // libvlc error
    [InlineData(0, false)]
    public void Nothing_is_set_before_the_player_has_an_output(int current, bool wantMono)
        => Assert.False(PlaybackService.NeedsMonoChange((AudioOutputChannel)current, wantMono));

    [Fact]
    public void A_stereo_output_is_changed_only_when_mono_is_wanted()
    {
        Assert.True(PlaybackService.NeedsMonoChange(AudioOutputChannel.Stereo, wantMono: true));
        Assert.False(PlaybackService.NeedsMonoChange(AudioOutputChannel.Stereo, wantMono: false));
    }

    [Fact]
    public void A_mono_output_is_changed_only_when_mono_is_not_wanted()
    {
        Assert.False(PlaybackService.NeedsMonoChange(Mono, wantMono: true));
        Assert.True(PlaybackService.NeedsMonoChange(Mono, wantMono: false));
    }
}
