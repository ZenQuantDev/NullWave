using System;
using System.Runtime.InteropServices;
using Serilog;

namespace NullWave.Services;

/// <summary>
/// The stereo mode VLC gives a new audio output (its <c>stereo-mode</c> option). Switching a player to mono after its
/// output exists restarts the output, which cuts about half a second, and VLC 3 resets the mode for every new track.
/// Changing the default means each new output is created in the right mode, so there is no cut. libvlc has no call for
/// this, so it uses <c>config_PutInt</c> from libvlccore (part of VLC's plugin interface). Without it, mono still works
/// through the player, with the short cut at the start of a track.
/// </summary>
internal static class VlcStereoDefault
{
    private const string Option = "stereo-mode";
    internal const long Unset = 0, Mono = 7;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int GetTypeFn([MarshalAs(UnmanagedType.LPStr)] string name);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void PutIntFn(IntPtr obj, [MarshalAs(UnmanagedType.LPStr)] string name, long value);

    /// <summary>False when libvlccore or the option is not there; nothing is changed then.</summary>
    public static bool Set(bool mono)
    {
        var applied = TrySet(mono);
        Log.Information("[PlaybackService] VLC stereo default for new tracks: {Mode} ({Result})",
            mono ? "mono" : "stereo", applied ? "applied" : "not available");
        return applied;
    }

    private static bool TrySet(bool mono)
    {
        try
        {
            // Already loaded by libvlc; these names return that same copy.
            var names = OperatingSystem.IsLinux() ? new[] { "libvlccore.so.9", "libvlccore.so" } : new[] { "libvlccore" };
            foreach (var name in names)
            {
                if (!NativeLibrary.TryLoad(name, out var core)) continue;
                if (!NativeLibrary.TryGetExport(core, "config_GetType", out var getType)
                    || !NativeLibrary.TryGetExport(core, "config_PutInt", out var putInt)) return false;
                // Setting an option VLC does not know would crash it, so ask first.
                if (Marshal.GetDelegateForFunctionPointer<GetTypeFn>(getType)(Option) == 0) return false;
                Marshal.GetDelegateForFunctionPointer<PutIntFn>(putInt)(IntPtr.Zero, Option, mono ? Mono : Unset);
                return true;
            }
        }
        catch (Exception ex) { Log.Debug(ex, "[PlaybackService] VLC's stereo default could not be set"); }
        return false;
    }
}
