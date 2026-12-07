using System;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;
using Serilog;

namespace NullWave.Helpers;

/// <summary>Registers nullwave:// for the installed app only (Velopack hooks on Windows, AppImage start on Linux).</summary>
public static class UriSchemeRegistrar
{
    public const string WindowsKey = @"Software\Classes\nullwave";
    public const string DesktopFileName = "nullwave-url.desktop";

    public static string WindowsCommand(string exePath) => $"\"{exePath}\" \"%1\"";

    // Desktop entry spec quoting: backslash-escape " ` $ \ and double a literal %.
    public static string DesktopEntry(string exePath) =>
        "[Desktop Entry]\nType=Application\nName=NullWave\n" +
        $"Exec=\"{exePath.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("`", "\\`").Replace("$", "\\$").Replace("%", "%%")}\" %u\n" +
        "NoDisplay=true\nTerminal=false\nMimeType=x-scheme-handler/nullwave;\n";

    /// <summary>
    /// A link opened by the OS can smuggle extra arguments (a quote inside %1), so when a nullwave: argument
    /// is present it is the only one kept.
    /// </summary>
    public static string[] SanitizeArgs(string[] args)
    {
        var link = Array.Find(args, a => a.StartsWith("nullwave:", StringComparison.OrdinalIgnoreCase));
        return link == null ? args : [link];
    }

    public static void RegisterWindows()
    {
        if (!OperatingSystem.IsWindows() || Environment.ProcessPath is not { } exe) return;
        using var key = Registry.CurrentUser.CreateSubKey(WindowsKey);
        key.SetValue("", "URL:NullWave");
        key.SetValue("URL Protocol", "");
        using var command = key.CreateSubKey(@"shell\open\command");
        command.SetValue("", WindowsCommand(exe));
    }

    public static void UnregisterWindows()
    {
        if (OperatingSystem.IsWindows()) Registry.CurrentUser.DeleteSubKeyTree(WindowsKey, throwOnMissingSubKey: false);
    }

    /// <summary>AppImage has no install step, so the entry is (re)written when the AppImage starts.</summary>
    public static void RegisterLinuxIfAppImage()
    {
        var appImage = Environment.GetEnvironmentVariable("APPIMAGE");
        if (!OperatingSystem.IsLinux() || string.IsNullOrEmpty(appImage)) return;
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "applications");
            var file = Path.Combine(dir, DesktopFileName);
            var entry = DesktopEntry(appImage);
            if (File.Exists(file) && File.ReadAllText(file) == entry) return;
            Directory.CreateDirectory(dir);
            File.WriteAllText(file, entry);
            Process.Start("xdg-mime", ["default", DesktopFileName, "x-scheme-handler/nullwave"])?.Dispose();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[UriScheme] Could not register nullwave://");
        }
    }
}
