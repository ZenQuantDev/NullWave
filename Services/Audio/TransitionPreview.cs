using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace NullWave.Services;

/// <summary>Makes a short file to hear a transition before it is saved.</summary>
public static class TransitionPreview
{
    /// <summary>How much is heard before and after the overlap.</summary>
    public const double AroundSeconds = 8;

    /// <summary>A temporary file with the end of the first song, the overlap and the start of the second one. Null when ffmpeg is missing or fails. The caller deletes it.</summary>
    // shortcut: the songs keep their own loudness, without volume levelling; add the gains if it sounds different from the player
    public static async Task<string?> MakeAsync(string fromFile, string toFile, Transition t, CancellationToken ct)
    {
        var overlap = t.FromEnd - t.Fade;
        var before = Math.Min(AroundSeconds, Math.Max(0, overlap.TotalSeconds));
        var fade = t.Fade.TotalSeconds;
        var file = Path.Combine(Path.GetTempPath(), "nullwave-listen-" + Guid.NewGuid().ToString("N") + ".wav");
        const string same = "aformat=sample_rates=48000:channel_layouts=stereo";
        // qsin on both sides is the equal-power curve of the player (FadeCurve).
        string[] args =
        [
            "-hide_banner", "-nostdin", "-y",
            "-ss", S(overlap.TotalSeconds - before), "-t", S(before + fade), "-i", fromFile,
            "-ss", S(t.ToStart.TotalSeconds), "-t", S(fade + AroundSeconds), "-i", toFile,
            "-filter_complex", $"[0:a:0]{same}[a];[1:a:0]{same}[b];[a][b]acrossfade=d={S(fade)}:c1=qsin:c2=qsin[out]", "-map", "[out]", file,
        ];
        return await TrackEditor.RunAsync(args, file, TimeSpan.FromMinutes(1), ct) ? file : null;
    }

    private static string S(double seconds) => FormattableString.Invariant($"{seconds:0.###}");
}
