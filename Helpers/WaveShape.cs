using System;

namespace NullWave.Helpers;

/// <summary>
/// The moving shape of NullWave's seek bar: three waves with uneven heights and distances that lie flat while paused. Only the
/// numbers, so that the main window (WaveSeekBar) and the small taskbar program (WPF, this file is linked there) draw the same.
/// </summary>
public sealed class WaveShape
{
    public const double BaseHeight = 5.0;   // slim flat band
    public const double MaxAmp = 7.5;       // crest rise above the band
    public const double EchoAmpMult = 1.50; // back-wave crests hover above front
    public const double EchoAlpha = 0.45;   // visible on dark themes
    public const double EchoPhaseOff = 1.25;

    // --- Wave components: 3 carriers + AM envelope + FM wobble => organic ---
    // v7: shorter carriers => ~3 visible humps at half played, ~5 at full,
    // ~2 on short spans. Still broad enough to read as a ribbon, not a zigzag.
    private const double L1 = 62.0,  L2 = 38.0,  L3 = 98.0;           // carrier wavelengths
    private const double L4 = 155.0, L5 = 128.0;                      // FM / AM modulators
    private const double S1 = 0.34,  S2 = 0.60,  S3 = 0.23;           // drift speeds (cycles/s)
    private const double S4 = 0.14,  S5 = 0.09;
    private const double W1 = 0.55,  W2 = 0.25,  W3 = 0.20;

    private double _p1, _p2, _p3, _p4, _p5; // how far each wave has moved, as an angle

    /// <summary>How high the wave is now: 0 while paused, up to MaxAmp while playing.</summary>
    public double Amp { get; private set; }

    /// <summary>Flat at once, without the slow way down of a pause.</summary>
    public void Flatten() => Amp = 0;

    /// <summary>Moves on by this many seconds. False: it is flat and still, nothing has to be drawn again.</summary>
    public bool Advance(double seconds, bool playing)
    {
        if (playing)
        {
            _p1 = (_p1 + seconds * Math.PI * 2 * S1) % (Math.PI * 2);
            _p2 = (_p2 + seconds * Math.PI * 2 * S2) % (Math.PI * 2);
            _p3 = (_p3 + seconds * Math.PI * 2 * S3) % (Math.PI * 2);
            _p4 = (_p4 + seconds * Math.PI * 2 * S4) % (Math.PI * 2);
            _p5 = (_p5 + seconds * Math.PI * 2 * S5) % (Math.PI * 2);
        }
        Amp += ((playing ? MaxAmp : 0.0) - Amp) * Math.Min(1, seconds * (playing ? 6 : 8)); // ~0.35s flatten on pause
        if (playing || Amp >= 0.02) return true;
        Amp = 0;
        return false;
    }

    /// <summary>
    /// The line of the taskbar player glides by itself between two messages. It keeps its place while it is at most one and a half steps
    /// (see TaskbarPlayer.Line) away from what NullWave said, else it jumps there.
    /// </summary>
    public static double Follow(double shown, double told, double seconds) => Math.Abs(shown - told) <= 1.5 / Math.Max(150, seconds) ? shown : told;

    /// <summary>Crest height (0..amp) at x: 3 carriers, FM-wobbled spacing, AM-varied heights.</summary>
    public double Height(double x, double amp, double phOff, double wavelengthScale)
    {
        double fm = 0.45 * Math.Sin(2 * Math.PI * x / (L4 * wavelengthScale) + _p4 + phOff * 0.5);
        double n = W1 * Math.Sin(2 * Math.PI * x / (L1 * wavelengthScale) + _p1 + phOff + fm)
                 + W2 * Math.Sin(2 * Math.PI * x / (L2 * wavelengthScale) + _p2 + phOff * 1.7 + fm * 0.6)
                 + W3 * Math.Sin(2 * Math.PI * x / (L3 * wavelengthScale) + _p3 + phOff * 0.6);
        // AM floor raised to 0.40 so "suppressed" crests stay visible as short humps
        double am = 0.70 + 0.30 * Math.Sin(2 * Math.PI * x / (L5 * wavelengthScale) + _p5 + phOff * 1.3);
        double s = 0.5 + 0.5 * n;
        return amp * am * Math.Pow(s, 1.1);
    }
}