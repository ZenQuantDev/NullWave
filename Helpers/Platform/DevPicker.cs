using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Platform.Storage;
using Serilog;

namespace NullWave.Helpers;

/// <summary>
/// File and folder pickers, with a queue the dev control channel can fill so automated tests never meet an
/// OS dialog. The queue is empty unless a dev "pick" command filled it, so normal use opens the real picker.
/// </summary>
public static class DevPicker
{
    private static readonly ConcurrentQueue<string[]> Next = new();

    /// <summary>The paths the next picker returns; an empty array means "the user cancelled".</summary>
    public static void Enqueue(string[] paths) => Next.Enqueue(paths);

    private static string[]? Take() => Next.TryDequeue(out var paths) ? paths : null;

    /// <summary>Opens the file picker, unless the dev channel queued paths: then it returns those files without showing a dialog (so automated tests can run).</summary>
    public static async Task<IReadOnlyList<IStorageFile>> OpenFilesAsync(this IStorageProvider storage, FilePickerOpenOptions options)
    {
        if (Take() is not { } paths) return await storage.OpenFilePickerAsync(options);
        var files = new List<IStorageFile>();
        foreach (var path in paths)
            if (await storage.TryGetFileFromPathAsync(path) is { } file) files.Add(file);
            else Log.Warning("[DevPicker] No such file: {Path}", path);
        return files;
    }

    /// <summary>Same for the folder picker.</summary>
    public static async Task<IReadOnlyList<IStorageFolder>> OpenFoldersAsync(this IStorageProvider storage, FolderPickerOpenOptions options)
    {
        if (Take() is not { } paths) return await storage.OpenFolderPickerAsync(options);
        var folders = new List<IStorageFolder>();
        foreach (var path in paths)
            if (await storage.TryGetFolderFromPathAsync(path) is { } folder) folders.Add(folder);
            else Log.Warning("[DevPicker] No such folder: {Path}", path);
        return folders;
    }

    /// <summary>Same for the save dialog: with queued paths it returns the existing file untouched, or creates the file in its folder.</summary>
    public static async Task<IStorageFile?> SaveFileAsync(this IStorageProvider storage, FilePickerSaveOptions options)
    {
        if (Take() is not { } paths) return await storage.SaveFilePickerAsync(options);
        if (paths.Length == 0) return null;
        // An existing file is returned untouched, so the app's own replace logic is what gets tested.
        if (File.Exists(paths[0])) return await storage.TryGetFileFromPathAsync(paths[0]);
        var folder = await storage.TryGetFolderFromPathAsync(Path.GetDirectoryName(Path.GetFullPath(paths[0]))!);
        return folder == null ? null : await folder.CreateFileAsync(Path.GetFileName(paths[0]));
    }
}
