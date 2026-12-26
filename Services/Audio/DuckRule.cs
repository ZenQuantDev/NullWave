using System;

namespace NullWave.Services;

/// <summary>Loudness of the chosen apps in, factor for the music out (1 = untouched). No clock and no Windows in here.</summary>
/// <param name="limit">Louder than this (0 to 1) is talking. A first guess, not measured in a real call yet.</param>
/// <param name="low">The factor while somebody talks.</param>
public sealed class DuckRule(float limit = 0.02f, float low = 0.3f)
{
    private static readonly TimeSpan Click = TimeSpan.FromMilliseconds(150), WordGap = TimeSpan.FromMilliseconds(300), Silence = TimeSpan.FromSeconds(1.5),
        Down = TimeSpan.FromMilliseconds(200), Up = TimeSpan.FromMilliseconds(800);

    private float _factor = 1;
    private TimeSpan? _last, _loudSince;
    private TimeSpan _lastLoud;
    private bool _talking;

    public float Next(float peak, TimeSpan now)
    {
        var passed = now - (_last ?? now);
        _last = now;
        if (peak > limit)
        {
            if (_loudSince == null || now - _lastLoud > WordGap) _loudSince = now;
            _lastLoud = now;
            if (now - _loudSince >= Click) _talking = true; // one key press or a join sound is shorter
        }
        else if (now - _lastLoud >= Silence) _talking = false;

        var step = (float)(passed / (_talking ? Down : Up)) * (1 - low);
        return _factor = _talking ? Math.Max(low, _factor - step) : Math.Min(1, _factor + step);
    }

    public void Reset() => (_factor, _last, _loudSince, _talking) = (1, null, null, false);
}
