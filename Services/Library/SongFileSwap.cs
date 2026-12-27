using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using Serilog;

namespace NullWave.Services;

/// <summary>What <see cref="SongFileSwap.UndoAsync"/> needs. The old file waits as <paramref name="Waiting"/>.</summary>
public sealed record SwapUndo(Guid SongId, string OldFile, string Waiting, string NewFile, string? OldUrl, TimeSpan OldDuration, string? OldContentHash, string? OldSourceHash);

/// <summary>Gives a song another file. Everything else about the song stays. The old file waits beside the new one until <see cref="Finish"/>,
/// under a name that is no song's, so that "Rebuild from files" does not take it for a new one.</summary>
public sealed class SongFileSwap(LibraryService library) : IDisposable
{
    private const string OldPrefix = "~old-", OldEnding = ".bak", NewPrefix = "~new-", NewEnding = ".part";

    private readonly ConcurrentDictionary<Guid, SwapUndo> _waiting = new();
    private readonly SemaphoreSlim _files = new(1); // the clean-up must not see a swap half done

    internal Func<string, bool> Recycle { get; init; } = RecycleBin.SendToRecycleBin;

    /// <summary>The other song of the library that has this link.</summary>
    public Track? OwnerOf(string url, Guid except) => library.GetAll().FirstOrDefault(t => t.Id != except && string.Equals(t.Url, url, StringComparison.OrdinalIgnoreCase));

    /// <summary>Puts <paramref name="newFile"/> in the place of the song's file; null when that fails, and then nothing has changed. The song must not be playing.
    /// Call it on the UI thread: the file work runs in the background.</summary>
    public async Task<SwapUndo?> SwapAsync(Track song, string newFile, string newUrl, CancellationToken ct = default)
    {
        await _files.WaitAsync(CancellationToken.None);
        try { return await SwapFilesAsync(song, newFile, newUrl, ct); }
        finally { _files.Release(); }
    }

    private async Task<SwapUndo?> SwapFilesAsync(Track song, string newFile, string newUrl, CancellationToken ct)
    {
        if (!TrackEditService.CanEdit(song) || OwnerOf(newUrl, song.Id) != null) return null;
        if (_waiting.TryGetValue(song.Id, out var earlier)) await Task.Run(() => Finish(earlier), ct);

        var old = song.FilePath!;
        var folder = Path.GetDirectoryName(old)!;
        var waiting = Path.Combine(folder, OldPrefix + Path.GetFileName(old) + OldEnding);
        var part = Path.Combine(folder, $"{NewPrefix}{song.Id:N}{NewEnding}");
        (string File, TimeSpan Length) placed;
        try
        {
            placed = await Task.Run(async () =>
            {
                await WaitUntilFreeAsync(newFile);
                TimeSpan length;
                using (var sound = TagLib.File.Create(newFile)) length = Helpers.Audio.Mp3Header.Length(newFile, sound.Properties?.Duration ?? TimeSpan.Zero);
                if (length < TimeSpan.FromSeconds(1)) throw new InvalidDataException("no sound");
                if (!TrackConverter.CopyTags(song, old, newFile)) throw new IOException("the tags could not be written");
                File.Copy(newFile, part, overwrite: true); // the slow step, where a disk can be full
                ct.ThrowIfCancellationRequested();

                await MoveAsync(old, waiting);
                try
                {
                    var file = TrackEditor.FreePath(folder, Path.GetFileNameWithoutExtension(old), Path.GetExtension(newFile));
                    File.Move(part, file);
                    return (file, length);
                }
                catch { File.Move(waiting, old); throw; }
            }, ct);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or OperationCanceledException or TagLib.CorruptFileException or TagLib.UnsupportedFormatException)
        {
            Log.Warning("[Swap] The file was not replaced: {Error}", ex.GetType().Name);
            Log.Debug(ex, "[Swap]");
            TryDelete(part);
            return null;
        }

        var undo = new SwapUndo(song.Id, old, waiting, placed.File, song.Url, song.Duration, song.ContentHash, song.SourceHash);
        _waiting[song.Id] = undo;
        (song.FilePath, song.Url, song.Duration) = (placed.File, newUrl, placed.Length);
        song.ContentHash = song.Fingerprint = song.SourceHash = null; // of the old file, also when the path is the same
        library.Update(song);
        return undo;
    }

    /// <summary>Brings the old file back; false when it is gone, in use, or the song was removed. The song must not be playing.</summary>
    public async Task<bool> UndoAsync(SwapUndo undo)
    {
        await _files.WaitAsync();
        try { return await UndoFilesAsync(undo); }
        finally { _files.Release(); }
    }

    private async Task<bool> UndoFilesAsync(SwapUndo undo)
    {
        if (!_waiting.TryGetValue(undo.SongId, out var waiting) || waiting != undo || library.GetAll().FirstOrDefault(t => t.Id == undo.SongId) is not { } song) return false;
        try
        {
            await Task.Run(async () =>
            {
                var aside = Path.Combine(Path.GetDirectoryName(undo.NewFile)!, NewPrefix + Path.GetFileName(undo.NewFile) + NewEnding);
                await MoveAsync(undo.NewFile, aside);
                try { File.Move(undo.Waiting, undo.OldFile); }
                catch { File.Move(aside, undo.NewFile); throw; }
                TryDelete(aside); // a download from a moment ago
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warning("[Swap] The old file could not be brought back: {Error}", ex.GetType().Name);
            Log.Debug(ex, "[Swap]");
            return false;
        }
        _waiting.TryRemove(undo.SongId, out _);
        (song.FilePath, song.Url, song.Duration) = (undo.OldFile, undo.OldUrl, undo.OldDuration);
        (song.ContentHash, song.SourceHash, song.Fingerprint) = (undo.OldContentHash, undo.OldSourceHash, null);
        library.Update(song);
        return true;
    }

    /// <summary>No undo any more: the old file goes to the recycle bin.</summary>
    public void Finish(SwapUndo undo)
    {
        if (_waiting.TryRemove(new(undo.SongId, undo))) Recycle(undo.Waiting);
    }

    /// <summary>Clears away what a crash left in the folders of the songs and in <paramref name="downloads"/>. A song whose file was just moved aside gets it back.</summary>
    public void CleanUp(string downloads)
    {
        if (library.LoadFailed) return; // nobody knows which of the files belong to a song
        foreach (var folder in library.LinkedFiles().Select(f => Path.GetDirectoryName(f)!).Append(downloads).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            _files.Wait();
            try
            {
                if (!Directory.Exists(folder)) continue;
                var added = Directory.GetFiles(folder, NewPrefix + "*" + NewEnding);
                var moved = Directory.GetFiles(folder, OldPrefix + "*" + OldEnding);
                if (added.Length + moved.Length == 0) continue; // the list of all linked files is only worth building for leftovers
                var linked = library.LinkedFiles();
                foreach (var file in added)
                    if (!PutBack(file, NewPrefix, NewEnding, linked)) TryDelete(file);
                foreach (var file in moved)
                    if (AudioFiles.IsAudio(Name(file, OldPrefix, OldEnding)) && _waiting.Values.All(u => u.Waiting != file) && !PutBack(file, OldPrefix, OldEnding, linked)) Recycle(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Debug(ex, "[Swap] A folder could not be cleared"); }
            finally { _files.Release(); }
        }
    }

    private static string Name(string file, string prefix, string ending) => Path.GetFileName(file)[prefix.Length..^ending.Length];

    /// <summary>True when a song has lost this file: it gets its name back.</summary>
    private static bool PutBack(string file, string prefix, string ending, HashSet<string> linked)
    {
        var place = Path.Combine(Path.GetDirectoryName(file)!, Name(file, prefix, ending));
        if (File.Exists(place) || !linked.Contains(Path.GetFullPath(place))) return false;
        File.Move(file, place);
        Log.Information("[Swap] A song got its file back after a crash");
        return true;
    }

    // Tags cannot be written while the player still holds the file.
    private static async Task WaitUntilFreeAsync(string file)
    {
        for (var attempt = 1; attempt < 8; attempt++)
        {
            try { using (File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) return; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && File.Exists(file)) { await Task.Delay(250); }
        }
    }

    // The player lets go of its file a moment after the stop.
    private static async Task MoveAsync(string from, string to)
    {
        for (var attempt = 1; ; attempt++)
        {
            try { File.Move(from, to, overwrite: true); return; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < 8 && File.Exists(from)) { await Task.Delay(250); }
        }
    }

    private static void TryDelete(string file)
    {
        try { File.Delete(file); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Debug(ex, "[Swap] File left behind"); }
    }

    public void Dispose()
    {
        foreach (var undo in _waiting.Values) Finish(undo);
    }
}
