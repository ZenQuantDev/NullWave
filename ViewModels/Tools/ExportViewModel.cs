using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using NullWave.Helpers;
using NullWave.Services;
using NullWave.Models;
using NullWave.ViewModels.Base;
using Serilog;

namespace NullWave.ViewModels;

public class ExportViewModel : ViewModelBase
{
    private readonly LibraryService _library;
    private readonly ExportService _export;
    private readonly PlaylistService? _playlists;

    public ICommand ExportJsonCommand { get; }
    public ICommand ExportCsvCommand { get; }
    public ICommand ExportM3uCommand { get; }
    public ICommand ExportFolderCommand { get; }
    public ICommand ExportPlaylistsCommand { get; }
    public ICommand ExportPhoneCommand { get; }
    /// <summary>Keeps a phone folder up to date; null when that is not offered.</summary>
    public PhoneFolderSync? PhoneSync { get; set; }

    public ExportViewModel(LibraryService library, ExportService export, PlaylistService? playlists = null, PreferencesService? prefs = null)
    {
        ExportPhoneCommand = new SafeRelayCommand(async () =>
        {
            var vm = new Dialogs.PhoneExportViewModel(library.GetAll(), playlists?.GetAll() ?? [], export, prefs ?? PreferencesService.Shared, PhoneSync);
            await DialogService.Instance.ShowDialogAsync<object?>(new Views.Dialogs.PhoneExportDialog(vm));
        }, errorScope: "phone-export");
        _library = library;
        _export = export;
        _playlists = playlists;
        ExportPlaylistsCommand = new SafeRelayCommand(async () => await ExportPlaylistsAsync(), errorScope: "export-playlists");

        ExportJsonCommand = new SafeRelayCommand(async () => await ExportAsync("json"), errorScope: "export");
        ExportCsvCommand = new SafeRelayCommand(async () => await ExportAsync("csv"), errorScope: "export");
        ExportM3uCommand = new SafeRelayCommand(async () => await ExportAsync("m3u8"), errorScope: "export");
        ExportFolderCommand = new SafeRelayCommand(async () => await ExportToFolderAsync(), errorScope: "export-folder");
    }

    private async Task ExportAsync(string format)
    {
        var window = Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop ? desktop.MainWindow : null;
        if (window == null) { ErrorReporter.Report(LocalizationService.Instance["Toast_Export_Failed"], "export"); return; }

        var file = await window.StorageProvider.SaveFileAsync(new FilePickerSaveOptions
        {
            Title = LocalizationService.Instance["Picker_ExportLibrary"],
            DefaultExtension = format,
            FileTypeChoices = new[] { new FilePickerFileType(format.ToUpper()) { Patterns = new[] { $"*.{format}" } } }
        });

        if (file == null) return;

        var path = file.Path.LocalPath;
        if (string.IsNullOrWhiteSpace(path)) { ErrorReporter.Report(LocalizationService.Instance["Toast_Export_Failed"], "export"); return; }

        try
        {
            var tracks = _library.GetAll();
            if (format == "json") _export.ExportToJson(tracks, path);
            else if (format == "csv") _export.ExportToCsv(tracks, path);
            else if (format == "m3u8" || format == "m3u")
            {
                var result = M3uWriter.Build(tracks, path, new M3uWriteOptions(RelativePaths: true));
                M3uWriter.WriteFile(path, result.Text);
                ToastService.Instance.Show(string.Format(LocalizationService.Instance["Toast_Export_M3u"], result.Written, result.SkippedMissing), ToastType.Success, durationMs: 4000, scope: "export");
                return;
            }

            ToastService.Instance.Show(string.Format(LocalizationService.Instance["Toast_Export_File"], tracks.Count, Path.GetFileName(path)), ToastType.Success, durationMs: 4000, scope: "export");
        }
        catch (Exception ex) { ErrorReporter.Report(ex, LocalizationService.Instance["Toast_Export_Failed"], "export"); }
    }

    /// <summary>File names for a batch of playlists: unsafe characters become _, an empty name becomes "Playlist", repeats get " (2)", " (3)"...</summary>
    public static List<string> PlaylistFileNames(IEnumerable<string> names)
    {
        // The folder may be copied to another system, so avoid what Windows forbids even when this OS allows it.
        var bad = Path.GetInvalidFileNameChars().Concat("\\/:*?\"<>|").ToArray();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();
        foreach (var name in names)
        {
            var safe = new string(name.Select(c => bad.Contains(c) ? '_' : c).ToArray()).Trim().TrimEnd('.');
            if (safe.Length == 0) safe = "Playlist";
            var file = safe + ".m3u8";
            for (var n = 2; !used.Add(file); n++) file = $"{safe} ({n}).m3u8";
            result.Add(file);
        }
        return result;
    }

    /// <summary>Writes every playlist as its own M3U file into a folder the user picks: a backup of the playlists.</summary>
    private async Task ExportPlaylistsAsync()
    {
        var window = Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop ? desktop.MainWindow : null;
        if (window == null || _playlists == null) return;
        var all = _playlists.GetAll().ToList();
        if (all.Count == 0) { ToastService.Instance.Show(LocalizationService.Instance["Toast_ExportPlaylists_None"], ToastType.Info, scope: "export-playlists"); return; }

        var folders = await window.StorageProvider.OpenFoldersAsync(new FolderPickerOpenOptions { Title = LocalizationService.Instance["Menu_ExportPlaylists"], AllowMultiple = false });
        if (folders.Count == 0) return;
        var dir = folders[0].Path.LocalPath;

        var names = PlaylistFileNames(all.Select(p => p.Name));
        var tracks = 0;
        for (var i = 0; i < all.Count; i++)
        {
            var path = Path.Combine(dir, names[i]);
            var result = M3uWriter.Build(all[i].Tracks, path, new M3uWriteOptions(RelativePaths: true, PlaylistName: all[i].Name));
            M3uWriter.WriteFile(path, result.Text);
            tracks += result.Written;
        }
        ToastService.Instance.Show(string.Format(LocalizationService.Instance["Toast_ExportPlaylists_Done"], all.Count, tracks), ToastType.Success, scope: "export-playlists");
    }

    private async Task ExportToFolderAsync()
    {
        var window = Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop ? desktop.MainWindow : null;
        if (window == null) return;

        var folders = await window.StorageProvider.OpenFoldersAsync(new FolderPickerOpenOptions
        {
            Title = LocalizationService.Instance["Picker_ExportFolder"],
            AllowMultiple = false
        });

        if (folders.Count == 0) return;
        var destDir = folders[0].Path.LocalPath;

        var tracks = _library.GetAll().Where(t => !string.IsNullOrEmpty(t.FilePath) && File.Exists(t.FilePath)).ToList();

        if (tracks.Count == 0)
        {
            ToastService.Instance.Show(LocalizationService.Instance["Toast_Export_NoLocal"], ToastType.Warning, scope: "export-folder");
            return;
        }

        var activity = ToastService.Instance.StartLiveActivity(LocalizationService.Instance["Toast_ExportFolder_Title"], Progress(0), isIndeterminate: false);
        string Progress(int done) => string.Format(LocalizationService.Instance["Toast_ExportFolder_Progress"], done, tracks.Count);

        try
        {
            // Runs on a pool thread inside ExportService.
            var result = await _export.ExportToFolderAsync(tracks, destDir,
                progress: new Progress<int>(done => ToastService.Instance.UpdateLiveActivity(activity, Progress(done), done * 100.0 / tracks.Count)));

            ToastService.Instance.CompleteLiveActivity(
                activity,
                string.Format(LocalizationService.Instance["Toast_ExportFolder_Done"], result.Copied, result.Skipped, result.Failed),
                lingerMs: 5000,
                finalType: result.Failed > 0 ? ToastType.Warning : ToastType.Success);
        }
        catch (Exception ex)
        {
            ToastService.Instance.Dismiss(activity);
            ErrorReporter.Report(ex, LocalizationService.Instance["Toast_Export_Failed"], "export-folder");
        }
    }
}