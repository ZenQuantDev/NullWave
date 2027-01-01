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
        PhoneGate.Wait(ct);
        try { return ExportForPhone(tracks, playlists, destDir, options, progress, ct); }
        finally { PhoneGate.Release(); }
    }, ct);

    /// <summary>One export at a time: two would overwrite each other's list of copied songs.</summary>
    private static readonly SemaphoreSlim PhoneGate = new(1);

    private static PhoneExportResult ExportForPhone(IReadOnlyList<Track> tracks, IReadOnlyList<(string Name, IReadOnlyList<Track> Tracks)> playlists,
        string destDir, PhoneExportOptions options, IProgress<int>? progress, CancellationToken ct)
    {
        Directory.CreateDirectory(destDir);
        var listPath = Path.Combine(destDir, PhoneListName);
        var list = ReadPhoneList(listPath);
        // A folder that also updates itself: what is written here must not look like the user's own change to it later.
        var statePath = Path.Combine(destDir, PhoneStateName);
        var state = File.Exists(statePath) ? ReadPhoneState(statePath) : null;
        int copied = 0, already = 0, failed = 0, done = 0;

        try
        {
            var taken = new HashSet<string>(list.Values, StringComparer.OrdinalIgnoreCase);
            foreach (var group in tracks.GroupBy(TrackCollections.ArtistKey))
            {
                var artist = PhoneArtist(group.First());
                foreach (var t in group)
                {
                    ct.ThrowIfCancellationRequested();
                    progress?.Report(++done);
                    if (list.TryGetValue(t.Id.ToString(), out var known) && (options.OnlyNew || File.Exists(Path.Combine(destDir, known)))) { already++; continue; }

                    try
                    {
                        var relative = PhonePath(t, PhoneFolderOf(t, artist, options.AlbumFolders), destDir, known, taken, isCopied: false);
                        if (File.Exists(Path.Combine(destDir, relative))) already++; // put there by hand or by an export whose list is gone: the same song
                        else
                        {
                            var source = Probe(t.FilePath!);
                            PlaceCopy(CopyForPhone(t, destDir, relative, artist, albumWins: state != null), destDir, relative, known: null);
                            copied++;
                            if (state != null && source is { } from && Probe(Path.Combine(destDir, relative)) is { } made)
                                state[t.Id.ToString()] = new PhoneCopy(from.Bytes, from.WriteUtcMs, PhoneFolderPlan.TagText(t, options.AlbumFolders), made.Bytes, made.WriteUtcMs);
                        }
                        list[t.Id.ToString()] = relative;
                        taken.Add(relative);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        Log.Warning(ex, "[Export] Could not copy {Title}", t.Title);
                        failed++;
                    }
                }
            }

            foreach (var (playlist, name) in PhonePlaylistFiles(playlists))
            {
                var entries = PhonePlaylistEntries(playlist.Tracks, destDir, list);
                if (entries.Count == 0) continue;
                // Our own file from last time is replaced, somebody else's with the same name is not.
                var key = PhoneFolderPlan.PlaylistKey + name;
                var path = list.TryGetValue(key, out var ours) ? Path.Combine(destDir, ours) : FileNamer.FreePath(destDir, name);
                M3uWriter.WriteFile(path, M3uWriter.Build(entries, path, new M3uWriteOptions(RelativePaths: true, PlaylistName: playlist.Name), _ => true).Text);
                list[key] = Path.GetFileName(path);
                if (state != null && Probe(path) is { } written) state[key] = new PhoneCopy(0, 0, "", written.Bytes, written.WriteUtcMs);
            }
            return new PhoneExportResult(copied, already, failed);
        }
        finally
        {
            // Also after a cancel: what was copied is not copied again.
            try { WritePhoneFile(listPath, list); if (state != null) WritePhoneFile(statePath, state); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Warning(ex, "[Export] Could not save the list of exported songs"); }
        }
    }

    private static string PhoneArtist(Track song) => TrackCollections.ArtistKey(song).Length == 0 ? "Unknown Artist" : TrackCollections.MainArtist(song.Artist);

    private static string PhoneFolderOf(Track t, string artist, bool albumFolders) =>
        albumFolders && !string.IsNullOrWhiteSpace(t.Album) ? $"{FolderName(artist)}/{FolderName(t.Album)}" : FolderName(artist);

    private static string PhoneName(Track t) => Clip(FileNamer.Sanitize(t.Title), 120);

    /// <summary>The files of every playlist: .m3u8, and the same as .m3u for players that refuse the first (Samsung Music, car radios).</summary>
    private static List<((string Name, IReadOnlyList<Track> Tracks) Playlist, string File)> PhonePlaylistFiles(IReadOnlyList<(string Name, IReadOnlyList<Track> Tracks)> playlists) =>
        playlists.Zip(ViewModels.ExportViewModel.PlaylistFileNames(playlists.Select(p => p.Name)))
            .SelectMany(p => new[] { (p.First, p.Second), (p.First, Path.ChangeExtension(p.Second, ".m3u")) }).ToList();

    private static List<Track> PhonePlaylistEntries(IReadOnlyList<Track> tracks, string destDir, Dictionary<string, string> list) => tracks.Where(t => list.ContainsKey(t.Id.ToString()))
        .Select(t => new Track { Title = t.Title, Artist = t.Artist, Duration = t.Duration, FilePath = Path.Combine(destDir, list[t.Id.ToString()]) }).ToList();

    /// <summary>A finished, tagged copy in the folder of <paramref name="relative"/>, still under another name, so an unplugged drive leaves no half song that looks whole.</summary>
    private static string CopyForPhone(Track t, string destDir, string relative, string artist, bool albumWins)
    {
        var folder = Path.GetDirectoryName(Path.Combine(destDir, relative))!;
        Directory.CreateDirectory(folder);
        var temp = Path.Combine(folder, $"~{t.Id:N}{Path.GetExtension(relative)}");
        try
        {
            File.Copy(t.FilePath!, temp, overwrite: true);
            TagForPhone(temp, t, artist, albumWins);
            return temp;
        }
        catch { PathHelper.TryDelete(temp); throw; }
    }

    /// <summary>An artist or album name that every file system accepts, at most 80 characters.</summary>
    internal static string FolderName(string name) => Clip(FileNamer.Sanitize(name), 80);
    // Short enough for the 260 characters of a Windows path; never cuts an emoji in half.
    // Linux and phones count bytes (255 for a name), so 120 Japanese letters are too many: room stays for " (2).flac".
    private static string Clip(string s, int max) => FileNamer.TruncateToByteLimit(
        s.Length <= max ? s : s[..(char.IsHighSurrogate(s[max - 1]) ? max - 1 : max)].Trim(' ', '.'), 240);

    private static void TagForPhone(string path, Track t, string artist, bool albumWins)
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
            if ((albumWins || string.IsNullOrWhiteSpace(file.Tag.Album)) && !string.IsNullOrWhiteSpace(t.Album)) file.Tag.Album = t.Album;
            UseId3v23(file);
            file.Save();
        }
        catch (Exception ex) { Log.Debug(ex, "[Export] Could not tag the copy {Path}", path); } // the song itself still plays
    }

    /// <summary>ID3v2.3 for the copies (Android players, older car stereos). On this file only: TagLib's program-wide setting would also reach songs tagged at the same moment.</summary>
    private static void UseId3v23(TagLib.File file)
    {
        if (file.GetTag(TagLib.TagTypes.Id3v2) is TagLib.Id3v2.Tag id3) id3.Version = 3;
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

    private static void WritePhoneFile<T>(string path, T content)
    {
        var text = JsonSerializer.Serialize(content);
        if (File.Exists(path) && File.ReadAllText(path) == text) return; // every write is carried to the phone
        AtomicFile.Write(path, text, flush: false);
    }
}
