using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NullWave.Tests.Support;
using Xunit;

namespace NullWave.Tests;

/// <summary>
/// A control that a screen reader cannot name from its own content needs a name written on it. On the Settings tabs
/// most are linked to their title at run time (SettingsViewBindingTests asks those), so only the rest is read here.
/// </summary>
public class AccessibleNameCoverageTests
{
    private static readonly Regex Element = new(
        // A SettingRow gives its title to the control inside it.
        @"(?<!<controls:SettingRow [^>]*Title=""[^>]*>\s*)<(?:\w+:)?(ToggleSwitch|ComboBox|TextBox|ListBox|ProgressBar|CheckBox|Slider|WaveSeekBar)(?=[\s/>])((?:[^>""']|""[^""]*""|'[^']*')*)>");

    [Fact]
    public void Every_control_that_needs_a_written_name_has_one()
    {
        var views = Path.Combine(RepoFiles.Root, "Views");
        var unnamed = Directory.GetFiles(views, "*.axaml", SearchOption.AllDirectories)
            .SelectMany(f => Element.Matches(File.ReadAllText(f))
                .Where(m => !m.Groups[2].Value.Contains("AutomationProperties.")
                    && !(f.Contains(Path.DirectorySeparatorChar + "Settings" + Path.DirectorySeparatorChar)
                         && m.Groups[1].Value is not ("ListBox" or "ProgressBar" or "CheckBox"))
                    && !(m.Groups[1].Value == "TextBox" && m.Groups[2].Value.Contains("PlaceholderText"))
                    && !(m.Groups[1].Value == "CheckBox" && m.Groups[2].Value.Contains(" Content=")))
                .Select(m => $"{Path.GetFileName(f)}: {m.Groups[1].Value}"))
            .ToList();

        Assert.Empty(unnamed);
    }
}
