using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Serilog;

namespace NullWave.Services;

public enum TaskbarState { None = 0, Indeterminate = 1, Normal = 2, Error = 4 }

/// <summary>Shows download progress on the Windows taskbar icon. Does nothing on other systems.</summary>
public sealed class TaskbarProgress : IDisposable
{
    /// <summary>One bar for all running downloads: the mean of their fractions (0-1). No downloads: no bar.</summary>
    public static (TaskbarState State, double Fraction) Compute(IReadOnlyCollection<float> active, bool anyFailedRecently)
    {
        if (active.Count == 0) return (anyFailedRecently ? TaskbarState.Error : TaskbarState.None, anyFailedRecently ? 1 : 0);
        var mean = active.Average();
        return mean <= 0.001f ? (TaskbarState.Indeterminate, 0) : (TaskbarState.Normal, Math.Clamp(mean, 0, 1));
    }

    private readonly DownloadService _downloads;
    private readonly nint _hwnd;
    private readonly Dictionary<string, float> _active = new();
    private readonly object _lock = new();
    private ITaskbarList3? _list;
    private long _lastPush; // Environment.TickCount64
    private bool _failed;

    /// <summary>Shows download progress on the taskbar button; null where that does not exist.</summary>
    public static TaskbarProgress? Start(DownloadService downloads, nint hwnd)
        => OperatingSystem.IsWindows() && hwnd != 0 ? new TaskbarProgress(downloads, hwnd) : null;

    private TaskbarProgress(DownloadService downloads, nint hwnd)
    {
        _downloads = downloads;
        _hwnd = hwnd;
        try { _list = (ITaskbarList3)new TaskbarListClass(); _list.HrInit(); }
        catch (Exception ex) { Log.Warning(ex, "[Taskbar] progress unavailable"); _list = null; return; }
        _downloads.ProgressChanged += OnProgress;
        _downloads.DownloadCompleted += OnDone;
        _downloads.DownloadFailed += OnFailed;
    }

    private void OnProgress(string id, float fraction) { lock (_lock) { _active[id] = fraction; _failed = false; } Push(false); }
    private void OnDone(string id, string path, bool interactive) { lock (_lock) { _active.Remove(id); _failed = false; } Push(true); }
    private void OnFailed(string id, string error, bool interactive) { lock (_lock) { _active.Remove(id); _failed = error != "Cancelled"; } Push(true); }

    /// <summary>At most about four updates a second, except when a download ends.</summary>
    private void Push(bool force)
    {
        (TaskbarState State, double Fraction) s;
        lock (_lock)
        {
            if (!force && Environment.TickCount64 - _lastPush < 250) return;
            _lastPush = Environment.TickCount64;
            s = Compute(_active.Values.ToList(), _failed);
        }
        try
        {
            _list?.SetProgressState(_hwnd, (int)s.State);
            if (s.State is TaskbarState.Normal or TaskbarState.Error)
                _list?.SetProgressValue(_hwnd, (ulong)(s.Fraction * 1000), 1000);
        }
        catch (Exception ex) { Log.Debug(ex, "[Taskbar] update failed"); }
    }

    public void Dispose()
    {
        _downloads.ProgressChanged -= OnProgress;
        _downloads.DownloadCompleted -= OnDone;
        _downloads.DownloadFailed -= OnFailed;
        try { _list?.SetProgressState(_hwnd, 0); } catch { }
        _list = null;
    }

    [ComImport, Guid("56FDF344-FD6D-11d0-958A-006097C9A090"), ClassInterface(ClassInterfaceType.None)]
    internal class TaskbarListClass { }

    // The vtable order is fixed by Windows (ITaskbarList, ITaskbarList2, then ITaskbarList3), so every method is listed.
    [ComImport, Guid("ea1afb91-9e28-4b86-90e9-9e9f8a5eefaf"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ITaskbarList3
    {
        void HrInit();
        void AddTab(nint hwnd);
        void DeleteTab(nint hwnd);
        void ActivateTab(nint hwnd);
        void SetActiveAlt(nint hwnd);
        void MarkFullscreenWindow(nint hwnd, [MarshalAs(UnmanagedType.Bool)] bool fullscreen);
        void SetProgressValue(nint hwnd, ulong completed, ulong total);
        void SetProgressState(nint hwnd, int flags);
        void RegisterTab(nint hwndTab, nint hwndMdi);
        void UnregisterTab(nint hwndTab);
        void SetTabOrder(nint hwndTab, nint hwndInsertBefore);
        void SetTabActive(nint hwndTab, nint hwndMdi, uint reserved);
        void ThumbBarAddButtons(nint hwnd, uint count, [MarshalAs(UnmanagedType.LPArray)] ThumbButton[] buttons);
        void ThumbBarUpdateButtons(nint hwnd, uint count, [MarshalAs(UnmanagedType.LPArray)] ThumbButton[] buttons);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct ThumbButton
    {
        public uint Mask;      // 2 = icon, 4 = tooltip, 8 = flags
        public uint Id;
        public uint Bitmap;
        public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Tip;
        public uint Flags;
    }
}
