using System;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class ThumbnailButtonsTests
{
    // A path typo once made the taskbar theme read always fail, so a light taskbar got white icons.
    [Fact]
    public void The_taskbar_theme_key_exists_in_the_registry()
    {
        if (!OperatingSystem.IsWindows()) return;
        var subKey = ThumbnailButtons.ThemeKey["HKEY_CURRENT_USER\\".Length..];
        Assert.StartsWith("HKEY_CURRENT_USER\\", ThumbnailButtons.ThemeKey);
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(subKey);
        Assert.NotNull(key);
        Assert.NotNull(key!.GetValue("SystemUsesLightTheme"));
    }
}
