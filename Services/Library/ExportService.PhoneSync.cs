using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using Serilog;

namespace NullWave.Services;

/// <summary>May songs that are no longer wanted leave the phone folder? Few: a handful by itself, more only after a question. None: never. All: the user said yes.</summary>
public enum PhoneRemoval { Few, None, All }
/// <param name="Create">The user started it here: make the folder. Otherwise a folder that is gone (an unplugged stick) is left alone.</param>
public sealed record PhoneSyncOptions(bool AlbumFolders = false, PhoneRemoval Removal = PhoneRemoval.Few, bool Create = false)
{
    /// <summary>Full paths of the files the library plays. One of them in the folder is never replaced, moved or removed.</summary>
    public IReadOnlySet<string>? SongFiles { get; init; }
}
/// <param name="Waiting">Copies (paths in the folder) that would go, but only after a yes.</param>
public sealed record PhoneSyncResult(int Copied, int Refreshed, int Removed, int Failed, IReadOnlyList<string> Waiting, bool FolderMissing = false);

public partial class ExportService
{
    /// <summary>Beside <see cref="PhoneListName"/>: what each copy looked like when it was made. A second file, so older versions still read the first one.</summary>
    internal const string PhoneStateName = ".nullwave-export-state.json";

    /// <summary>Takes a copy out of the phone folder. Settable for tests.</summary>
    internal Func<string, bool> RemoveCopy { get; init; } = path =>
    {
        // Only copies NullWave made and nobody changed get here. A stick has no recycle bin, and a ".trash" folder on it would be carried to the phone.
        if (!OperatingSystem.IsWindows() || RecycleBin.HasRecycleBin(path)) return RecycleBin.SendToRecycleBin(path);
        File.Delete(path);
        return true;
    };

    /// <summary>
    /// Brings a phone folder in line with the wanted songs: new ones are copied, changed ones copied again, the others leave.
    /// Only files that NullWave wrote and nobody changed since are replaced or removed.
    /// </summary>
    public Task<PhoneSyncResult> SyncPhoneFolderAsync(IReadOnlyList<Track> wanted, IReadOnlyList<(string Name, IReadOnlyList<Track> Tracks)> playlists,
        string dir, PhoneSyncOptions options, IProgress<int>? progress = null, CancellationToken ct = default) => Task.Run(() =>
    {
        PhoneGate.Wait(ct);
        try
        {
            var listPath = Path.Combine(dir, PhoneListName);
            if (options.Create) Directory.CreateDirectory(dir);
            else if (!File.Exists(listPath)) return new PhoneSyncResult(0, 0, 0, 0, [], FolderMissing: true);
            return wanted.Count == 0 ? new PhoneSyncResult(0, 0, 0, 0, []) : SyncPhoneFolder(wanted, playlists, dir, options, listPath, progress, ct);
        }
        finally { PhoneGate.Release(); }
    }, ct);

    private PhoneSyncResult SyncPhoneFolder(IReadOnlyList<Track> wanted, IReadOnlyList<(string Name, IReadOnlyList<Track> Tracks)> playlists,
        string dir, PhoneSyncOptions options, string listPath, IProgress<int>? progress, CancellationToken ct)
    {
        var statePath = Path.Combine(dir, PhoneStateName);
        var list = ReadPhoneList(listPath);
        var state = ReadPhoneState(statePath);
        // Copies are named by their path in the folder, songs by their full path: Combine leaves a full path alone.
        var plan = PhoneFolderPlan.Make(wanted, list, state, file => Probe(Path.Combine(dir, file)), options.AlbumFolders, file => options.SongFiles?.Contains(Path.GetFullPath(Path.Combine(dir, file))) == true);
        int copied = 0, refreshed = 0, removed = 0, failed = 0, done = 0;
        List<string> waiting = [];

        void Save() { WritePhoneFile(listPath, list); WritePhoneFile(statePath, state); }
        try
        {
            var artists = wanted.GroupBy(TrackCollections.ArtistKey).ToDictionary(g => g.Key, g => PhoneArtist(g.First()));
            var taken = new HashSet<string>(list.Values, StringComparer.OrdinalIgnoreCase);
            foreach (var (t, isCopied) in plan.Copy.Select(t => (t, false)).Concat(plan.Refresh.Select(t => (t, true))))
            {
                ct.ThrowIfCancellationRequested();
                progress?.Report(++done);
                if (done % 50 == 0) Save(); // when NullWave is ended hard, what is there stays known as ours
                var id = t.Id.ToString();
                try
                {
                    var artist = artists.GetValueOrDefault(TrackCollections.ArtistKey(t)) ?? PhoneArtist(t); // the artist can be changed while the copying runs
                    var known = list.GetValueOrDefault(id);
                    var relative = PhonePath(t, PhoneFolderOf(t, artist, options.AlbumFolders), dir, known, taken, isCopied);
                    if (!isCopied && File.Exists(Path.Combine(dir, relative)))
                    {
                        // Put there by hand, or by an export whose list is gone: the same song, but not ours to change.
                        list[id] = relative;
                        taken.Add(relative);
                        state.Remove(id);
                        continue;
                    }

                    var source = Probe(t.FilePath!) ?? throw new FileNotFoundException(null, t.FilePath);
                    var tags = PhoneFolderPlan.TagText(t, options.AlbumFolders); // before the copying: a change during it is then seen the next time
                    PlaceCopy(CopyForPhone(t, dir, relative, artist, albumWins: true), dir, relative, isCopied ? known : null);
                    if (isCopied) { taken.Remove(known!); RemoveEmptyFolders(dir, known!); }
                    list[id] = relative;
                    taken.Add(relative);
                    var made = Probe(Path.Combine(dir, relative)) ?? throw new FileNotFoundException(null, relative);
                    state[id] = new PhoneCopy(source.Bytes, source.WriteUtcMs, tags, made.Bytes, made.WriteUtcMs);
                    if (isCopied) refreshed++; else copied++;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Log.Debug(ex, "[Export] Could not copy {Title}", t.Title);
                    failed++;
                }
            }

            var ask = options.Removal == PhoneRemoval.None || (options.Removal == PhoneRemoval.Few && plan.AskBeforeRemoving);
            if (ask) waiting.AddRange(plan.Remove.Select(id => list[id]));
            else
                foreach (var id in plan.Remove)
                {
                    ct.ThrowIfCancellationRequested();
                    if (RemovePhoneFile(dir, id, list, state)) removed++; else failed++;
                }

            var names = ViewModels.ExportViewModel.PlaylistFileNames(playlists.Select(p => p.Name));
            for (var i = 0; i < playlists.Count; i++) WritePhonePlaylist(playlists[i], names[i], dir, list, state);
            if (options.Removal != PhoneRemoval.None)
                foreach (var key in list.Keys.Where(k => k.StartsWith(PhoneFolderPlan.PlaylistKey, StringComparison.Ordinal)).Except(names.Select(n => PhoneFolderPlan.PlaylistKey + n)).ToList())
                    if (state.TryGetValue(key, out var facts) && Probe(Path.Combine(dir, list[key])) is { } there && facts.Untouched(there)) RemovePhoneFile(dir, key, list, state);

            if (failed > 0) Log.Warning("[Export] Phone folder: {Count} songs could not be copied or removed", failed);
            return new PhoneSyncResult(copied, refreshed, removed, failed, waiting);
        }
        finally
        {
            try { Save(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Warning("[Export] Could not save the list of exported songs: {Error}", ex.GetType().Name); }
        }
    }

    /// <summary>Gives a finished temporary copy its real name. The old copy goes only after the new one is there; when it cannot go, nothing changes.</summary>
    private static void PlaceCopy(string temp, string dir, string relative, string? known)
    {
        var dest = Path.Combine(dir, relative);
        try
        {
            if (known == null) { File.Move(temp, dest); return; }
            var old = Path.Combine(dir, known);
            if (string.Equals(known, relative, StringComparison.OrdinalIgnoreCase))
            {
                File.Move(temp, old, overwrite: true);
                if (known != relative) File.Move(old, dest); // only upper and lower case differ
                return;
            }
            File.Move(temp, dest);
            try { File.Delete(old); }
            catch { File.Delete(dest); throw; }
        }
        catch { DeleteQuietly(temp); throw; }
    }

    /// <summary>Where a copy goes: its old place while that still fits, otherwise the first free name.</summary>
    private static string PhonePath(Track t, string folder, string dir, string? known, HashSet<string> taken, bool isCopied)
    {
        if (known != null && !isCopied) return known; // the file was removed: the same place again
        var ext = Path.GetExtension(t.FilePath!);
        var name = PhoneName(t);
        if (known != null && known.LastIndexOf('/') is > 0 and var slash && string.Equals(known[..slash], folder, StringComparison.OrdinalIgnoreCase))
        {
            if (Regex.IsMatch(known[(slash + 1)..], $@"^{Regex.Escape(name)}( \(\d+\))?{Regex.Escape(ext)}$")) return known;
            if (string.Equals(known[(slash + 1)..], name + ext, StringComparison.OrdinalIgnoreCase)) return $"{known[..slash]}/{name}{ext}";
        }
        var relative = $"{folder}/{name}{ext}";
        // A new song whose file is there already is that song (see the caller); a renamed one must not replace somebody's file.
        for (var n = 2; taken.Contains(relative) || (isCopied && File.Exists(Path.Combine(dir, relative))); n++) relative = $"{folder}/{name} ({n}){ext}";
        return relative;
    }

    private static void WritePhonePlaylist((string Name, IReadOnlyList<Track> Tracks) playlist, string name, string dir, Dictionary<string, string> list, Dictionary<string, PhoneCopy> state)
    {
        try
        {
            var key = PhoneFolderPlan.PlaylistKey + name;
            var entries = PhonePlaylistEntries(playlist.Tracks, dir, list);
            if (entries.Count == 0) return;
            var path = list.TryGetValue(key, out var ours) ? Path.Combine(dir, ours) : FileNamer.FreePath(dir, name);
            var text = M3uWriter.Build(entries, path, new M3uWriteOptions(RelativePaths: true, PlaylistName: playlist.Name), _ => true).Text;
            // Only when something is new: every write is carried to the phone. And never over the user's own version.
            if (Probe(path) is { } there && ((state.TryGetValue(key, out var facts) && !facts.Untouched(there)) || File.ReadAllText(path) == text)) return;
            M3uWriter.WriteFile(path, text);
            list[key] = Path.GetFileName(path);
            if (Probe(path) is { } made) state[key] = new PhoneCopy(0, 0, "", made.Bytes, made.WriteUtcMs);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Warning("[Export] A playlist could not be written to the phone folder: {Error}", ex.GetType().Name); }
    }

    private bool RemovePhoneFile(string dir, string key, Dictionary<string, string> list, Dictionary<string, PhoneCopy> state)
    {
        try { if (!RemoveCopy(Path.GetFullPath(Path.Combine(dir, list[key])))) return false; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
        RemoveEmptyFolders(dir, list[key]);
        list.Remove(key);
        state.Remove(key);
        return true;
    }

    /// <summary>Removes the artist and album folder a copy was in, when nothing is left there.</summary>
    private static void RemoveEmptyFolders(string dir, string relative)
    {
        try
        {
            for (var folder = Path.GetDirectoryName(relative); !string.IsNullOrEmpty(folder); folder = Path.GetDirectoryName(folder))
            {
                var full = Path.Combine(dir, folder);
                if (Directory.Exists(full) && !Directory.EnumerateFileSystemEntries(full).Any()) Directory.Delete(full);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* an empty folder does no harm */ }
    }

    private static (long Bytes, long WriteUtcMs)? Probe(string path)
    {
        try
        {
            var file = new FileInfo(path);
            return file.Exists ? (file.Length, new DateTimeOffset(file.LastWriteTimeUtc).ToUnixTimeMilliseconds()) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return null; }
    }

    private static Dictionary<string, PhoneCopy> ReadPhoneState(string path)
    {
        try
        {
            if (File.Exists(path) && JsonSerializer.Deserialize<Dictionary<string, PhoneCopy?>>(File.ReadAllText(path)) is { } state)
                return state.Where(e => e.Value != null).ToDictionary(e => e.Key, e => e.Value!);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { Log.Warning("[Export] The state of the phone folder could not be read: {Error}", ex.GetType().Name); }
        return []; // then every copy counts as unknown and is left alone
    }
}
