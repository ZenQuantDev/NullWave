using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Extensions.Time.Testing;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")] // DevMode is shared
public sealed class VoiceDuckerTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("nw-duck-").FullName;
    private readonly PlaybackService _player = new(engineFactory: () => throw new InvalidOperationException("no vlc here"), uiPost: a => a());
    private readonly PreferencesService _prefs;
    private readonly FakeTimeProvider _clock = new();
    private readonly VoiceDucker _ducker;
    private readonly bool _shown = DevMode.ShowFutureFeatures;
    private float _peak;
    private int _reads;
    private bool _broken;

    public VoiceDuckerTests()
    {
        DevMode.ShowFutureFeatures = true;
        _prefs = new PreferencesService(Path.Combine(_dir, "prefs.json"));
        _prefs.Update(p => { p.DuckForVoice = true; p.DuckApps = ["discord"]; });
        _ducker = new VoiceDucker(new Levels(this), _player, _prefs, _clock);
        _player.Volume = 0.8f;
    }

    private sealed class Levels(VoiceDuckerTests test) : IAppSoundLevels
    {
        public IReadOnlyList<string> Apps() => ["discord"];
        public float Peak(IReadOnlySet<string> apps) => test.Peak(apps);
        public void Dispose() { }
    }

    private float Peak(IReadOnlySet<string> apps)
    {
        _reads++;
        if (_broken) throw new IOException("the device is gone");
        return apps.Contains("discord") ? _peak : 0;
    }

    public void Dispose()
    {
        DevMode.ShowFutureFeatures = _shown;
        _ducker.Dispose();
        _player.Dispose();
        try { Directory.Delete(_dir, true); } catch { }
    }

    private void Wait(int ms) { for (var t = 0; t < ms; t += 100) _clock.Advance(TimeSpan.FromMilliseconds(100)); }

    [Fact]
    public void The_factor_does_not_touch_the_volume_of_the_person()
    {
        Assert.Equal((1f, 80), (_player.Duck, _player.Effective));
        _player.Duck = 0.3f;
        Assert.Equal((0.8f, 24), (_player.Volume, _player.Effective));
        _player.Volume = 0.5f;
        Assert.Equal((0.5f, 15), (_player.Volume, _player.Effective));
        _player.Duck = 0;
        Assert.Equal(0.1f, _player.Duck);
        _player.Duck = 5;
        Assert.Equal(1f, _player.Duck);
    }

    [Fact]
    public void Talking_lowers_the_music_and_silence_brings_it_back()
    {
        _ducker.Update(PlaybackState.Playing);
        _peak = 0.5f;
        Wait(1000);
        Assert.Equal(0.3f, _player.Duck, 2);
        _peak = 0;
        Wait(3000);
        Assert.Equal(1f, _player.Duck);
    }

    [Theory]
    [InlineData("paused")]
    [InlineData("off")]
    [InlineData("no app")]
    [InlineData("hidden")]
    public void Without_a_reason_nothing_is_read(string why)
    {
        if (why == "off") _prefs.Update(p => p.DuckForVoice = false);
        if (why == "no app") _prefs.Update(p => p.DuckApps = []);
        if (why == "hidden") DevMode.ShowFutureFeatures = false;
        _ducker.Update(why == "paused" ? PlaybackState.Paused : PlaybackState.Playing);
        Wait(2000);
        Assert.Equal(0, _reads);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Stopping_while_lowered_brings_the_music_back_at_once(bool pause)
    {
        _ducker.Update(PlaybackState.Playing);
        _peak = 0.5f;
        Wait(1000);
        if (!pause) _prefs.Update(p => p.DuckForVoice = false);
        _ducker.Update(pause ? PlaybackState.Paused : PlaybackState.Playing);
        Assert.Equal(1f, _player.Duck);
        var reads = _reads;
        Wait(1000);
        Assert.Equal((reads, 1f), (_reads, _player.Duck));
    }

    [Theory]
    [InlineData(500, 0.3f)]
    [InlineData(5000, 1f)]
    public void The_next_song_starts_as_quiet_as_the_last_one_ended(int gap, float expected)
    {
        _ducker.Update(PlaybackState.Playing);
        _peak = 0.5f;
        Wait(1000);
        _ducker.Update(PlaybackState.Stopped);
        var reads = _reads;
        Wait(gap);
        Assert.Equal(reads, _reads);
        _ducker.Update(PlaybackState.Playing);
        Assert.Equal(expected, _player.Duck, 2);
    }

    [Fact]
    public void Switched_off_between_two_songs_the_next_one_has_full_volume()
    {
        _ducker.Update(PlaybackState.Playing);
        _peak = 0.5f;
        Wait(1000);
        _ducker.Update(PlaybackState.Stopped);
        _prefs.Update(p => p.DuckForVoice = false);
        _ducker.Update(PlaybackState.Playing);
        Assert.Equal(1f, _player.Duck);
    }

    [Fact]
    public void A_device_that_goes_away_brings_the_music_back_and_is_tried_later()
    {
        _ducker.Update(PlaybackState.Playing);
        _peak = 0.5f;
        Wait(1000);
        _broken = true;
        Wait(100);
        Assert.Equal(1f, _player.Duck);
        var reads = _reads;
        Wait(4800);
        Assert.Equal(reads, _reads);
        _broken = false;
        Wait(1500);
        Assert.Equal(0.3f, _player.Duck, 2);
    }

    [Fact]
    public void Another_app_can_be_chosen_while_it_runs()
    {
        _ducker.Update(PlaybackState.Playing);
        _peak = 0.5f;
        _prefs.Update(p => p.DuckApps = ["zoom"]);
        Wait(1000);
        Assert.Equal(1f, _player.Duck);
        _prefs.Update(p => p.DuckApps = ["zoom", "discord"]);
        Wait(1000);
        Assert.Equal(0.3f, _player.Duck, 2);
    }
}
