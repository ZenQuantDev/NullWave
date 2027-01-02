using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace NullWave.Taskbar;

/// <summary>Where the icons on the desktop are, asked from Explorer as Microsoft documents it (IFolderView). Only read, never moved.</summary>
internal static class DesktopIcons
{
    private static Task<List<(int Left, int Top, int Right, int Bottom)>>? _now;

    /// <summary>In real pixels. On a thread of its own, as Explorer may answer slowly; it refuses the threads of Task.Run (they are MTA). Who asks while it is being read gets the same answer.</summary>
    public static Task<List<(int Left, int Top, int Right, int Bottom)>> ReadAsync()
    {
        if (_now is { IsCompleted: false } now) return now;
        var done = new TaskCompletionSource<List<(int Left, int Top, int Right, int Bottom)>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() => done.SetResult(Read())) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return _now = done.Task;
    }

    /// <summary>Empty when they are hidden or cannot be read: the card stays where the user wants it.</summary>
    private static List<(int Left, int Top, int Right, int Bottom)> Read()
    {
        var found = new List<(int, int, int, int)>();
        try
        {
            var windows = Activator.CreateInstance(Type.GetTypeFromCLSID(new("9BA05972-F6A8-11CF-A442-00A0C90A8F39"))!)!; // ShellWindows
            var byRef = new ParameterModifier(5);
            (byRef[0], byRef[1], byRef[3]) = (true, true, true);
            const int desktop = 8, needDispatch = 1;
            var shell = windows.GetType().InvokeMember("FindWindowSW", BindingFlags.InvokeMethod, null, windows, [0, null, desktop, 0, needDispatch], [byRef], null, null);
            if (shell is not IServiceProvider provider) return found;
            var (browserService, browserType) = (new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"), typeof(IShellBrowser).GUID);
            provider.QueryService(ref browserService, ref browserType, out var browser);
            ((IShellBrowser)browser).QueryActiveShellView(out var view);
            ((IShellView)view).GetWindow(out var window);
            var list = FindWindowEx(window, IntPtr.Zero, "SysListView32", null);
            if (!IsWindowVisible(list) || !GetWindowRect(list, out var at)) return found;
            var folder = (IFolderView)view;
            const uint all = 2;
            folder.ItemCount(all, out var count);
            folder.GetSpacing(out var cell);
            for (var i = 0; i < count; i++)
            {
                folder.Item(i, out var item);
                try
                {
                    folder.GetItemPosition(item, out var p);
                    // The place is the picture's corner; its cell begins a little to the left of it, and the name is below.
                    var (left, top) = (at.Left + p.X - cell.X / 5, at.Top + p.Y);
                    found.Add((left, top, left + cell.X, top + cell.Y));
                }
                finally { Marshal.FreeCoTaskMem(item); }
            }
        }
        // Explorer may be starting or ending, and another shell may not know this at all.
        catch (Exception ex) { Console.Error.WriteLine(ex.Message); }
        return found;
    }

    [StructLayout(LayoutKind.Sequential)] private struct Place { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }

    [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IServiceProvider { void QueryService(ref Guid service, ref Guid type, [MarshalAs(UnmanagedType.IUnknown)] out object found); }

    [ComImport, Guid("000214E3-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellView { void GetWindow(out IntPtr window); }

    // The methods before the wanted one only keep its place in the table.
    [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellBrowser
    {
        void M1(); void M2(); void M3(); void M4(); void M5(); void M6(); void M7(); void M8(); void M9(); void M10(); void M11(); void M12();
        void QueryActiveShellView([MarshalAs(UnmanagedType.IUnknown)] out object view);
    }

    [ComImport, Guid("CDE725B0-CCC9-4519-917E-325D72FAB4CE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFolderView
    {
        void M1(); void M2(); void M3();
        void Item(int index, out IntPtr item);
        void ItemCount(uint which, out int count);
        void M6(); void M7(); void M8();
        void GetItemPosition(IntPtr item, out Place place);
        void GetSpacing(out Place cell);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string type, string? name);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Rect rect);
}
