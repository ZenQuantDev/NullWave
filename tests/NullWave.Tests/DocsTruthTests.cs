using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NullWave.Helpers;
using Xunit;

namespace NullWave.Tests;

public class DocsTruthTests
{
    private static readonly string RepoRoot = FindRepoRoot();
    
    // Cache file contents to avoid reading from disk on every test
    private static readonly string PrivacyMd = File.ReadAllText(Path.Combine(RepoRoot, "PRIVACY.md"));
    private static readonly string ReadmeMd = File.ReadAllText(Path.Combine(RepoRoot, "README.md"));
    private static readonly string ChangelogMd = File.ReadAllText(Path.Combine(RepoRoot, "CHANGELOG.md"));
    private static readonly string DisclaimerMd = File.ReadAllText(Path.Combine(RepoRoot, "DISCLAIMER.md"));
    private static readonly string RoadmapMd = File.ReadAllText(Path.Combine(RepoRoot, "ROADMAP.md"));
    private static readonly string Csproj = File.ReadAllText(Path.Combine(RepoRoot, "NullWave.csproj"));
    private static readonly string PackagesProps = File.ReadAllText(Path.Combine(RepoRoot, "Directory.Packages.props"));

    [Fact]
    public void Privacy_md_lists_all_network_hosts()
    {
        var hosts = NetworkHosts.All.Select(h => h.Host).ToList();
        foreach (var host in hosts)
        {
            Assert.Contains(host, PrivacyMd, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Readme_version_matches_csproj()
    {
        var csprojVersion = Regex.Match(Csproj, @"<Version>([^<]+)</Version>").Groups[1].Value;
        Assert.Contains(csprojVersion, ReadmeMd);
    }

    [Fact]
    public void Changelog_top_version_matches_csproj()
    {
        var csprojVersion = Regex.Match(Csproj, @"<Version>([^<]+)</Version>").Groups[1].Value;
        var changelogVersion = Regex.Matches(ChangelogMd, @"^## \[([^\]]+)\]", RegexOptions.Multiline)
            .Select(match => match.Groups[1].Value)
            .FirstOrDefault(version => !string.Equals(version, "Unreleased", StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(changelogVersion);
        Assert.Equal(csprojVersion, changelogVersion);
    }

    [Fact]
    public void Readme_requirements_list_probed_tools()
    {
        // StartupDiagnosticsService checks these tools
        var requiredTools = new[] { "yt-dlp", "ffmpeg", "vlc", "libvlc" };
        foreach (var tool in requiredTools)
        {
            Assert.Contains(tool, ReadmeMd, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Readme_requirements_mention_js_runtimes()
    {
        // DownloadService probes for Deno and Node
        Assert.Contains("Deno", ReadmeMd, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Node", ReadmeMd, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Disclaimer_does_not_claim_spotify_web_api()
    {
        // Master Guide Item 4: "Remove 'Spotify Web API' (you scrape OG tags, you don't use the API)"
        Assert.DoesNotContain("Spotify Web API", DisclaimerMd, StringComparison.OrdinalIgnoreCase);
    }
    
    [Fact]
    public void Disclaimer_does_not_claim_soundcloud_api()
    {
        // We use yt-dlp for SoundCloud, not an official API
        Assert.DoesNotContain("SoundCloud API", DisclaimerMd, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Readme_does_not_have_duplicate_headers()
    {
        var duplicateHeaders = Regex.Matches(ReadmeMd, @"^## Tech Stack\s*$", RegexOptions.Multiline);
        Assert.True(duplicateHeaders.Count <= 1, "README.md contains duplicate '## Tech Stack' headers.");
    }

    [Fact]
    public void Roadmap_dependency_versions_match_packages_props()
    {
        var packagesToCheck = new[] { "Avalonia", "LibVLCSharp" };
        foreach (var pkg in packagesToCheck)
        {
            var propsMatch = Regex.Match(PackagesProps, $@"<PackageVersion Include=\""{pkg}\"" Version=\""(.*?)\""", RegexOptions.IgnoreCase);
            Assert.True(propsMatch.Success, $"Could not find {pkg} in Directory.Packages.props");
            var propsVersion = propsMatch.Groups[1].Value;

            Assert.Contains(propsVersion, RoadmapMd);
        }
    }

    [Fact]
    public void Plugins_do_not_hard_code_the_app_version()
    {
        var offenders = Directory.EnumerateFiles(Path.Combine(RepoRoot, "plugins"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") &&
                        !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Where(f => Regex.IsMatch(File.ReadAllText(f), @"NullWave/\d"))
            .Select(f => Path.GetRelativePath(RepoRoot, f))
            .ToList();

        Assert.True(offenders.Count == 0, "Use host.HostVersion instead of a version literal in: " + string.Join(", ", offenders));
    }

    // The versions and commits come from the packages themselves, so a bump that leaves a notice behind (or mistypes a link) fails here.
    [Fact]
    public void Third_party_notices_match_the_restored_packages()
    {
        using var assets = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot, "obj", "project.assets.json")));
        var restored = assets.RootElement.GetProperty("libraries").EnumerateObject()
            .Select(p => p.Name.Split('/')).ToLookup(p => p[0], p => p[1], StringComparer.OrdinalIgnoreCase);
        var folders = assets.RootElement.GetProperty("packageFolders").EnumerateObject().Select(p => p.Name).ToList();
        var problems = new System.Collections.Generic.List<string>();
        var checkedRows = 0;
        foreach (var line in File.ReadAllLines(Path.Combine(RepoRoot, "THIRD-PARTY-NOTICES.md")).Where(l => l.StartsWith("| ", StringComparison.Ordinal)))
        {
            var cells = line.Split('|').Select(c => c.Trim()).ToArray();
            if (cells.Length < 3 || !restored.Contains(cells[1])) continue;
            checkedRows++;
            if (!restored[cells[1]].Contains(cells[2])) { problems.Add($"{cells[1]}: notice says {cells[2]}, restored {string.Join(", ", restored[cells[1]])}"); continue; }
            if (!Regex.IsMatch(line, @"/tree/[0-9a-f]{40}\)")) continue; // some rows link a tag or an archive
            var id = cells[1].ToLowerInvariant();
            var nuspec = folders.Select(f => Path.Combine(f, id, cells[2].ToLowerInvariant(), id + ".nuspec")).FirstOrDefault(File.Exists);
            var commit = nuspec == null ? "" : Regex.Match(File.ReadAllText(nuspec), "commit=\"([0-9a-f]{40})\"").Groups[1].Value;
            if (commit.Length > 0 && !line.Contains("/tree/" + commit, StringComparison.Ordinal)) problems.Add($"{cells[1]}: the link should point to {commit}");
        }
        Assert.True(checkedRows > 20, $"Only {checkedRows} rows were recognised.");
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void The_project_version_has_a_codename()
    {
        var version = Regex.Match(Csproj, @"<Version>([^<]+)</Version>").Groups[1].Value;
        Assert.NotEmpty(NullWave.ViewModels.SettingsViewModel.CodenameFor(version));
        Assert.Equal("Christmas Rose", NullWave.ViewModels.SettingsViewModel.CodenameFor("0.7.0"));
        Assert.Equal("", NullWave.ViewModels.SettingsViewModel.CodenameFor("0.70.0"));
    }

    [Fact]
    public void Readme_translation_table_is_true()
    {
        var table = Regex.Match(ReadmeMd, "<!-- i18n:start -->(.*?)<!-- i18n:end -->", RegexOptions.Singleline).Groups[1].Value;
        var english = NullWave.Helpers.Localization.Locales.English;
        foreach (var language in NullWave.Helpers.Localization.Locales.Available)
        {
            var done = english.Keys.Count(k => language.Strings.TryGetValue(k, out var text) && !string.IsNullOrWhiteSpace(text));
            var name = language.DisplayName.Split(" (")[0];
            Assert.Contains($"| {name} | {100 * done / english.Count}% |", table);
        }
    }

    // The website shows these files themselves; a copy would go out of date.
    [Fact]
    public void The_website_is_built_from_the_repository_files()
    {
        var build = File.ReadAllText(Path.Combine(RepoRoot, "site", "build.ps1"));
        foreach (var file in new[] { "PRIVACY.md", "CHANGELOG.md", "docs/GUIDE.md", "docs/CODE-SIGNING-POLICY.md", "DISCLAIMER.md", "SECURITY.md", "THIRD-PARTY-NOTICES.md" })
        {
            Assert.Contains($"'{file}'", build);
            Assert.True(File.Exists(Path.Combine(RepoRoot, file)));
        }
    }

    // docs/DESIGN-SYSTEM.md: text reaches 4.5:1 on every background it can sit on, in all three looks.
    [Fact]
    public void Website_text_is_readable_in_light_dark_and_true_black()
    {
        var css = File.ReadAllText(Path.Combine(RepoRoot, "site", "style.css"));
        Dictionary<string, string> light = new(), dark = new();
        foreach (Match m in Regex.Matches(css, @"--([\w-]+): light-dark\((#\w{6}), (#\w{6})\)"))
            (light[m.Groups[1].Value], dark[m.Groups[1].Value]) = (m.Groups[2].Value, m.Groups[3].Value);
        var black = new Dictionary<string, string>(dark);
        foreach (Match m in Regex.Matches(Regex.Match(css, @"\[data-theme=""black""\] \{ (--.+) \}").Groups[1].Value, @"--([\w-]+): (#\w{6})"))
            black[m.Groups[1].Value] = m.Groups[2].Value;

        Assert.Equal("#000000", black["page"]);
        // The browser bar on phones repeats the page colours.
        Assert.Contains($"light: '{light["page"]}', dark: '{dark["page"]}', black: '{black["page"]}'", File.ReadAllText(Path.Combine(RepoRoot, "site", "theme.js")));
        var template = File.ReadAllText(Path.Combine(RepoRoot, "site", "template.html"));
        Assert.Contains($"content=\"{light["page"]}\" data-auto=\"{light["page"]}\"", template);
        Assert.Contains($"content=\"{dark["page"]}\" data-auto=\"{dark["page"]}\"", template);
        foreach (var look in new[] { light, dark, black })
            foreach (var text in new[] { "text", "muted", "link" })
                foreach (var back in new[] { "page", "band" })
                    Assert.True(Contrast(look[text], look[back]) >= 4.5, $"{text} {look[text]} on {back} {look[back]}: {Contrast(look[text], look[back]):F2}");
        Assert.True(Contrast("#000000", "#d4819a") >= 4.5); // text on buttons
    }

    private static double Contrast(string a, string b)
    {
        static double Luminance(string hex)
        {
            var c = Avalonia.Media.Color.Parse(hex);
            static double Channel(byte v) => v / 255.0 is var s && s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
            return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
        }
        return WallpaperRules.Contrast(Luminance(a), Luminance(b));
    }

    private static string FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir, "NullWave.csproj")))
                return dir;
            dir = Path.GetDirectoryName(dir);
        }
        throw new InvalidOperationException("Could not find repo root. Ensure tests are run from the build output directory.");
    }
}