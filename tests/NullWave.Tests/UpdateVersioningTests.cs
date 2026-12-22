using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class UpdateVersioningTests
{
    [Theory]
    [InlineData("0.6.5-beta.1+46a6e0a", "0.6.5-beta.1", true)]
    [InlineData("0.6.5+46a6e0a", "0.6.5", false)]
    [InlineData("", "0.0.0", false)]
    [InlineData(null, "0.0.0", false)]
    public void Display_and_prerelease(string? info, string display, bool pre)
    {
        Assert.Equal(display, UpdateVersioning.Display(info));
        Assert.Equal(pre, UpdateVersioning.IsPreRelease(info));
    }

    [Fact] public void Failed_check_never_says_up_to_date() =>
        Assert.DoesNotContain("up to date", UpdateVersioning.StatusText(new UpdateCheckResult { Failed = true }, English));

    [Fact] public void Build_without_updater_points_to_the_download() =>
        Assert.Contains("download it from GitHub", UpdateVersioning.StatusText(new UpdateCheckResult { NotInstalled = true, IsUpdateAvailable = true, LatestVersion = "0.6.6", Source = NullWave.Helpers.InstallSource.PortableZip }, English));

    [Fact] public void Build_without_updater_can_be_up_to_date() =>
        Assert.Contains("up to date", UpdateVersioning.StatusText(new UpdateCheckResult { NotInstalled = true, CurrentVersion = "0.6.5" }, English));

    [Theory]
    [InlineData("0.6.6", "0.6.5", true)]
    [InlineData("v0.6.5", "0.6.5-beta.2", true)]
    [InlineData("0.6.5-beta.10", "0.6.5-beta.2", true)]
    [InlineData("0.6.5-beta.2", "0.6.5", false)]
    [InlineData("0.6.5", "0.6.5+abc123", false)]
    [InlineData("0.6.10", "0.6.9", true)]
    [InlineData("0.6.4", "0.6.5", false)]
    public void IsNewer_follows_semver(string candidate, string current, bool newer) =>
        Assert.Equal(newer, UpdateVersioning.IsNewer(candidate, current));

    [Fact]
    public void PickLatestRelease_skips_drafts_and_unwanted_prereleases()
    {
        using var doc = System.Text.Json.JsonDocument.Parse("""
            [ { "tag_name": "v0.6.7", "draft": true,  "prerelease": false, "html_url": "d" },
              { "tag_name": "v0.6.6-beta.1", "draft": false, "prerelease": true, "html_url": "b" },
              { "tag_name": "v0.6.4", "draft": false, "prerelease": false, "html_url": "old" },
              { "tag_name": "v0.6.5", "draft": false, "prerelease": false, "html_url": "u" } ]
            """);
        Assert.Equal(("0.6.5", "u"), UpdateVersioning.PickLatestRelease(doc.RootElement, includePreRelease: false));
        Assert.Equal(("0.6.6-beta.1", "b"), UpdateVersioning.PickLatestRelease(doc.RootElement, includePreRelease: true));
    }

    [Fact] public void Available_shows_target_version() =>
        Assert.Contains("0.6.6", UpdateVersioning.StatusText(new UpdateCheckResult { IsUpdateAvailable = true, LatestVersion = "0.6.6" }, English));

    private static string English(string key) => NullWave.Helpers.Localization.Locales.English[key];

    [Theory]
    [InlineData(null, "0.7.0", false)]        // no choice made: as before
    [InlineData(null, "0.7.0-beta.1", true)]
    [InlineData(true, "0.7.0", true)]
    [InlineData(false, "0.7.0-beta.1", false)]
    public void Test_versions_follow_the_choice_or_else_the_installed_build(bool? choice, string installed, bool expected) =>
        Assert.Equal(expected, UpdateVersioning.IncludePreReleases(choice, installed));
}
