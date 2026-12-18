using System;

namespace NullWave.Services;

/// <summary>
/// Volume fade shapes. Ease(p) is how far the volume has moved from start to end at progress p (0..1).
/// Quadratic suits pause/resume fades. EqualPower is for crossfades: the outgoing gain is cos(p·π/2) and the
/// incoming sin(p·π/2), so their squares (the loudness) always sum to 1 and the middle does not dip by 3 dB.
/// </summary>
public static class FadeCurve
{
    /// <summary>Fade volume for a progress from 0 to 1: a quadratic curve, or an equal-power sine/cosine curve when requested (keeps loudness steady in a crossfade).</summary>
    public static float Ease(float progress, bool fadingIn, bool equalPower)
    {
        var p = Math.Clamp(progress, 0f, 1f);
        if (!equalPower) return p * p;
        var angle = p * MathF.PI / 2;
        return fadingIn ? MathF.Sin(angle) : 1 - MathF.Cos(angle);
    }
}
