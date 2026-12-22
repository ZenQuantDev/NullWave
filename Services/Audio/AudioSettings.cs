using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NullWave.Models;

namespace NullWave.Services;

/// <summary>
/// Pure audio-settings logic, testable without VLC: the LibVLC start options built from preferences and the
/// equalizer presets. Start options (ReplayGain) apply when the engine starts; the equalizer and the output
/// device apply live through <see cref="PlaybackService"/>.
/// </summary>
public static class AudioSettings
{
    public const int BandCount = 10; // VLC's equalizer: 60, 170, 310, 600 Hz, 1, 3, 6, 12, 14, 16 kHz
    public const float MaxDb = 20f;

    public static readonly string[] BandLabels = ["60", "170", "310", "600", "1k", "3k", "6k", "12k", "14k", "16k"];

    /// <summary>Preset id → band gains in dB. NullWave's own values; "Custom" means the saved bands.</summary>
    public static readonly IReadOnlyDictionary<string, float[]> Presets = new Dictionary<string, float[]>
    {
        ["Flat"]        = [0, 0, 0, 0, 0, 0, 0, 0, 0, 0],
        ["BassBoost"]   = [6, 5, 4, 2, 0, 0, 0, 0, 0, 0],
        ["TrebleBoost"] = [0, 0, 0, 0, 0, 2, 4, 5, 6, 6],
        ["Vocal"]       = [-2, -2, 0, 2, 4, 4, 3, 1, 0, -1],
        ["Rock"]        = [4, 3, -1, -2, -1, 1, 3, 4, 4, 4],
        ["Pop"]         = [-1, 1, 3, 4, 3, 0, -1, -1, -1, -1],
        ["Dance"]       = [5, 4, 1, 0, 0, -1, -2, -2, 0, 0],
        ["Classical"]   = [0, 0, 0, 0, 0, 0, -2, -3, -3, -4],
        ["Loudness"]    = [5, 3, 0, 0, -1, 0, 1, 3, 4, 4],
    };

    public static readonly string[] ReplayGainModes = ["Off", "Track", "Album"];

    /// <summary>The bands to use: the preset's, or the saved custom bands (padded/clamped to 10 values).</summary>
    public static float[] BandsFor(string preset, IReadOnlyList<float>? custom) =>
        Presets.TryGetValue(preset, out var bands)
            ? (float[])bands.Clone()
            : Enumerable.Range(0, BandCount).Select(i => Clamp(custom != null && i < custom.Count ? custom[i] : 0)).ToArray();

    /// <summary>VLC's equalizer module outputs preamp x (0.25 x input + bands): the 0.25 is -12 dB, which the module's own
    /// default preamp of +12 dB makes up for. A native equalizer starts at 0 dB, so a flat one plays 12 dB quieter.
    /// The preamp the user sees (0 = unchanged) is therefore sent to VLC raised by 12 dB, capped at +20.</summary>
    public const float VlcPreampOffsetDb = 12f;
    /// <summary>The highest preamp the user can ask for: above it VLC's own +20 dB limit is hit and the slider would do nothing.</summary>
    public const float MaxPreampDb = MaxDb - VlcPreampOffsetDb;
    /// <summary>The preamp value sent to VLC: the user's boost plus a fixed offset, never above the maximum.</summary>
    public static float VlcPreamp(float userDb) => Math.Min(MaxDb, VlcPreampOffsetDb + Clamp(userDb));

    /// <summary>Limits a decibel value to the allowed range; a non-finite value becomes 0.</summary>
    public static float Clamp(float db) => float.IsFinite(db) ? Math.Clamp(db, -MaxDb, MaxDb) : 0;

    /// <summary>Overlap used for near-gapless playback: long enough to hide the player start-up gap, too short to hear as a fade.</summary>
    public const double GaplessSeconds = 0.4;

    /// <summary>How long one song blends into the next: the crossfade length, else the short gapless overlap, else 0 (off).</summary>
    public static double TransitionSeconds(bool crossfade, int crossfadeSeconds, bool gapless) =>
        crossfade ? crossfadeSeconds : gapless ? GaplessSeconds : 0;

    /// <summary>What the Windows output drops at the end of a song (see <see cref="EngineArgs"/>); a change has to be over before it.</summary>
    public static readonly double EndLossSeconds = OperatingSystem.IsWindows() ? 0.25 : 0;

    /// <summary>True when the change to the next song starts now: silence at the end of this one counts as already over.</summary>
    public static bool IsTransitionDue(double remaining, double fadeSeconds, double tailSilence) => remaining <= fadeSeconds + tailSilence;

    /// <summary>True when the next track continues the same album (live albums, DJ mixes): crossfading there
    /// would cut into music that was meant to run on, so the tracks play back to back instead.</summary>
    public static bool ContinuesAlbum(string? album, int trackNumber, string? nextAlbum, int nextTrackNumber) =>
        !string.IsNullOrWhiteSpace(album) && trackNumber > 0
        && string.Equals(album.Trim(), nextAlbum?.Trim(), StringComparison.OrdinalIgnoreCase)
        && nextTrackNumber == trackNumber + 1;

    /// <summary>The audio settings in force: all defaults while the new audio features are held back, so a value
    /// saved by a dev build does not keep playing with no control to switch it off.</summary>
    public static Preferences Effective(Preferences saved) =>
        NullWave.Helpers.DevMode.ShowV07Features ? saved : new Preferences { ReplayGainMode = "Off" };

    /// <summary>LibVLC start options. DirectSound on Windows stays (picked for the two-player crossfade).</summary>
    public static string[] EngineArgs(Preferences p, bool windows)
    {
        var args = new List<string>();
        if (windows)
        {
            // The other outputs give both players one shared volume, which breaks the crossfade.
            args.Add("--aout=directsound");
            // DirectSound drops what is still buffered when a song ends: about 1 s with VLC's default of 1000 ms.
            // 200 ms showed no more dropouts than 1000 on a fully loaded CPU; about 0.25 s is still lost.
            args.Add("--file-caching=200");
        }
        args.Add("--no-video");
        args.Add("--quiet");
        var mode = p.ReplayGainMode?.ToLowerInvariant();
        if (mode is "track" or "album")
        {
            args.Add($"--audio-replay-gain-mode={mode}");
            args.Add("--audio-replay-gain-default=0"); // VLC's own -7 dB would quieten every untagged download
            args.Add("--audio-replay-gain-preamp=" + Math.Clamp(p.ReplayGainPreampDb, -6f, 6f).ToString(CultureInfo.InvariantCulture));
        }
        return args.ToArray();
    }
}
