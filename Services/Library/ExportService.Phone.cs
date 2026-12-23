using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using Serilog;

namespace NullWave.Services;

/// <param name="AlbumFolders">Artist / Album / Song instead of Artist / Song. Songs without an album stay in the artist folder.</param>
/// <param name="OnlyNew">Leave out songs exported to this folder before, even when the files were moved to the phone since.</param>
public sealed record PhoneExportOptions(bool AlbumFolders = false, bool OnlyNew = true);
public sealed record PhoneExportResult(int Copied, int Already, int Failed);

public partial class ExportService
{
    /// <summary>In the export folder: which song went to which file.</summary>
    internal const string PhoneListName = ".nullwave-export.json";

    /// <summary>
    /// Copies songs into artist folders with plain file names, for a phone or a player that is browsed by folder or by artist.
    /// The copies get the main artist as album artist, so "Eminem, Rihanna" does not become an artist of its own. The library's
    /// own files are never changed, and no file that is already in the folder is overwritten.
    /// </summary>
    /// <param name="playlists">Written as M3U files with relative paths; entries that were never exported are left out.</param>
    public Task<PhoneExportResult> ExportForPhoneAsync(IReadOnlyList<Track> tracks, IReadOnlyList<(string Name, IReadOnlyList<Track> Tracks)> playlists,
        string destDir, PhoneExportOptions options, IProgress<int>? progress = null, CancellationToken ct = default) => Task.Run(() =>
    {
        Directory.CreateDirectory(destDir);
        var listPath = Path.Combine(destDir, PhoneListName);
        var list = ReadPhoneList(listPath);
        int copied = 0, already = 0, failed = 0, done = 0;

        try
        {
            using var version = new Id3v23Scope();
            var taken = new HashSet<string>(list.Values, StringComparer.OrdinalIgnoreCase);
            foreach (var group in tracks.GroupBy(TrackCollections.ArtistKey))
            {
                var artist = group.Key.Length == 0 ? "Unknown Artist" : TrackCollections.MainArtist(group.First().Artist);
                foreach (var t in group)
                {
                    ct.ThrowIfCancellationRequested();
                    progress?.Report(++done);
                    if (list.TryGetValue(t.Id.ToString(), out var known) && (options.OnlyNew || File.Exists(Path.Combine(destDir, known)))) { already++; continue; }

                    string? temp = null;
                    try
                    {
                        var folder = FolderName(artist);
                        if (options.AlbumFolders && !string.IsNullOrWhiteSpace(t.Album)) folder += "/" + FolderName(t.Album);
                        Directory.CreateDirectory(Path.Combine(destDir, folder));

                        var ext = Path.GetExtension(t.FilePath!);
                        var name = Clip(FileNamer.Sanitize(t.Title), 120);
                        var relative = $"{folder}/{name}{ext}";
                        if (known != null) relative = known; // the file was removed: the same place again
                        else for (var n = 2; taken.Contains(relative); n++) relative = $"{folder}/{name} ({n}){ext}";
                        var dest = Path.Combine(destDir, relative);
                        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);

                        if (File.Exists(dest)) already++; // put there by hand or by an export whose list is gone: the same song
                        else
                        {
                            // Under another name until it is complete, so an unplugged drive leaves no half song that looks whole.
                            temp = Path.Combine(destDir, folder, $"~{t.Id:N}{ext}");
                            File.Copy(t.FilePath!, temp, overwrite: true);
                            TagForPhone(temp, t, artist);
                            File.Move(temp, dest);
                            copied++;
                        }
                        list[t.Id.ToString()] = relative;
                        taken.Add(relative);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        Log.Warning(ex, "[Export] Could not copy {Title}", t.Title);
                        failed++;
                        try { if (temp != null) File.Delete(temp); } catch { /* the drive is gone */ }
                    }
                }
            }

            var names = ViewModels.ExportViewModel.PlaylistFileNames(playlists.Select(p => p.Name));
            for (var i = 0; i < playlists.Count; i++)
            {
                var entries = playlists[i].Tracks.Where(t => list.ContainsKey(t.Id.ToString()))
                    .Select(t => new Track { Title = t.Title, Artist = t.Artist, Duration = t.Duration, FilePath = Path.Combine(destDir, list[t.Id.ToString()]) }).ToList();
                if (entries.Count == 0) continue;
                // Our own file from last time is replaced, somebody else's with the same name is not.
                var path = list.TryGetValue("playlist:" + names[i], out var ours) ? Path.Combine(destDir, ours) : FileNamer.FreePath(destDir, names[i]);
                M3uWriter.WriteFile(path, M3uWriter.Build(entries, path, new M3uWriteOptions(RelativePaths: true, PlaylistName: playlists[i].Name), _ => true).Text);
                list["playlist:" + names[i]] = Path.GetFileName(path);
            }
            return new PhoneExportResult(copied, already, failed);
        }
        finally
        {
            // Also after a cancel: what was copied is not copied again.
            try { WritePhoneList(listPath, list); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Warning(ex, "[Export] Could not save the list of exported songs"); }
        }
    }, ct);

    /// <summary>An artist or album name that every file system accepts, at most 80 characters.</summary>
    internal static string FolderName(string name) => Clip(FileNamer.Sanitize(name), 80);
    // Short enough for the 260 characters of a Windows path; never cuts an emoji in half.
    // Linux and phones count bytes (255 for a name), so 120 Japanese letters are too many: room stays for " (2).flac".
    private static string Clip(string s, int max) => FileNamer.TruncateToByteLimit(
        s.Length <= max ? s : s[..(char.IsHighSurrogate(s[max - 1]) ? max - 1 : max)].Trim(' ', '.'), 240);

    private static void TagForPhone(string path, Track t, string artist)
    {
        try
        {
            using var file = TagLib.File.Create(path);
            file.Tag.Title = t.Title;
            if (!TrackNormalizer.IsPlaceholderArtist(t.Artist))
            {
                file.Tag.Performers = [t.Artist];
                file.Tag.AlbumArtists = [artist];
            }
            if (string.IsNullOrWhiteSpace(file.Tag.Album) && !string.IsNullOrWhiteSpace(t.Album)) file.Tag.Album = t.Album;
            file.Save();
        }
        catch (Exception ex) { Log.Debug(ex, "[Export] Could not tag the copy {Path}", path); } // the song itself still plays
    }

    private static Dictionary<string, string> ReadPhoneList(string path)
    {
        try
        {
            // The file travels on USB sticks and phones: a path that leaves the export folder is not taken from it.
            if (File.Exists(path) && JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path)) is { } list)
                return list.Where(e => e.Value is { Length: > 0 } v && !Path.IsPathRooted(v) && !v.Split('/', '\\').Contains("..")).ToDictionary();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { Log.Warning(ex, "[Export] The list of exported songs could not be read"); }
        return [];
    }

    private static void WritePhoneList(string path, Dictionary<string, string> list)
    {
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(list));
        File.Move(path + ".tmp", path, overwrite: true);
    }

    /// <summary>ID3v2.3 for the copies (Android players, older car stereos). The setting is global in TagLib, so it is always
    /// put back, or every later tag write in the app silently becomes v2.3.</summary>
    private sealed class Id3v23Scope : IDisposable
    {
        private readonly bool _force = TagLib.Id3v2.Tag.ForceDefaultVersion;
        private readonly byte _version = TagLib.Id3v2.Tag.DefaultVersion;

        public Id3v23Scope()
        {
            TagLib.Id3v2.Tag.ForceDefaultVersion = true;
            TagLib.Id3v2.Tag.DefaultVersion = 3;
        }

        public void Dispose()
        {
            TagLib.Id3v2.Tag.ForceDefaultVersion = _force;
            TagLib.Id3v2.Tag.DefaultVersion = _version;
        }
    }
}
