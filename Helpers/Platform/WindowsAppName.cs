using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Runtime.Versioning;
using System.Text;
using Serilog;

namespace NullWave.Helpers;

/// <summary>
/// Windows takes the name in its media flyout from a Start menu shortcut that carries the process's app id.
/// The installer makes one; a build run without installing has none and shows "Unknown app", so it makes its own.
/// </summary>
[SupportedOSPlatform("windows")]
public static class WindowsAppName
{
    /// <summary>For a portable or dev run on Windows, creates a Start Menu shortcut ("NullWave (portable)" or "NullWave (dev)") with its own app id so Windows shows a proper app name. Skipped when installed or run with a scratch home.</summary>
    public static void Ensure(bool devMode)
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (exe == null || !Path.GetFileName(exe).StartsWith("NullWave", StringComparison.OrdinalIgnoreCase)) return;
            if (File.Exists(Path.Combine(AppContext.BaseDirectory, "..", "Update.exe"))) return; // installed
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("NULLWAVE_HOME"))) return; // scratch and test runs

            var (id, name) = devMode ? ("NullWave.Dev", "NullWave (dev)") : ("NullWave.Portable", "NullWave (portable)");
            var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), name + ".lnk");
            Write(path, exe, devMode ? "--dev" : "", id);
            SetCurrentProcessExplicitAppUserModelID(id);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[WindowsAppName] Could not create the Start menu shortcut");
        }
    }

    /// <summary>Writes the shortcut file with the exe, its arguments and the app id.</summary>
    internal static void Write(string path, string exe, string arguments, string appId)
    {
        var link = (IShellLinkW)new ShellLink();
        link.SetPath(exe);
        link.SetArguments(arguments);
        link.SetWorkingDirectory(Path.GetDirectoryName(exe)!);

        var store = (IPropertyStore)link;
        var key = new PropertyKey { Format = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Id = 5 }; // System.AppUserModel.ID
        var value = new PropVariant { Type = 31 /* VT_LPWSTR */, Pointer = Marshal.StringToCoTaskMemUni(appId) };
        try
        {
            store.SetValue(ref key, ref value);
            store.Commit();
        }
        finally { Marshal.FreeCoTaskMem(value.Pointer); }

        ((IPersistFile)link).Save(path, true);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SetCurrentProcessExplicitAppUserModelID(string appId);

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink { }

    // The vtable order is fixed by Windows, so every method up to the last one used is listed.
    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int max, IntPtr findData, uint flags);
        void GetIDList(out IntPtr list);
        void SetIDList(IntPtr list);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int max);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder dir, int max);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string dir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int max);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
        void GetHotkey(out short hotkey);
        void SetHotkey(short hotkey);
        void GetShowCmd(out int show);
        void SetShowCmd(int show);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int max, out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
        void Resolve(IntPtr hwnd, uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        void GetCount(out uint count);
        void GetAt(uint index, out PropertyKey key);
        void GetValue(ref PropertyKey key, out PropVariant value);
        void SetValue(ref PropertyKey key, ref PropVariant value);
        void Commit();
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct PropertyKey { public Guid Format; public uint Id; }

    // PROPVARIANT: type, three reserved words, then a union of two pointers' size.
    [StructLayout(LayoutKind.Sequential)]
    private struct PropVariant { public ushort Type, R1, R2, R3; public IntPtr Pointer, Unused; }
}
