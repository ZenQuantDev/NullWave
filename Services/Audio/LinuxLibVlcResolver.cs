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
    // The runtime asks again for every libvlc function it binds, so a loaded library is remembered (and logged once).
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, IntPtr> Loaded = new();

    internal delegate bool TryLoadFn(string name, out IntPtr handle);

    /// <summary>The handle for a VLC library, loading it at most once. Zero when no candidate loads (not remembered,
    /// so installing VLC while the app runs can still work).</summary>
    internal static IntPtr Load(string libraryName, TryLoadFn tryLoad)
    {
        if (Loaded.TryGetValue(libraryName, out var known)) return known;
        foreach (var candidate in Candidates(libraryName))
        {
            if (!tryLoad(candidate, out var handle)) continue;
            if (Loaded.TryAdd(libraryName, handle))
                Log.Debug("[PlaybackService] Loaded {Library} as {Candidate}", libraryName, candidate);
            return handle;
        }
        return IntPtr.Zero;
    }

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

    /// <summary>On Linux, installs a resolver (once) so the app can find the system's libvlc library; does nothing elsewhere.</summary>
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
        var handle = Load("libvlc", NativeLibrary.TryLoad);
        if (handle == IntPtr.Zero || !NativeLibrary.TryGetExport(handle, "libvlc_get_version", out var fn)) return null;
        try
        {
            var text = Marshal.GetDelegateForFunctionPointer<GetVersionFn>(fn)();
            return text == IntPtr.Zero ? null : Marshal.PtrToStringUTF8(text);
        }
        catch (Exception ex) when (ex is MarshalDirectiveException or ArgumentException)
        {
            Log.Debug(ex, "[PlaybackService] Could not read the libvlc version");
            return null;
        }
    }

    // Zero means "not ours, or not found": the runtime's own search runs next.
    private static IntPtr Resolve(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
        => Load(libraryName, NativeLibrary.TryLoad);
}
