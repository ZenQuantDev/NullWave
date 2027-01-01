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
    private const string IconResource = "NullWave.Assets.Logo.nullwave-256.png";

    /// <summary>The command Windows runs for a nullwave: link.</summary>
    public static string WindowsCommand(string exePath) => $"\"{exePath}\" \"%1\"";

    // Desktop entry spec quoting: backslash-escape " ` $ \ and double a literal %.
    /// <summary>The Linux .desktop file text that makes the nullwave: links open this app (path escaped for the Exec line), visible in menus and with an icon when one is given.</summary>
    // The file is visible (no NoDisplay) and has an icon: the desktop's media widget (MPRIS DesktopEntry) and the
    // dock look the app up by this file, and skip entries that are hidden or have no icon. GNOME finds the file of a running
    // window only by StartupWMClass and shows a gear instead of the logo without it.
    public static string DesktopEntry(string exePath, string? iconPath = null) =>
        "[Desktop Entry]\nType=Application\nName=NullWave\nGenericName=Music Player\n" +
        $"Exec=\"{exePath.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("`", "\\`").Replace("$", "\\$").Replace("%", "%%")}\" %u\n" +
        (string.IsNullOrEmpty(iconPath) ? "" : $"Icon={iconPath}\n") +
        "Terminal=false\nCategories=AudioVideo;Audio;Player;Music;\nMimeType=x-scheme-handler/nullwave;\nStartupWMClass=NullWave\n";

    /// <summary>
    /// A link opened by the OS can smuggle extra arguments (a quote inside %1), so when a nullwave: argument
    /// is present it is the only one kept.
    /// </summary>
    public static string[] SanitizeArgs(string[] args)
    {
        var link = Array.Find(args, IsLink);
        return link == null ? args : [link];
    }

    /// <summary>True for a nullwave: link.</summary>
    public static bool IsLink(string text) => text.StartsWith("nullwave:", StringComparison.OrdinalIgnoreCase);

    /// <summary>Registers the nullwave: link handler for the current Windows user.</summary>
    public static void RegisterWindows()
    {
        if (!OperatingSystem.IsWindows() || Environment.ProcessPath is not { } exe) return;
        using var key = Registry.CurrentUser.CreateSubKey(WindowsKey);
        key.SetValue("", "URL:NullWave");
        key.SetValue("URL Protocol", "");
        using var command = key.CreateSubKey(@"shell\open\command");
        command.SetValue("", WindowsCommand(exe));
    }

    /// <summary>Removes the link handler again.</summary>
    public static void UnregisterWindows()
    {
        if (OperatingSystem.IsWindows()) Registry.CurrentUser.DeleteSubKeyTree(WindowsKey, throwOnMissingSubKey: false);
    }

    /// <summary>Which program the menu entry starts: the AppImage, or the unpacked tar.gz. Null: a package brought its own entry, or this is a build folder of a developer.</summary>
    internal static string? ProgramForMenu(string? appImage, string? process, bool packaged) =>
        !string.IsNullOrEmpty(appImage) ? appImage
        : packaged || process?.EndsWith("/NullWave", StringComparison.Ordinal) != true || process.Contains("/bin/Debug/") || process.Contains("/bin/Release/") ? null
        : process;

    /// <summary>AppImage and tar.gz have no install step, so the entry is (re)written when NullWave starts. Without one GNOME shows a gear instead of the logo.</summary>
    public static void RegisterLinux()
    {
        if (!OperatingSystem.IsLinux()) return;
        var packaged = File.Exists("/usr/share/applications/" + DesktopFileName);
        if (ProgramForMenu(Environment.GetEnvironmentVariable("APPIMAGE"), Environment.ProcessPath, packaged) is not { } program) return;
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "applications");
            var file = Path.Combine(dir, DesktopFileName);
            var entry = DesktopEntry(program, WriteIcon());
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

    /// <summary>Copies the logo next to the .desktop file (an AppImage's own files vanish when it closes) and returns its path, or null.</summary>
    private static string? WriteIcon()
    {
        try
        {
            var data = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var path = Path.Combine(data, "icons", "hicolor", "256x256", "apps", "nullwave.png");
            if (File.Exists(path)) return path;
            using var stream = typeof(UriSchemeRegistrar).Assembly.GetManifestResourceStream(IconResource);
            if (stream == null) return null;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var file = File.Create(path);
            stream.CopyTo(file);
            return path;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[UriScheme] Could not write the app icon");
            return null;
        }
    }
}
