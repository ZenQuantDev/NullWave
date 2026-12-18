using System;
using System.Runtime.InteropServices;

namespace NullWave.Helpers;

/// <summary>The operating system's "show animations" choice. Windows only; elsewhere animations count as on.</summary>
public static class SystemMotion
{
    private const uint SPI_GETCLIENTAREAANIMATION = 0x1042;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(uint action, uint param, ref bool value, uint winIni);

    /// <summary>Whether the user allows animations: reads the Windows setting, and is true elsewhere or if it can't be read.</summary>
    public static bool AnimationsEnabled()
    {
        if (!OperatingSystem.IsWindows()) return true;
        var on = true;
        try { return SystemParametersInfo(SPI_GETCLIENTAREAANIMATION, 0, ref on, 0) ? on : true; }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { return true; }
    }
}
