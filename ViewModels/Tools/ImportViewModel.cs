using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using NullWave.Helpers;
using NullWave.Helpers.Logging;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels.Base;
using Serilog;

namespace NullWave.ViewModels;

public record ImportResult(int Added, int Skipped, int Failed);

public class ImportViewModel : ViewModelBase
{
    private readonly LibraryService _library;
    private readonly MetadataService _metadata;
    private readonly PreferencesService _prefs;

    public ICommand ImportFolderCommand { get; }
    public event Action? ImportCompleted;

    public ImportViewModel(LibraryService library, MetadataService metadata, PreferencesService prefs)
    {
        _library = library;
        _metadata = metadata;
        _prefs = prefs;
        ImportFolderCommand = new RelayCommand(async () => await ImportFolderAsync());
    }

    /// <summary>
    /// The shared import pipeline. Used by both the Main Window's "Import Folder"
    /// and the File Browser's "Add to Library" actions.
    /// </summary>
    public async Task<ImportResult> ImportFilesAsync(
        IEnumerable<string> filePaths,
        string sourceLabel = "LocalFiles",
        bool? forceKeepInPlace = null)
    {
        var files = filePaths.ToList();
        if (files.Count == 0) return new ImportResult(0, 0, 0);

        // File Browser explicitly promises "file stays in place", so callers can force that.
        // Normal folder import still honors the saved preference / Ask prompt.
        bool copyToLibrary;
        if (forceKeepInPlace.HasValue)
            copyToLibrary = !forceKeepInPlace.Value;
        else
            copyToLibrary = await ResolveCopyDecisionAsync();

        var destDir = copyToLibrary ? NullWavePaths.ResolveDownloadsDir(_prefs.Current.DownloadDirectory) : null;
        if (copyToLibrary) Directory.CreateDirectory(destDir!);

        LiveNotification? activity = null;
        if (files.Count > 1)
        {
            activity = ToastService.Instance.StartLiveActivity(
                LocalizationService.Instance["Import_ActivityTitle"],
                string.Format(LocalizationService.Instance["Import_ActivityProgress"], 0, files.Count),
                isIndeterminate: false);
        }

        int added = 0, skipped = 0, failed = 0;

        // "Song - Album" files with no artist tag: the ending they share is the album, not the title.
        var albums = TrackNormalizer.SharedAlbumSuffixes(await Task.Run(() => files
            .Select(f => _metadata.FetchFromLocalFile(f))
            .Where(m => TrackNormalizer.IsPlaceholderArtist(m.Artist))
            .Select(m => m.Title).ToList()));

        for (int i = 0; i < files.Count; i++)
        {
            var originalPath = files[i];
            try
            {
                var (rawTitle, rawArtist, duration) = _metadata.FetchFromLocalFile(originalPath);
                string title = rawTitle;
                string artist = rawArtist;

                string? sharedAlbum = null;
                if (string.IsNullOrWhiteSpace(artist) || artist == "Unknown")
                {
                    if (TrackNormalizer.StripAlbumSuffix(rawTitle, albums) is { } tail) (title, sharedAlbum) = tail;
                    var split = TrackNormalizer.TrySplit(title);
                    if (split != null) { artist = split.Value.Artist; title = split.Value.Title; }
                }

                var track = new Track
                {
                    Title = title,
                    Artist = artist,
                    FilePath = originalPath,
                    Source = TrackSource.Local,
                    Duration = duration,
                    MediaType = _metadata.DetectLocalMediaType(originalPath)
                };
                var (album, trackNum) = _metadata.FetchAlbumAndTrackNumber(originalPath);
                track.Album = album ?? sharedAlbum;
                track.TrackNumber = trackNum;
                track.Tags = _metadata.FetchTags(originalPath);

                if (_library.IsDuplicate(track))
                {
                    // Skip BEFORE copying - otherwise re-imports pile up orphan copies.
                    skipped++;
                }
                else if (CopyAndAdd(_library, track, originalPath, destDir))
                {
                    added++;
                    NullActionLogger.TrackAdded(track.FilePath, sourceLabel, nameof(ImportViewModel));
                }
                else failed++;
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[Import] Failed to process {Path}", originalPath);
                failed++;
            }

            if (activity != null)
            {
                ToastService.Instance.UpdateLiveActivity(
                    activity,
                    message: string.Format(LocalizationService.Instance["Import_ActivityUpdate"], i + 1, files.Count, added, skipped),
                    progressValue: (i + 1) * 100.0 / files.Count,
                    isIndeterminate: false);
            }

            if (files.Count > 1) await Task.Delay(1); // Yield to UI
        }

        var failedText = failed > 0 ? string.Format(LocalizationService.Instance["Import_FailedCount"], failed) : null;
        if (activity == null && failedText != null) ToastService.Instance.Show(failedText, ToastType.Warning);
        if (activity != null)
        {
            var modeText = copyToLibrary
                ? LocalizationService.Instance["Import_ModeCopied"]
                : LocalizationService.Instance["Import_ModeKept"];
            ToastService.Instance.CompleteLiveActivity(
                activity, string.Format(LocalizationService.Instance["Import_CompleteFormat"], modeText, added, skipped) + (failedText == null ? "" : " " + failedText),
                finalType: failed > 0 ? ToastType.Warning : ToastType.Success);
        }

        return new ImportResult(added, skipped, failed);
    }

    private async Task ImportFolderAsync()
    {
        var folderPath = await DialogService.Instance.PickFolderAsync(LocalizationService.Instance["Import_FolderPickerTitle"]);
        if (string.IsNullOrEmpty(folderPath)) return;

        try
        {
            NullActionLogger.ImportStarted(folderPath, nameof(ImportViewModel));
            var stopwatch = Stopwatch.StartNew();

            var includeSubfolders = await AskIncludeSubfoldersAsync();
            var files = await Task.Run(() => FindAudioFiles(folderPath, includeSubfolders).ToList());

            if (files.Count == 0)
            {
                ToastService.Instance.Show(LocalizationService.Instance["Import_NoSupportedFiles"], ToastType.Warning);
                NullActionLogger.ImportFailed(folderPath, "No supported audio files found.", nameof(ImportViewModel));
                return;
            }

            // Delegate to the shared pipeline
            var result = await ImportFilesAsync(files, "LocalFolder");

            stopwatch.Stop();
            NullActionLogger.ImportCompleted(folderPath, $"{result.Added} tracks added", stopwatch.ElapsedMilliseconds, nameof(ImportViewModel));
            Log.Information("Folder import complete: {Added} added, {Skipped} skipped from {Path}", result.Added, result.Skipped, folderPath);

            ImportCompleted?.Invoke();
        }
        catch (Exception ex)
        {
            ToastService.Instance.Show(
                string.Format(LocalizationService.Instance["Import_FolderFailed"], ex.Message),
                ToastType.Error);
            NullActionLogger.ImportFailed(folderPath, ex.Message, nameof(ImportViewModel));
            NullActionLogger.Error(nameof(ImportViewModel), ex, $"Failed while executing folder batch processing layout for: {folderPath}");
        }
    }

    /// <summary>Imports files and folders dropped on the window; files that are not audio are skipped.</summary>
    public async Task<ImportResult> ImportDroppedPathsAsync(IEnumerable<string> paths)
    {
        try
        {
            var droppedPaths = paths.Where(path => !string.IsNullOrWhiteSpace(path)).ToList();
            var folders = droppedPaths.Where(Directory.Exists).ToList();
            var files = droppedPaths
                .Where(File.Exists)
                .Where(NullWave.Helpers.AudioFiles.IsAudio)
                .ToList();

            if (folders.Count > 0)
            {
                var includeSubfolders = await AskIncludeSubfoldersAsync();
                files.AddRange(await Task.Run(() => folders.SelectMany(f => FindAudioFiles(f, includeSubfolders)).ToList()));
            }

            files = files.Distinct(NullWave.Helpers.PathHelper.Comparer).ToList();
            if (files.Count == 0)
            {
                ToastService.Instance.Show(LocalizationService.Instance["Import_DropNoSupportedFiles"], ToastType.Warning);
                return new ImportResult(0, 0, 0);
            }

            NullActionLogger.ImportStarted(string.Join("; ", droppedPaths), nameof(ImportViewModel));
            var stopwatch = Stopwatch.StartNew();
            var result = await ImportFilesAsync(files, "DragAndDrop");
            if (files.Count == 1 && result.Skipped == 1) // several files have a summary, one had no message at all
                ToastService.Instance.Show(LocalizationService.Instance["Files_AlreadyInLibrary"], ToastType.Info);
            stopwatch.Stop();
            ImportCompleted?.Invoke();
            NullActionLogger.ImportCompleted(
                string.Join("; ", droppedPaths),
                $"{result.Added} tracks added",
                stopwatch.ElapsedMilliseconds,
                nameof(ImportViewModel));
            return result;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Import] Failed to process dropped paths");
            NullActionLogger.ImportFailed("DragAndDrop", ex.Message, nameof(ImportViewModel));
            ToastService.Instance.Show(
                string.Format(LocalizationService.Instance["Import_DropFailed"], ex.Message),
                ToastType.Error);
            return new ImportResult(0, 0, 1);
        }
    }

    // Skips locked folders (e.g. the "My Music" junction in Documents) instead of failing the whole import.
    private static IEnumerable<string> FindAudioFiles(string folder, bool includeSubfolders) =>
        Directory.EnumerateFiles(folder, "*", new EnumerationOptions
        {
            RecurseSubdirectories = includeSubfolders,
            IgnoreInaccessible = true
        }).Where(NullWave.Helpers.AudioFiles.IsAudio);

    /// <summary>
    /// Copies the file into <paramref name="destDir"/> (when set) and adds the track. If the add is
    /// refused (for example a parallel import added the same song first), the fresh copy is deleted
    /// so no orphan file is left behind.
    /// </summary>
    internal static bool CopyAndAdd(LibraryService library, Track track, string originalPath, string? destDir)
    {
        string? copiedPath = null;
        if (destDir != null)
        {
            var ext = Path.GetExtension(originalPath);
            var safeName = FileNamer.Generate(track.Artist, track.Title, track.Id.ToString(), ext);
            var targetPath = FileNamer.FreePath(destDir, safeName);

            // Under another name until it is complete: on a full disk half a song would stay that looks whole.
            var part = Path.Combine(destDir, $"{track.Id:N}.tmp"); // short: the song's own name can already be as long as a name may be
            try { File.Copy(originalPath, part, overwrite: true); File.Move(part, targetPath); }
            catch { File.Delete(part); throw; }
            FileOperationJournal.Instance.Record(FileOpType.Copy, originalPath, targetPath, track.Id);
            copiedPath = track.FilePath = targetPath;
        }

        if (library.Add(track)) return true;

        if (copiedPath != null)
        {
            try
            {
                File.Delete(copiedPath);
                FileOperationJournal.Instance.Record(FileOpType.Delete, copiedPath, string.Empty, track.Id);
            }
            catch (Exception ex) { Log.Warning(ex, "[Import] Could not remove unused copy {Path}", copiedPath); }
        }
        return false;
    }

    /// <summary>
    /// Decides whether to copy files based on the saved ImportMode pref. Only prompts
    /// when the mode is "Ask"; "Copy" and "Keep" short-circuit the dialog.
    /// </summary>
    private async Task<bool> ResolveCopyDecisionAsync()
    {
        var mode = _prefs.Current.ImportMode;
        if (string.Equals(mode, "Copy", StringComparison.OrdinalIgnoreCase)) return true;
        if (string.Equals(mode, "Keep", StringComparison.OrdinalIgnoreCase)) return false;

        // "Ask" or unrecognized value: prompt the user.
        var dialog = new Views.ConfirmDialog(
            LocalizationService.Instance["Import_Mode_Title"], LocalizationService.Instance["Import_Mode_Text"]).Safe();
        return await DialogService.Instance.ShowDialogAsync<bool>(dialog);
    }

    private static async Task<bool> AskIncludeSubfoldersAsync()
    {
        var dialog = new Views.ConfirmDialog(LocalizationService.Instance["Import_Subfolders_Title"], LocalizationService.Instance["Import_Subfolders_Text"]).Safe();
        return await DialogService.Instance.ShowDialogAsync<bool>(dialog);
    }
}