using System.Text.RegularExpressions;
using NullWave.Helpers.Localization;
using Xunit.Abstractions;

namespace NullWave.Tests;

public class LocalizationCoverageTests
{
    private static readonly string RepoRoot = FindRepoRoot();
    private readonly ITestOutputHelper _output;

    public LocalizationCoverageTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void All_locales_have_identical_key_sets()
    {
        foreach (var locale in Locales.Available.Where(locale =>
                     !string.Equals(locale.Code, "en-US", StringComparison.OrdinalIgnoreCase)))
        {
            var englishKeys = Locales.English.Keys.ToHashSet(StringComparer.Ordinal);
            var localeKeys = locale.Strings.Keys.ToHashSet(StringComparer.Ordinal);
            var missing = englishKeys.Except(localeKeys).OrderBy(key => key, StringComparer.Ordinal).ToArray();
            var extra = localeKeys.Except(englishKeys).OrderBy(key => key, StringComparer.Ordinal).ToArray();

            Assert.True(
                missing.Length == 0 && extra.Length == 0,
                $"Missing in {locale.Code}: {string.Join(", ", missing)}\n"
                + $"Extra in {locale.Code} (not in English): {string.Join(", ", extra)}");
        }
    }

    [Fact]
    public void Xaml_loc_keys_exist_in_all_locales()
    {
        var failures = new List<string>();
        var regex = new Regex(@"\{loc:Loc\s+([A-Za-z0-9_]+)\s*\}", RegexOptions.CultureInvariant);

        foreach (var file in EnumerateFiles("*.axaml", excludedSegments: ["bin", "obj", ".git", "tests", "tools", "plugins"], recursive: true))
        {
            var text = File.ReadAllText(file);
            foreach (Match match in regex.Matches(text))
            {
                var key = match.Groups[1].Value;
                if (!KeyExistsInEveryLocale(key))
                {
                    var line = GetLineNumber(text, match.Index);
                    failures.Add($"{key} -> {GetDisplayPath(file)}:{line}");
                }
            }
        }

        Assert.True(failures.Count == 0,
            $"Referenced XAML locale keys missing from one or more locales:\n{string.Join("\n", failures)}");
    }

    [Fact]
    public void CSharp_locale_key_literals_exist_in_all_locales()
    {
        var failures = new List<string>();
        var regexes = new[]
        {
            new Regex(@"LocalizationService\.Instance\[\s*""([A-Za-z0-9_]+)""\s*\]", RegexOptions.CultureInvariant),
            new Regex(@"\bloc\[\s*""([A-Za-z0-9_]+)""\s*\]", RegexOptions.CultureInvariant),
            new Regex(@"\bL\(\s*""([A-Za-z0-9_]+)""\s*\)", RegexOptions.CultureInvariant),
            new Regex(@"\b(?:Key\s*=\s*|NameKey:\s*)""([A-Za-z0-9_]+)""", RegexOptions.CultureInvariant)
        };

        foreach (var file in EnumerateCSharpSourceFiles())
        {
            var text = File.ReadAllText(file);
            foreach (var regex in regexes)
            {
                foreach (Match match in regex.Matches(text))
                {
                    var key = match.Groups[1].Value;
                    if (regex == regexes[3]
                        && (!key.Contains('_')
                            || !char.IsLetter(key[0])))
                        continue;

                    if (!KeyExistsInEveryLocale(key))
                    {
                        var line = GetLineNumber(text, match.Index);
                        failures.Add($"{key} -> {GetDisplayPath(file)}:{line}");
                    }
                }
            }
        }

        Assert.True(failures.Count == 0,
            $"C# locale key literals missing from one or more locales:\n{string.Join("\n", failures)}");
    }

    [Fact]
    public void Format_placeholders_match_across_locales()
    {
        var failures = new List<string>();
        var placeholderRegex = new Regex(@"\{(\d+)", RegexOptions.CultureInvariant);

        foreach (var key in Locales.English.Keys.OrderBy(key => key, StringComparer.Ordinal))
        {
            if (!Locales.English.TryGetValue(key, out var englishValue)) continue;
            var englishIndices = ExtractPlaceholderIndices(placeholderRegex, englishValue);

            foreach (var locale in Locales.Available.Where(locale =>
                         !string.Equals(locale.Code, "en-US", StringComparison.OrdinalIgnoreCase)))
            {
                if (!locale.Strings.TryGetValue(key, out var localeValue)) continue;
                var localeIndices = ExtractPlaceholderIndices(placeholderRegex, localeValue);
                if (!englishIndices.SetEquals(localeIndices))
                {
                    failures.Add($"{key} -> EN [{FormatIndices(englishIndices)}], {locale.Code} [{FormatIndices(localeIndices)}]");
                }
            }
        }

        Assert.True(failures.Count == 0,
            $"Format placeholders differ across locales:\n{string.Join("\n", failures)}");
    }

    [Fact]
    public void No_locale_value_is_empty()
    {
        var failures = new List<string>();

        foreach (var locale in Locales.Available)
        {
            foreach (var pair in locale.Strings)
            {
                if (string.IsNullOrWhiteSpace(pair.Value))
                    failures.Add($"{pair.Key} -> {locale.Code}");
            }
        }

        Assert.True(failures.Count == 0,
            $"Locale values are null or empty:\n{string.Join("\n", failures)}");
    }

    private static readonly string[] IdenticalAllowlist =
    {
        "Dialog_Confirm_Title",
        "OnboardingV2_Directory_Placeholder",
        "OnboardingV2_Vlc_Label",
        "OnboardingV2_YouTube_Placeholder",
        "OnboardingV2_YouTube_Title",
        "Onboarding_LastFm_Title",
        "Onboarding_Weather_Title",
        "Onboarding_YouTube_Title",
        "Profile_Source_SoundCloud",
        "Profile_Source_YouTube",
        "Radio_MoodDialog_StreamPlaceholder",
        "Settings_ApiKeys_SoundCloud_Title",
        "Settings_ApiKeys_Weather_Title",
        "Settings_ApiKeys_YouTube_Desc",
        "Settings_ApiKeys_YouTube_Placeholder",
        "Settings_ApiKeys_YouTube_Title",
        "Settings_Appearance_Signature_Title",
        "Settings_Help_Api_LastFm_Title",
        "Settings_Help_Api_Weather_Title",
        "Settings_Help_Api_YouTube_Title",
        "Settings_Help_Search_Line1",
        "Settings_Help_Search_Line2",
        "Settings_Integrations_Plugin_LastFm_Name",
        "Settings_Integrations_Plugin_OpenWeather_Name",
        "Settings_Integrations_Provider_LastFm",
        "Settings_Integrations_Provider_OpenWeather",
        "Settings_Integrations_Provider_YtDlp",
        "Settings_Updates_Section_App",
        "Sidebar_Source_LastFm",
        "Sidebar_Source_SoundCloud",
        "Sidebar_Source_YouTube"
    };

    [Fact]
    public void Russian_values_are_translated_except_allowlist()
    {
        var failures = new List<string>();
        var allowlist = IdenticalAllowlist.ToHashSet(StringComparer.Ordinal);

        foreach (var key in Locales.English.Keys.OrderBy(key => key, StringComparer.Ordinal))
        {
            if (!Locales.Russian.TryGetValue(key, out var russianValue)) continue;
            if (!Locales.English.TryGetValue(key, out var englishValue)) continue;
            if (string.IsNullOrWhiteSpace(russianValue)) continue;
            if (allowlist.Contains(key)) continue;
            if (string.Equals(russianValue, englishValue, StringComparison.Ordinal))
                failures.Add($"{key} -> {russianValue}");
        }

        Assert.True(failures.Count == 0,
            $"Russian locale values are identical to English and are not allowlisted:\n{string.Join("\n", failures)}");
    }

    [Fact]
    public void Localization_report()
    {
        var capturedKeys = CaptureLocaleKeys();
        var dictionaryKeys = Locales.Available
            .SelectMany(locale => locale.Strings.Keys)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(key => key, StringComparer.Ordinal);
        var deadKeys = dictionaryKeys.Where(key => !capturedKeys.Contains(key, StringComparer.Ordinal)).ToArray();

        _output.WriteLine("Dead keys:");
        foreach (var key in deadKeys)
            _output.WriteLine(key);

        _output.WriteLine("");
        _output.WriteLine("Values identical between EN and RU:");
        foreach (var key in Locales.English.Keys
                     .Where(key => Locales.Russian.TryGetValue(key, out var ru)
                                   && Locales.English.TryGetValue(key, out var en)
                                   && string.Equals(en, ru, StringComparison.Ordinal))
                     .OrderBy(key => key, StringComparer.Ordinal))
        {
            _output.WriteLine(key);
        }

        _output.WriteLine("");
        _output.WriteLine("Dynamic-key sites:");
        foreach (var file in EnumerateCSharpSourceFiles())
        {
            var text = File.ReadAllText(file);
            var dynamicRegex = new Regex(
                @"(?:LocalizationService\.Instance\s*\[\s*(?!""[^""\r\n]*""\s*\])(?<arg>[^\]\r\n]+)\]|\bL\(\s*(?!""[^""\r\n]*""\s*\))(?<arg>[^\)\r\n]+)\))",
                RegexOptions.CultureInvariant);

            foreach (Match match in dynamicRegex.Matches(text))
            {
                var line = GetLineNumber(text, match.Index);
                _output.WriteLine($"{GetDisplayPath(file)}:{line}");
            }
        }
    }

    private static HashSet<string> CaptureLocaleKeys()
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var xamlRegex = new Regex(@"\{loc:Loc\s+([A-Za-z0-9_]+)\s*\}", RegexOptions.CultureInvariant);

        foreach (var file in EnumerateFiles(
                     "*.axaml",
                     excludedSegments: ["bin", "obj", ".git", "tests", "tools", "plugins"],
                     recursive: true))
        {
            var text = File.ReadAllText(file);
            foreach (Match match in xamlRegex.Matches(text))
                keys.Add(match.Groups[1].Value);
        }

        var regexes = new[]
        {
            new Regex(@"LocalizationService\.Instance\[\s*""([A-Za-z0-9_]+)""\s*\]", RegexOptions.CultureInvariant),
            new Regex(@"\bloc\[\s*""([A-Za-z0-9_]+)""\s*\]", RegexOptions.CultureInvariant),
            new Regex(@"\bL\(\s*""([A-Za-z0-9_]+)""\s*\)", RegexOptions.CultureInvariant),
            new Regex(@"\b(?:Key\s*=\s*|NameKey:\s*)""([A-Za-z0-9_]+)""", RegexOptions.CultureInvariant)
        };

        foreach (var file in EnumerateCSharpSourceFiles())
        {
            var text = File.ReadAllText(file);
            foreach (var regex in regexes)
            {
                foreach (Match match in regex.Matches(text))
                {
                    var key = match.Groups[1].Value;
                    if (regex == regexes[3]
                        && (!key.Contains('_')
                            || !char.IsLetter(key[0])))
                        continue;
                    keys.Add(key);
                }
            }
        }

        return keys;
    }

    private static bool KeyExistsInEveryLocale(string key)
    {
        if (!Locales.English.ContainsKey(key)) return false;
        return Locales.Available
            .Where(locale => !string.Equals(locale.Code, "en-US", StringComparison.OrdinalIgnoreCase))
            .All(locale => locale.Strings.ContainsKey(key));
    }

    private static HashSet<string> ExtractPlaceholderIndices(Regex regex, string value)
    {
        return regex.Matches(value)
            .Select(match => match.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);
    }

    private static string FormatIndices(HashSet<string> indices)
    {
        return string.Join(", ", indices.OrderBy(index => int.Parse(index)));
    }

    private static IEnumerable<string> EnumerateCSharpSourceFiles()
    {
        foreach (var file in EnumerateFiles(
                     "*.cs",
                     excludedSegments: ["bin", "obj", ".git", "tests", "tools", "plugins"],
                     recursive: false))
        {
            yield return file;
        }

        foreach (var folder in new[] { "Views", "ViewModels", "Services", "Helpers", "Models" })
        {
            var path = Path.Combine(RepoRoot, folder);
            if (!Directory.Exists(path)) continue;
            foreach (var file in EnumerateFilesUnder(path, "*.cs",
                         ["bin", "obj", ".git", "tests", "tools", "plugins"]))
            {
                var relative = Path.GetRelativePath(RepoRoot, file);
                if (IsLocalizationDefinitionFile(relative))
                    continue;
                yield return file;
            }
        }
    }

    private static bool IsLocalizationDefinitionFile(string relativePath)
    {
        var segments = SplitPathSegments(relativePath);
        return segments.Count >= 3
               && string.Equals(segments[0], "Helpers", StringComparison.OrdinalIgnoreCase)
               && string.Equals(segments[1], "Localization", StringComparison.OrdinalIgnoreCase)
               && segments[2].StartsWith("Locales", StringComparison.OrdinalIgnoreCase)
               && segments[2].EndsWith(".cs", StringComparison.OrdinalIgnoreCase);
    }

    private static IEnumerable<string> EnumerateFiles(
        string pattern,
        string[] excludedSegments,
        bool recursive)
    {
        var searchOption = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
        foreach (var file in Directory.EnumerateFiles(RepoRoot, pattern, searchOption))
        {
            if (!IsExcluded(file, excludedSegments))
                yield return file;
        }
    }

    private static IEnumerable<string> EnumerateFilesUnder(
        string directory,
        string pattern,
        string[] excludedSegments)
    {
        foreach (var file in Directory.EnumerateFiles(directory, pattern, SearchOption.AllDirectories))
        {
            if (!IsExcluded(file, excludedSegments))
                yield return file;
        }
    }

    private static bool IsExcluded(string file, string[] excludedSegments)
    {
        var relative = Path.GetRelativePath(RepoRoot, file);
        var segments = SplitPathSegments(relative);
        return segments.Any(segment => excludedSegments.Any(excluded =>
            string.Equals(segment, excluded, StringComparison.OrdinalIgnoreCase)));
    }

    private static List<string> SplitPathSegments(string path)
    {
        return path.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries).ToList();
    }

    private static string GetDisplayPath(string file)
    {
        return Path.GetRelativePath(RepoRoot, file).Replace('\\', '/');
    }

    private static int GetLineNumber(string text, int index)
    {
        return text.Take(index).Count(character => character == '\n') + 1;
    }

    private static string FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "NullWave.csproj")))
                return directory.FullName;
            directory = directory.Parent;
        }

        throw new InvalidOperationException(
            "Could not find NullWave.csproj above " + AppContext.BaseDirectory);
    }
}
