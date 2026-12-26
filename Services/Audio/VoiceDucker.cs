using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NullWave.Helpers;
using NullWave.Models;
using Serilog;

namespace NullWave.Services;

/// <summary>How loud other apps are. Names are exe names without path and ending, in lower case ("discord").</summary>
public interface IAppSoundLevels : IDisposable
{
    /// <summary>The apps that have a sound channel open now.</summary>
    IReadOnlyList<string> Apps();
    /// <summary>The loudest of the given apps, 0 to 1.</summary>
    float Peak(IReadOnlySet<string> apps);
}

/// <summary>Lowers the music while a chosen app (Discord) makes sound. Ten readings a second, and only while music plays, the switch is on and an app is chosen.</summary>
public sealed class VoiceDucker(IAppSoundLevels levels, PlaybackService player, PreferencesService prefs, TimeProvider clock) : IDisposable
{
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(100), AfterError = TimeSpan.FromSeconds(5), BetweenSongs = TimeSpan.FromSeconds(2);

    private readonly object _lock = new();
    private readonly DuckRule _rule = new();
    private readonly long _start = clock.GetTimestamp();
    private ITimer? _timer;
    private TimeSpan _notBefore, _stopped;

    /// <summary>To be called when the player's state or the settings change.</summary>
    public void Update(PlaybackState state)
    {
        lock (_lock)
        {
            var wanted = DevMode.ShowFutureFeatures && prefs.Current is { DuckForVoice: true, DuckApps.Count: > 0 };
            if (!wanted) { Stop(); return; }
            var on = state == PlaybackState.Playing;
            if (on == (_timer != null)) return;
            var now = clock.GetElapsedTime(_start);
            if (on)
            {
                if (now - _stopped > BetweenSongs) BringBack();
                _timer = clock.CreateTimer(_ => Read(), null, Pause, Pause);
            }
            else if (state == PlaybackState.Stopped)
            {
                // Perhaps the next song follows: it must not start at full volume while somebody talks.
                _stopped = now;
                _timer?.Dispose();
                _timer = null;
            }
            else Stop();
        }
    }

    public void Dispose()
    {
        lock (_lock) Stop();
        levels.Dispose();
    }

    private void Stop()
    {
        _timer?.Dispose();
        _timer = null;
        BringBack();
    }

    private void BringBack()
    {
        _rule.Reset();
        player.Duck = 1;
    }

    private void Read()
    {
        if (!Monitor.TryEnter(_lock)) return; // the reading before is still running
        try
        {
            var now = clock.GetElapsedTime(_start);
            if (_timer == null || now < _notBefore) return;
            try
            {
                var before = player.Duck;
                var factor = _rule.Next(levels.Peak(prefs.Current.DuckApps.ToHashSet()), now);
                if (factor == before) return;
                player.Duck = factor;
                if (before == 1) Log.Debug("[Voice] Somebody talks: the music goes down");
                else if (factor == 1) Log.Debug("[Voice] Quiet again: the music is back");
            }
            catch (Exception ex)
            {
                // The sound device was unplugged or the PC slept.
                Log.Debug("[Voice] Could not read the levels: {Error}", ex.GetType().Name);
                _notBefore = now + AfterError;
                BringBack();
            }
        }
        finally { Monitor.Exit(_lock); }
    }
}
