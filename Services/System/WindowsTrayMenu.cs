using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia.Threading;

namespace NullWave.Services;

/// <summary>One line of the tray menu. No <see cref="Text"/>: a separator. No <see cref="Run"/>: a grey line that only informs.</summary>
internal sealed record TrayEntry(string? Text = null, Action? Run = null, bool? Checked = null);

/// <summary>
/// The tray menu drawn by Windows itself. Avalonia draws its own menu window on a right click and has no event for it, so the
/// click is taken from Avalonia's message window first. When that window or message changes in a later Avalonia, its menu shows instead.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class WindowsTrayMenu : IDisposable
{
    private const uint WmTrayMouse = 0x400 + 1024; // Avalonia's TrayIconImpl.WM_TRAYMOUSE
    private const int WmRButtonUp = 0x205;
    private const uint MfGrayed = 0x1, MfChecked = 0x8, MfSeparator = 0x800;
    private const uint TpmRightButton = 0x2, TpmReturnCmd = 0x100;

    private readonly Func<IReadOnlyList<TrayEntry>> _entries;
    private readonly SubclassProc _proc; // kept in a field: Windows calls it for as long as the icon lives
    private readonly IntPtr _window;
    private bool _open;

    /// <summary>Call on the UI thread, after Avalonia has started.</summary>
    public WindowsTrayMenu(Func<IReadOnlyList<TrayEntry>> entries)
    {
        _entries = entries;
        _proc = OnMessage;
        _window = FindMessageWindow();
        if (_window != IntPtr.Zero) SetWindowSubclass(_window, _proc, 1, 0);
        UseSystemTheme();
    }

    private static IntPtr FindMessageWindow()
    {
        var found = IntPtr.Zero;
        var name = new char[64];
        EnumThreadWindows(GetCurrentThreadId(), (window, _) =>
        {
            var length = GetClassName(window, name, name.Length);
            if (!new string(name, 0, length).StartsWith("AvaloniaMessageWindow", StringComparison.Ordinal)) return true;
            found = window;
            return false;
        }, 0);
        return found;
    }

    /// <summary>Lets menus follow the dark mode of Windows. There is no public call for it; without it the menu is light.</summary>
    private static void UseSystemTheme()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18362)) return;
        try { SetPreferredAppMode(1); FlushMenuThemes(); }
        catch (EntryPointNotFoundException) { }
    }

    private nint OnMessage(IntPtr window, uint message, nint wParam, nint lParam, nuint id, nuint data)
    {
        if (message != WmTrayMouse || (int)lParam != WmRButtonUp) return DefSubclassProc(window, message, wParam, lParam);
        // An exception must not leave this method: Windows called it.
        try { Show(); }
        catch (Exception ex) { Serilog.Log.Warning(ex, "The tray menu could not be shown"); }
        return 0;
    }

    /// <summary>Shows the menu at the mouse pointer. Blocks until it is closed.</summary>
    public void Show()
    {
        if (_open) return;
        var entries = _entries();
        var menu = CreatePopupMenu();
        _open = true;
        try
        {
            for (var i = 0; i < entries.Count; i++)
            {
                var (text, run, isChecked) = entries[i];
                if (text == null) { AppendMenu(menu, MfSeparator, 0, null); continue; }
                var flags = (run == null ? MfGrayed : 0) | (isChecked == true ? MfChecked : 0);
                AppendMenu(menu, flags, (nuint)(i + 1), text.Replace("&", "&&").Replace('\t', ' '));
            }
            GetCursorPos(out var at);
            SetForegroundWindow(_window); // without this a click elsewhere does not close the menu
            var picked = TrackPopupMenuEx(menu, TpmRightButton | TpmReturnCmd, at.X, at.Y, _window, IntPtr.Zero);
            PostMessage(_window, 0, 0, 0);
            if (picked > 0 && entries[picked - 1].Run is { } action) Dispatcher.UIThread.Post(action);
        }
        finally
        {
            _open = false;
            DestroyMenu(menu);
        }
    }

    public void Dispose()
    {
        if (_window != IntPtr.Zero) RemoveWindowSubclass(_window, _proc, 1);
    }

    private delegate nint SubclassProc(IntPtr window, uint message, nint wParam, nint lParam, nuint id, nuint data);
    private delegate bool EnumWindowProc(IntPtr window, nint lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }

    [DllImport("comctl32.dll")] private static extern bool SetWindowSubclass(IntPtr window, SubclassProc proc, nuint id, nuint data);
    [DllImport("comctl32.dll")] private static extern bool RemoveWindowSubclass(IntPtr window, SubclassProc proc, nuint id);
    [DllImport("comctl32.dll")] private static extern nint DefSubclassProc(IntPtr window, uint message, nint wParam, nint lParam);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] private static extern bool EnumThreadWindows(uint threadId, EnumWindowProc proc, nint lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, [Out] char[] name, int length);
    [DllImport("user32.dll")] private static extern IntPtr CreatePopupMenu();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool AppendMenu(IntPtr menu, uint flags, nuint id, string? text);
    [DllImport("user32.dll")] private static extern bool DestroyMenu(IntPtr menu);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern int TrackPopupMenuEx(IntPtr menu, uint flags, int x, int y, IntPtr window, IntPtr parameters);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, uint message, nint wParam, nint lParam);
    [DllImport("uxtheme.dll", EntryPoint = "#135")] private static extern int SetPreferredAppMode(int mode);
    [DllImport("uxtheme.dll", EntryPoint = "#136")] private static extern void FlushMenuThemes();
}
