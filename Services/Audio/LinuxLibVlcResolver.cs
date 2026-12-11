using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using Serilog;

namespace NullWave.Services;

/// <summary>
/// LibVLCSharp asks the runtime for "libvlc", which on Linux means the unversioned <c>libvlc.so</c>. Distributions
/// ship that name only in their development package (<c>vlc-devel</c>, <c>libvlc-dev</c>); the normal VLC package has
/// just <c>libvlc.so.5</c>. Without help, a clean Fedora or Debian with VLC installed says "audio engine unavailable".
/// This resolver also tries the versioned names, by plain name and in the usual library folders.
/// </summary>
internal static class LinuxLibVlcResolver
{
    private static readonly string[] Folders =
    [
        "/usr/lib64", "/usr/lib/x86_64-linux-gnu", "/usr/lib/aarch64-linux-gnu", "/usr/lib", "/usr/local/lib",
        "/usr/lib64/vlc", "/usr/lib/vlc",
    ];

    private static bool _installed;

    /// <summary>The file names to try for a native library name, best first: the versioned VLC 3 name, then the plain one.</summary>
    internal static IReadOnlyList<string> Names(string libraryName) => libraryName switch
    {
        "libvlc" => ["libvlc.so.5", "libvlc.so"],
        "libvlccore" => ["libvlccore.so.9", "libvlccore.so"],
        _ => [],
    };

    /// <summary>Every candidate in the order it is tried: bare names first (the loader's own search path), then each folder.</summary>
    internal static IEnumerable<string> Candidates(string libraryName, IEnumerable<string>? folders = null)
    {
        var names = Names(libraryName);
        foreach (var name in names) yield return name;
        foreach (var folder in folders ?? Folders)
            foreach (var name in names) yield return folder.TrimEnd('/') + "/" + name;
    }

    public static void Install()
    {
        if (_installed || !OperatingSystem.IsLinux()) return;
        _installed = true;
        try
        {
            NativeLibrary.SetDllImportResolver(typeof(LibVLCSharp.Shared.LibVLC).Assembly, Resolve);
        }
        catch (InvalidOperationException)
        {
            Log.Debug("[PlaybackService] A native-library resolver is already set for LibVLCSharp; leaving it");
        }
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr GetVersionFn();

    /// <summary>The version string libvlc reports about itself (e.g. "3.0.24 Vetinari"), or null if it cannot be loaded.</summary>
    internal static string? LibraryVersion()
    {
        if (!OperatingSystem.IsLinux()) return null;
        foreach (var candidate in Candidates("libvlc"))
        {
            if (!NativeLibrary.TryLoad(candidate, out var handle)) continue;
            try
            {
                if (!NativeLibrary.TryGetExport(handle, "libvlc_get_version", out var fn)) continue;
                var text = Marshal.GetDelegateForFunctionPointer<GetVersionFn>(fn)();
                return text == IntPtr.Zero ? null : Marshal.PtrToStringUTF8(text);
            }
            catch (Exception ex) when (ex is MarshalDirectiveException or ArgumentException or DllNotFoundException)
            {
                Log.Debug(ex, "[PlaybackService] Could not read the libvlc version");
            }
        }
        return null;
    }

    private static IntPtr Resolve(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
    {
        foreach (var candidate in Candidates(libraryName))
        {
            if (NativeLibrary.TryLoad(candidate, out var handle))
            {
                Log.Debug("[PlaybackService] Loaded {Library} as {Candidate}", libraryName, candidate);
                return handle;
            }
        }
        return IntPtr.Zero; // not ours, or not found: the runtime's own search runs next
    }
}
