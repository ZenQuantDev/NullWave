using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Services;
using Serilog;

namespace NullWave.Services;

/// <summary>
/// Watches the inbox folder: audio files dropped into it are added to the library where they lie (nothing is moved or
/// copied). Scans once when started or when the folder changes in Settings, then again a few seconds after the last
/// file change, so a file that is still being copied is picked up when it is complete.
/// </summary>
public sealed class InboxWatcher : IDisposable
{
    private static readonly TimeSpan Quiet = TimeSpan.FromSeconds(4);
    private readonly LibraryService _library;
    private readonly PreferencesService _prefs;
    private readonly Action<RebuildResult> _imported;
    private readonly Timer _timer;
    private readonly object _lock = new();
    private FileSystemWatcher? _watcher;
    private string _folder = string.Empty;

    public InboxWatcher(LibraryService library, PreferencesService prefs, Action<RebuildResult> imported)
    {
        _library = library;
        _prefs = prefs;
        _imported = imported;
        _timer = new Timer(_ => Scan(), null, Timeout.Infinite, Timeout.Infinite);
        _prefs.Changed += OnPrefsChanged;
        Apply();
    }

    private void OnPrefsChanged(System.Collections.Generic.HashSet<string> changed)
    {
        if (changed.Contains(nameof(Models.Preferences.InboxFolder))) Apply();
    }

    private void Apply()
    {
        lock (_lock)
        {
            _watcher?.Dispose();
            _watcher = null;
            _folder = _prefs.Current.InboxFolder?.Trim() ?? string.Empty;
            if (_folder.Length == 0 || !Directory.Exists(_folder)) return;
            try
            {
                _watcher = new FileSystemWatcher(_folder) { IncludeSubdirectories = true, EnableRaisingEvents = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.DirectoryName };
                FileSystemEventHandler any = (_, _) => Kick();
                _watcher.Created += any; _watcher.Changed += any;
                _watcher.Renamed += (_, _) => Kick();
            }
            catch (Exception ex) { Log.Warning(ex, "[Inbox] cannot watch {Folder}", _folder); _watcher = null; return; }
        }
        Kick();
    }

    private void Kick() => _timer.Change(Quiet, Timeout.InfiniteTimeSpan);

    private void Scan()
    {
        string folder;
        lock (_lock) folder = _folder;
        if (folder.Length == 0) return;
        try
        {
            var result = _library.ImportFolder(folder);
            if (result.Added + result.Relinked > 0) _imported(result);
        }
        catch (Exception ex) { Log.Warning(ex, "[Inbox] scan of {Folder} failed", folder); }
    }

    public void Dispose()
    {
        _prefs.Changed -= OnPrefsChanged;
        _timer.Dispose();
        lock (_lock) { _watcher?.Dispose(); _watcher = null; }
    }
}
