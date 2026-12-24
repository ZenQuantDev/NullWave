using System;
using System.Buffers.Binary;
using System.IO;

namespace NullWave.Helpers.Audio;

/// <summary>
/// Length of an MP3 from the Xing/Info frame count. TagLib divides the file size by the bitrate of the first frame
/// instead, and the first frame is the Info frame, which some encoders (ffmpeg's mono 64 kbps for one) give a lower
/// bitrate than the audio: the length then reads about 15 % too long, or double (64 instead of 128 kbps, FFmpeg 8 and later).
/// </summary>
public static class Mp3Header
{
    /// <summary>The length of a song file: TagLib's, corrected for an MP3.</summary>
    public static TimeSpan Length(string path, TimeSpan tagLib) =>
        path.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) ? Prefer(tagLib, LengthFromFrameCount(path, out var whole), whole) : tagLib;

    /// <summary>The length the Xing or Info frame states, or null when the file has none or it cannot be read.
    /// <paramref name="whole"/>: the frame also states the size, and the file has it, so nothing was joined on or cut off.</summary>
    internal static TimeSpan? LengthFromFrameCount(string path, out bool whole)
    {
        whole = false;
        try
        {
            using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var buf = new byte[16384];
            var start = AudioStart(buf.AsSpan(0, f.Read(buf, 0, 10)));
            f.Position = start; // a cover in the tag can be larger than the buffer
            return LengthFromFrameCount(buf.AsSpan(0, f.Read(buf, 0, buf.Length)), f.Length - start, out whole);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    // Where the audio starts: after the ID3 tag, if there is one.
    private static int AudioStart(ReadOnlySpan<byte> d) => d.Length >= 10 && d[0] == 'I' && d[1] == 'D' && d[2] == '3'
        ? 10 + ((d[6] & 0x7F) << 21 | (d[7] & 0x7F) << 14 | (d[8] & 0x7F) << 7 | (d[9] & 0x7F)) : 0;

    /// <summary>The same for the first bytes of a file: skips the ID3 tag, reads the first frame header, then the frame count.
    /// <paramref name="audioSize"/> is the size of the file without the ID3 tag.</summary>
    internal static TimeSpan? LengthFromFrameCount(ReadOnlySpan<byte> d, long audioSize, out bool whole)
    {
        whole = false;
        var start = AudioStart(d);
        // The first frame must follow at once; anything else (junk, a second tag) is left to TagLib.
        if (start + 4 > d.Length || d[start] != 0xFF || (d[start + 1] & 0xE0) != 0xE0) return null;
        int version = (d[start + 1] >> 3) & 3, layer = (d[start + 1] >> 1) & 3, sr = (d[start + 2] >> 2) & 3;
        if (version == 1 || layer != 1 || sr == 3) return null; // reserved version, not Layer III, bad sample rate
        var mpeg1 = version == 3;
        int[] rates = version switch { 3 => [44100, 48000, 32000], 2 => [22050, 24000, 16000], _ => [11025, 12000, 8000] };
        var mono = ((d[start + 3] >> 6) & 3) == 3;
        var sideInfo = mpeg1 ? (mono ? 17 : 32) : (mono ? 9 : 17);
        var tag = start + 4 + ((d[start + 1] & 1) == 0 ? 2 : 0) + sideInfo; // 2 CRC bytes when the protection bit is 0
        if (tag + 12 > d.Length) return null;
        var kind = d.Slice(tag, 4);
        if (!(kind.SequenceEqual("Xing"u8) || kind.SequenceEqual("Info"u8))) return null;
        if ((d[tag + 7] & 1) == 0) return null; // the frame count field is not present
        long frames = BinaryPrimitives.ReadUInt32BigEndian(d[(tag + 8)..]);
        if (frames <= 0) return null;
        if ((d[tag + 7] & 2) != 0 && tag + 16 <= d.Length) // the byte count is present
        {
            long stated = BinaryPrimitives.ReadUInt32BigEndian(d[(tag + 12)..]);
            whole = Math.Abs(audioSize - stated) <= Math.Max(128, stated / 100); // 128: an old ID3 tag at the end
        }
        return TimeSpan.FromSeconds(frames * (mpeg1 ? 1152.0 : 576.0) / rates[sr]);
    }

    /// <summary>The stated length when the file is whole or the length is plausible next to TagLib's (within 40 %), else TagLib's.</summary>
    internal static TimeSpan Prefer(TimeSpan tagLib, TimeSpan? fromFrames, bool whole = false)
        => fromFrames is { } f && f > TimeSpan.Zero && (whole || tagLib <= TimeSpan.Zero || Math.Abs(f.TotalSeconds - tagLib.TotalSeconds) <= tagLib.TotalSeconds * 0.4) ? f : tagLib;
}
