using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class DependencyStatusTests
{
    private static DependencyInfo Info(string have, string latest, bool installed = true) =>
        new() { Name = "yt-dlp", IsInstalled = installed, InstalledVersion = have, LatestVersion = latest };

    [Theory]
    [InlineData("2026.10.26", "2026.10.26", DependencyState.UpToDate)]
    [InlineData("2026.08.19", "2026.10.26", DependencyState.UpdateAvailable)]
    [InlineData("2026.10.26.123456", "2026.10.26", DependencyState.UpToDate)]
    [InlineData("2026.10.26", "unknown", DependencyState.Ready)]
    [InlineData("weird", "weird", DependencyState.UpToDate)]
    [InlineData("weird", "other", DependencyState.UpdateAvailable)]
    public void ClassifyYtDlp_maps_versions(string have, string latest, DependencyState expected)
        => Assert.Equal(expected, DependencyStatus.ClassifyYtDlp(Info(have, latest)));

    [Fact]
    public void ClassifyYtDlp_missing_when_not_installed()
        => Assert.Equal(DependencyState.Missing, DependencyStatus.ClassifyYtDlp(Info("", "", installed: false)));

    [Fact]
    public void Text_formats_update_available()
        => Assert.Equal("1.0 → 2.0 available",
            DependencyStatus.Text(DependencyState.UpdateAvailable, "1.0", "2.0",
                key => key == "Settings_Updates_Dep_UpdateAvailable" ? "{0} → {1} available" : key));

    [Theory]
    [InlineData("N-127043-g5a54fcf75e-20260930", "build 2026-09-30")]
    [InlineData("3.0.24", "3.0.24")]
    [InlineData(null, "")]
    public void Tidy_shortens_ffmpeg_git_builds_only(string? raw, string expected) => Assert.Equal(expected, DependencyStatus.Tidy(raw));
}

public class YtDlpRollbackRuleTests
{
    [Theory]
    [InlineData("2026.12.12", true)]
    [InlineData("2026.12.12.232609", false)]   // nightly: not a release tag
    [InlineData("stable@2026.12.12", false)]
    [InlineData("--exec", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_release_dates_can_be_targeted(string? version, bool expected) =>
        Assert.Equal(expected, NullWave.Services.DependencyStatus.IsRollbackable(version));

    [Theory]
    [InlineData("2026.11.01", "2026.12.12", true)]
    [InlineData("2026.12.12", "2026.12.12", false)]   // update did nothing
    [InlineData("2026.11.01", null, false)]           // could not read the new version
    [InlineData("weird", "2026.12.12", false)]
    public void An_old_version_is_kept_only_when_the_update_changed_it(string before, string? after, bool expected) =>
        Assert.Equal(expected, NullWave.Services.DependencyStatus.ShouldRecordRollback(before, after));
}
