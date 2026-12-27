using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using NullWave.Helpers;
using Serilog;

namespace NullWave.Services;

/// <summary>
/// What a library backup needs beside the database: settings, profile, badges, shortcuts, profile pictures and
/// hand-picked covers, in "&lt;backup&gt;.settings.zip" next to the .db. Saved keys are never included.
/// </summary>
public static class SettingsSnapshot
{
    private const string Staged = "settings.restoring.zip";
    // What one file of a backup may unpack to. Pictures are the person's own and can be large; the rest is small.
    private const long MaxEntryBytes = 100 * 1024 * 1024, MaxPictureBytes = 2048L * 1024 * 1024;
    private static readonly string[] Files = ["prefs.json", "profile.json", "badges.json", "keymap.json", "avatar.png"];

    /// <summary>The settings snapshot zip that belongs to a database backup file.</summary>
    public static string PathFor(string databaseFile) => Path.ChangeExtension(databaseFile, ".settings.zip");

    /// <summary>False when the copy failed; a data folder with nothing to copy is not a failure.</summary>
    public static bool Write(string dataDir, string zipPath)
    {
        var temp = zipPath + ".tmp";
        try
        {
            var names = Files.Where(n => File.Exists(Path.Combine(dataDir, n)))
                .Concat(Under(dataDir, "profile-assets")).Concat(Under(dataDir, "art"))
                .Where(IsAllowed).ToList();
            if (names.Count == 0) return true;
            File.Delete(temp);
            using (var zip = ZipFile.Open(temp, ZipArchiveMode.Create))
                foreach (var name in names) zip.CreateEntryFromFile(Path.Combine(dataDir, name), name,
                    name.Contains('/') ? CompressionLevel.NoCompression : CompressionLevel.Optimal); // pictures do not get smaller
            File.Move(temp, zipPath, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warning(ex, "[SettingsSnapshot] Could not copy the settings to {Zip}", zipPath);
            return false;
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    /// <summary>Keeps the settings that belong to a chosen backup until the next start; the app still holds the live ones.</summary>
    public static void Stage(string? backupDatabase, string dataDir)
    {
        var staged = Path.Combine(dataDir, Staged);
        var source = backupDatabase == null ? null : PathFor(backupDatabase);
        if (source != null && File.Exists(source))
        {
            File.Copy(source, staged, overwrite: true);
            File.SetAttributes(staged, FileAttributes.Normal); // a copy from a disc arrives read-only
        }
        else File.Delete(staged);
    }

    /// <summary>Renames the copy made by <see cref="ApplyPending"/> to sit beside the library it belongs to.</summary>
    public static void PairWith(string replacedDatabase)
    {
        // A zip that already has its library beside it belongs to an earlier restore.
        var newest = Directory.GetFiles(Path.GetDirectoryName(replacedDatabase)!, "before-restore-*.settings.zip")
            .Where(zip => !File.Exists(zip[..^".settings.zip".Length] + ".db"))
            .Order().LastOrDefault();
        if (newest != null) File.Move(newest, PathFor(replacedDatabase), overwrite: true);
    }

    /// <summary>Call before anything reads a setting.</summary>
    public static void ApplyPending(string dataDir)
    {
        var staged = Path.Combine(dataDir, Staged);
        if (!File.Exists(staged)) return;
        try
        {
            // The library restore is what these belong to; without a usable one they are stale.
            var library = Path.Combine(dataDir, "library.db.restoring");
            if (!File.Exists(library) || !DatabaseService.IsValidDatabase(library)) return;

            var backups = Path.Combine(dataDir, "backups");
            Directory.CreateDirectory(backups);
            // Without a copy of the current settings the whole restore is called off, so the two stay together.
            if (!Write(dataDir, Path.Combine(backups, $"before-restore-{UtcTime.FileStamp()}.settings.zip")))
            {
                File.Delete(library);
                return;
            }

            var root = Path.GetFullPath(dataDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            using var zip = ZipFile.OpenRead(staged);
            // The zip sits beside a file the user picked, so only known names are written.
            foreach (var entry in zip.Entries.Where(e => IsAllowed(e.FullName) && e.Length <= (e.FullName.EndsWith(".json", StringComparison.Ordinal) ? MaxEntryBytes : MaxPictureBytes)))
            {
                var target = Path.GetFullPath(Path.Combine(dataDir, entry.FullName));
                if (!target.StartsWith(root, comparison)) continue; // belt and braces: IsAllowed already refuses ".."
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                entry.ExtractToFile(target + ".tmp", overwrite: true); // a full disk must not cut a live file short
                File.Move(target + ".tmp", target, overwrite: true);
            }
        }
        catch (Exception ex) // a bad zip must never stop the start
        {
            Console.WriteLine($"Could not restore the settings: {ex.Message}"); // logging is not up yet
        }
        finally
        {
            try { File.Delete(staged); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Console.WriteLine($"Could not remove {staged}: {ex.Message}");
            }
        }
    }

    private static IEnumerable<string> Under(string dataDir, string folder)
    {
        var dir = Path.Combine(dataDir, folder);
        return Directory.Exists(dir) ? Directory.EnumerateFiles(dir).Select(f => $"{folder}/{Path.GetFileName(f)}") : [];
    }

    private static bool IsAllowed(string name)
    {
        if (Files.Contains(name)) return true;
        var parts = name.Split('/');
        if (parts.Length != 2 || parts[1].Length == 0 || parts[1] is "." or ".." || parts[1].Contains('\\') || parts[1].Contains(':'))
            return false;
        // art/ also holds downloaded thumbnails, which can be fetched again.
        return parts[0] == "profile-assets" || (parts[0] == "art" && !LibraryService.IsTrackArtCache(parts[1]));
    }
}
