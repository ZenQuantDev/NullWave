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
/// file change, so a file that is still being copied is picked up when it is complete. Changing the folder in Settings
/// only moves the watch: a half-typed path must never import a big folder, so the first scan of a new folder is
/// <see cref="ScanNow"/>, called when the folder is picked with Browse.
/// </summary>
public sealed class InboxWatcher : IDisposable
{
    private readonly TimeSpan _quiet;
    private int _scanning;
    internal int BusyScans { get; private set; }
    private readonly LibraryService _library;
    private readonly PreferencesService _prefs;
    private readonly Action<RebuildResult> _imported;
    private readonly Timer _timer;
    private readonly object _lock = new();
    private FileSystemWatcher? _watcher;
    private string _folder = string.Empty;

    public InboxWatcher(LibraryService library, PreferencesService prefs, Action<RebuildResult> imported, TimeSpan? quiet = null)
    {
        _quiet = quiet ?? TimeSpan.FromSeconds(4);
        _library = library;
        _prefs = prefs;
        _imported = imported;
        _timer = new Timer(_ => Scan(), null, Timeout.Infinite, Timeout.Infinite);
        _prefs.Changed += OnPrefsChanged;
        Apply(scan: true);
    }

    private void OnPrefsChanged(System.Collections.Generic.HashSet<string> changed)
    {
        if (changed.Contains(nameof(Models.Preferences.InboxFolder))) Apply(scan: false);
    }

    /// <summary>Scans the inbox soon, for example right after the folder was picked.</summary>
    public void ScanNow() => Kick();

    private void Apply(bool scan)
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
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.DirectoryName };
                FileSystemEventHandler any = (_, _) => Kick();
                _watcher.Created += any; _watcher.Changed += any;
                _watcher.Renamed += (_, _) => Kick();
            }
            catch (Exception ex) { Log.Warning(ex, "[Inbox] cannot watch {Folder}", _folder); _watcher = null; return; }
        }
        if (scan) Kick();
    }

    private void Kick() { try { _timer.Change(_quiet, Timeout.InfiniteTimeSpan); } catch (ObjectDisposedException) { } }

    private void Scan()
    {
        string folder;
        lock (_lock) folder = _folder;
        if (folder.Length == 0) return;
        // One scan at a time: a second one would see the same unlinked files and add them twice.
        if (Interlocked.CompareExchange(ref _scanning, 1, 0) != 0) { Kick(); return; }
        try
        {
            var result = _library.ImportFolder(folder, remember: true, settle: _quiet);
            if (result.Added + result.Relinked > 0) _imported(result);
            // Finishing a copy need not raise another event, so look again. Only a few times: a torrent or an open editor
            // can hold a file for hours, and its own writes raise events anyway.
            BusyScans = result.Busy > 0 ? BusyScans + 1 : 0;
            if (BusyScans is > 0 and <= 10) Kick();
        }
        catch (Exception ex) { Log.Warning(ex, "[Inbox] scan of {Folder} failed", folder); }
        finally { Volatile.Write(ref _scanning, 0); }
    }

    public void Dispose()
    {
        _prefs.Changed -= OnPrefsChanged;
        _timer.Dispose();
        lock (_lock) { _watcher?.Dispose(); _watcher = null; }
    }
}
