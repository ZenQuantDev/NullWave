using System;
using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.Win32;
using NullWave.ViewModels;
using Serilog;

namespace NullWave.Services;

/// <summary>Previous / play-pause / next buttons under the taskbar preview of the window. Windows only.</summary>
public sealed class ThumbnailButtons : IDisposable
{
    internal const uint Previous = 1, PlayPause = 2, Next = 3;
    private const int WmCommand = 0x0111, ThbnClicked = 0x1800;
    private const int Size = 32;

    /// <summary>The button id a WM_COMMAND message from the thumbnail toolbar carries, or null for any other message.</summary>
    internal static uint? ClickedButton(uint msg, nint wParam) =>
        msg == WmCommand && ((long)wParam >> 16 & 0xFFFF) == ThbnClicked ? (uint)((long)wParam & 0xFFFF) : null;

    /// <summary>A white 32x32 glyph: 'P' previous, 'N' next, '>' play, '|' pause. Alpha 0 elsewhere.</summary>
    internal static uint[] Glyph(char kind)
    {
        var px = new uint[Size * Size];
        for (var y = 0; y < Size; y++)
            for (var x = 0; x < Size; x++)
            {
                var dy = Math.Abs(y - 15.5);
                bool on = kind switch
                {
                    '>' => x is >= 10 and <= 25 && dy <= (25.5 - x) * 0.7,
                    '|' => (x is >= 9 and <= 13 or >= 19 and <= 23) && y is >= 8 and <= 23,
                    'N' => (x is >= 7 and <= 20 && dy <= (20.5 - x) * 0.75) || (x is >= 22 and <= 25 && y is >= 8 and <= 23),
                    _ => (x is >= 11 and <= 24 && dy <= (x - 10.5) * 0.75) || (x is >= 6 and <= 9 && y is >= 8 and <= 23),
                };
                if (on) px[y * Size + x] = 0xFFFFFFFF;
            }
        return px;
    }

    private readonly PlayerViewModel _player;
    private readonly nint _hwnd;
    private readonly TaskbarProgress.ITaskbarList3 _list;
    private readonly nint _prev, _next, _play, _pause;
    private readonly Window _window;
    private readonly uint _buttonCreatedMsg = RegisterWindowMessage("TaskbarButtonCreated");
    private bool _added;
    private bool _disposed;

    /// <summary>Adds the player buttons to the taskbar preview; null where that does not exist.</summary>
    public static ThumbnailButtons? Start(PlayerViewModel player, Window window, nint hwnd)
    {
        if (!OperatingSystem.IsWindows() || hwnd == 0) return null;
        try { return new ThumbnailButtons(player, window, hwnd); }
        catch (Exception ex) { Log.Warning(ex, "[Taskbar] thumbnail buttons unavailable"); return null; }
    }

    private ThumbnailButtons(PlayerViewModel player, Window window, nint hwnd)
    {
        _player = player;
        _window = window;
        _hwnd = hwnd;
        _list = (TaskbarProgress.ITaskbarList3)new TaskbarProgress.TaskbarListClass();
        _list.HrInit();
        var color = SystemUsesLightTheme() ? 0xFF202020u : 0xFFFFFFFFu;   // the thumbnail toolbar follows the taskbar theme
        _prev = MakeIcon(Glyph('P'), color); _next = MakeIcon(Glyph('N'), color); _play = MakeIcon(Glyph('>'), color); _pause = MakeIcon(Glyph('|'), color);
        Win32Properties.AddWndProcHookCallback(window, OnWndProc);
        AddButtons();   // may be too early; Windows then sends TaskbarButtonCreated and we try again
        _player.PropertyChanged += OnPlayerChanged;
    }

    private TaskbarProgress.ThumbButton[] Buttons() =>
    [
        Button(Previous, _prev, "MiniPlayer_Tooltip_Previous"),
        Button(PlayPause, _player.IsPlaying ? _pause : _play, "MiniPlayer_Tooltip_PlayPause"),
        Button(Next, _next, "MiniPlayer_Tooltip_Next"),
    ];

    private static TaskbarProgress.ThumbButton Button(uint id, nint icon, string tipKey)
    {
        var tip = LocalizationService.Instance[tipKey];
        return new TaskbarProgress.ThumbButton { Mask = 2 | 4 | 8, Id = id, Icon = icon, Tip = tip.Length > 259 ? tip[..259] : tip, Flags = 0 };
    }

    /// <summary>Windows accepts the buttons only once the taskbar button exists, and sends the message again after an Explorer restart.</summary>
    private void AddButtons()
    {
        try { _list.ThumbBarAddButtons(_hwnd, 3, Buttons()); _added = true; }
        catch (Exception ex) { _added = false; Log.Debug(ex, "[Taskbar] thumbnail buttons not added yet"); }
    }

    private nint OnWndProc(nint hWnd, uint msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == _buttonCreatedMsg && _buttonCreatedMsg != 0) { AddButtons(); return 0; }
        if (ClickedButton(msg, wParam) is not { } id) return 0;
        handled = true;
        Dispatcher.UIThread.Post(() =>
        {
            var command = id switch { Previous => _player.PreviousTrackCommand, Next => _player.NextTrackCommand, _ => _player.PlayPauseCommand };
            if (command.CanExecute(null)) command.Execute(null);
        });
        return 0;
    }

    private void OnPlayerChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(PlayerViewModel.IsPlaying)) return;
        Dispatcher.UIThread.Post(() =>
        {
            if (_disposed || !_added) return;
            try { _list.ThumbBarUpdateButtons(_hwnd, 3, Buttons()); }
            catch (Exception ex) { Log.Debug(ex, "[Taskbar] thumbnail button update failed"); }
        });
    }

    public void Dispose()
    {
        _disposed = true;
        _player.PropertyChanged -= OnPlayerChanged;
        try { Win32Properties.RemoveWndProcHookCallback(_window, OnWndProc); } catch { }
        foreach (var icon in new[] { _prev, _next, _play, _pause }) if (icon != 0) DestroyIcon(icon);
    }

    internal const string ThemeKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    private static bool SystemUsesLightTheme()
    {
        if (!OperatingSystem.IsWindows()) return false;
        try { return Microsoft.Win32.Registry.GetValue(ThemeKey, "SystemUsesLightTheme", 0) is 1; }
        catch { return false; }
    }

    private static nint MakeIcon(uint[] mask01, uint argb)
    {
        var pixels = Array.ConvertAll(mask01, p => p == 0 ? 0u : argb);
        var color = CreateBitmap(Size, Size, 1, 32, pixels);
        var mask = CreateBitmap(Size, Size, 1, 1, new byte[Size * Size / 8]);
        var info = new IconInfo { IsIcon = true, Mask = mask, Color = color };
        var icon = CreateIconIndirect(ref info);
        DeleteObject(color); DeleteObject(mask);
        return icon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IconInfo { [MarshalAs(UnmanagedType.Bool)] public bool IsIcon; public uint XHot, YHot; public nint Mask, Color; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessage(string name);
    [DllImport("gdi32.dll")] private static extern nint CreateBitmap(int w, int h, uint planes, uint bits, [In] uint[] data);
    [DllImport("gdi32.dll")] private static extern nint CreateBitmap(int w, int h, uint planes, uint bits, [In] byte[] data);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint obj);
    [DllImport("user32.dll")] private static extern nint CreateIconIndirect(ref IconInfo info);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(nint icon);
}
