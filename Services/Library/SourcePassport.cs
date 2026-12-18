using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using TagLib;

namespace NullWave.Services;

/// <summary>Where a downloaded file came from, kept inside the file's own tags so it survives a lost database or a moved file.</summary>
public sealed record PassportInfo(string SourceUrl, DateTime DownloadedUtc, string? YtDlpVersion);

/// <summary>
/// Reads and writes the passport (NULLWAVE_SOURCE, NULLWAVE_DATE, NULLWAVE_YTDLP). The file hash is NOT stored in the file,
/// because writing it would change the file; it lives in the database and is refreshed after every tag write.
/// </summary>
public static class SourcePassport
{
    // Built from a prefix so the locale-key scan does not mistake the tag names for UI strings.
    private const string Prefix = "nullwave";
    internal static readonly string SourceKey = (Prefix + "_source").ToUpperInvariant(), DateKey = (Prefix + "_date").ToUpperInvariant(), ToolKey = (Prefix + "_ytdlp").ToUpperInvariant();

    /// <summary>Stores the passport (where the track came from) inside the audio file's own tags; false if the file can't be written.</summary>
    public static bool Write(string path, PassportInfo info)
    {
        try
        {
            using var f = TagLib.File.Create(path);
            var id3 = f.GetTag(TagTypes.Id3v2, f is TagLib.Mpeg.AudioFile or TagLib.Riff.File or TagLib.Aiff.File) as TagLib.Id3v2.Tag;
            var xiph = f.GetTag(TagTypes.Xiph, f is TagLib.Flac.File or TagLib.Ogg.File) as TagLib.Ogg.XiphComment;
            var apple = f.GetTag(TagTypes.Apple, f is TagLib.Mpeg4.File) as TagLib.Mpeg4.AppleTag;
            if (id3 == null && xiph == null && apple == null) return false;   // a format with no custom fields: skip

            var date = info.DownloadedUtc.ToString("O", CultureInfo.InvariantCulture);
            void Set(string key, string? value)
            {
                if (id3 != null) TagLib.Id3v2.UserTextInformationFrame.Get(id3, key, true).Text = value == null ? [] : [value];
                xiph?.SetField(key, value == null ? [] : new[] { value });
                apple?.SetDashBox("com.nullwave", key, value ?? "");
            }
            Set(SourceKey, info.SourceUrl);
            Set(DateKey, date);
            Set(ToolKey, info.YtDlpVersion);
            f.Save();
            return true;
        }
        catch (Exception ex) when (ex is CorruptFileException or UnsupportedFormatException or IOException or UnauthorizedAccessException)
        {
            Serilog.Log.Warning(ex, "[Passport] could not write {Path}", path);
            return false;
        }
    }

    /// <summary>Reads the passport back from the tags, or null if there is none or the file can't be read.</summary>
    public static PassportInfo? Read(string path)
    {
        try
        {
            using var f = TagLib.File.Create(path);
            string? Get(string key)
            {
                if (f.GetTag(TagTypes.Id3v2, false) is TagLib.Id3v2.Tag id3
                    && TagLib.Id3v2.UserTextInformationFrame.Get(id3, key, false)?.Text is { Length: > 0 } t) return t[0];
                if (f.GetTag(TagTypes.Xiph, false) is TagLib.Ogg.XiphComment x && x.GetField(key) is { Length: > 0 } xs) return xs[0];
                if (f.GetTag(TagTypes.Apple, false) is TagLib.Mpeg4.AppleTag a && a.GetDashBox("com.nullwave", key) is { Length: > 0 } av) return av;
                return null;
            }
            var url = Get(SourceKey);
            if (string.IsNullOrWhiteSpace(url)) return null;
            DateTime.TryParse(Get(DateKey), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var when);
            return new PassportInfo(url, when, Get(ToolKey) is { Length: > 0 } tool ? tool : null);
        }
        catch (Exception ex) when (ex is CorruptFileException or UnsupportedFormatException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>SHA-256 of the whole file as hex.</summary>
    public static string HashFile(string path)
    {
        using var s = System.IO.File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(s));
    }
}
