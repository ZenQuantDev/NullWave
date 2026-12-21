using System.Collections.Generic;
using System.IO;
using NullWave.Helpers;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class InstallSourceTests
{
    private static readonly string Project = Path.Combine(Path.GetTempPath(), "src", "NullWave");
    private static readonly string Csproj = Path.Combine(Project, "NullWave.csproj");
    private const string AppDir = "/opt/nullwave";

    private static InstallSource Detect(Dictionary<string, string>? env = null, string[]? files = null, string? package = null,
        string baseDir = AppDir, bool isWindows = false, bool velopack = false, bool portable = false)
    {
        var existing = new HashSet<string>(files ?? []);
        return InstallSourceInfo.Detect(k => env != null && env.TryGetValue(k, out var v) ? v : null,
            existing.Contains, package, baseDir, isWindows, velopack, portable);
    }

    [Fact] public void Flatpak_env_wins_over_everything() =>
        Assert.Equal(InstallSource.Flatpak, Detect(new() { ["FLATPAK_ID"] = "io.github.nullwave", ["APPIMAGE"] = "/a.AppImage" },
            package: "aur", velopack: true));

    [Fact] public void Flatpak_info_file_counts() =>
        Assert.Equal(InstallSource.Flatpak, Detect(files: ["/.flatpak-info"], package: "aur"));

    [Fact] public void Package_file_wins_over_appimage_and_velopack() =>
        Assert.Equal(InstallSource.Aur, Detect(new() { ["APPIMAGE"] = "/a.AppImage" }, package: "aur", velopack: true));

    [Fact] public void AppImage_wins_over_velopack_and_build_output() =>
        Assert.Equal(InstallSource.AppImage, Detect(new() { ["APPIMAGE"] = "/a.AppImage" }, [Csproj],
            baseDir: Path.Combine(Project, "bin", "Debug"), velopack: true));

    [Fact] public void Velopack_installer_and_portable_zip()
    {
        Assert.Equal(InstallSource.Velopack, Detect(isWindows: true, velopack: true));
        Assert.Equal(InstallSource.PortableZip, Detect(isWindows: true, velopack: true, portable: true));
    }

    [Theory]
    [InlineData("Debug", "net10.0")]
    [InlineData("Release", "net10.0", "win-x64")]
    [InlineData("mcp")]
    public void Build_output_next_to_the_project_is_dev(params string[] below) =>
        Assert.Equal(InstallSource.Dev, Detect(files: [Csproj], baseDir: Path.Combine([Project, "bin", .. below]), isWindows: true));

    [Fact] public void Bin_folder_without_the_project_is_portable() =>
        Assert.Equal(InstallSource.TarGz, Detect(baseDir: Path.Combine(Project, "bin", "Release")));

    [Fact] public void Plain_folder_is_portable_zip_on_windows_and_tar_gz_on_linux()
    {
        Assert.Equal(InstallSource.PortableZip, Detect(baseDir: @"D:\Apps\NullWave", isWindows: true));
        Assert.Equal(InstallSource.TarGz, Detect(baseDir: "/home/u/NullWave"));
    }

    [Fact] public void Package_name_is_the_first_line_of_the_file()
    {
        var dir = Path.Combine(Path.GetTempPath(), "nw-install-source-" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            Assert.Null(InstallSourceInfo.ReadPackageName(dir));
            File.WriteAllText(Path.Combine(dir, "install-source"), "  \n");
            Assert.Null(InstallSourceInfo.ReadPackageName(dir));
            File.WriteAllText(Path.Combine(dir, "install-source"), " aur \nextra");
            Assert.Equal("aur", InstallSourceInfo.ReadPackageName(dir));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact] public void Velopack_builds_update_themselves_packages_do_not()
    {
        Assert.True(InstallSourceInfo.CanSelfUpdate(InstallSource.Velopack));
        Assert.True(InstallSourceInfo.CanSelfUpdate(InstallSource.AppImage));
        Assert.True(InstallSourceInfo.CanSelfUpdate(InstallSource.PortableZip));
        Assert.False(InstallSourceInfo.CanSelfUpdate(InstallSource.Flatpak));
        Assert.False(InstallSourceInfo.CanSelfUpdate(InstallSource.Aur));
        Assert.False(InstallSourceInfo.CanSelfUpdate(InstallSource.TarGz));
        Assert.False(InstallSourceInfo.CanSelfUpdate(InstallSource.Dev));
    }

    [Theory]
    [InlineData(InstallSource.Flatpak, "Updates come from Flathub")]
    [InlineData(InstallSource.Aur, "Updates come from your package manager")]
    public void Package_sources_show_only_the_version(InstallSource source, string expected)
    {
        var text = UpdateVersioning.StatusText(new UpdateCheckResult { NotInstalled = true, IsUpdateAvailable = true, LatestVersion = "0.7.1", Source = source }, English);
        Assert.Contains(expected, text);
        Assert.Contains("0.7.1", text);
        Assert.DoesNotContain("GitHub", text);
    }

    private static string English(string key) => NullWave.Helpers.Localization.Locales.English[key];
}
