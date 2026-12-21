using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Avalonia;
using NullWave.Models;
using NullWave.Services;
using Xunit;
using Level = NullWave.Services.ThemeService.DensityLevel;

namespace NullWave.Tests;

/// <summary>Density table rules from docs/FUTURE-DESIGN.md section 17.</summary>
public class DensityTests
{
    private static readonly string RepoRoot = FindRepoRoot();
    private static readonly Level[] Levels = Enum.GetValues<Level>();
    private static IEnumerable<string> AllKeys =>
        ThemeService.DensityTable.Select(e => e.Key).Concat(ThemeService.DensityFontTable.Select(e => e.Key));

    [Theory]
    [InlineData(false, "Compact", Level.Compact)]
    [InlineData(false, "Comfortable", Level.Comfortable)]
    [InlineData(false, "Cozy", Level.Relaxed)]
    [InlineData(false, "unknown", Level.Comfortable)]
    [InlineData(true, "Cozy", Level.SuperCompact)]
    public void Level_comes_from_the_switch_then_the_row_style(bool compactMode, string rowStyle, Level expected) =>
        Assert.Equal(expected, ThemeService.DensityOf(new Preferences { CompactMode = compactMode, TrackRowStyle = rowStyle }));

    [Fact]
    public void Every_level_sets_every_key()
    {
        Assert.All(ThemeService.DensityTable, e => Assert.Equal(Levels.Length, e.Values.Length));
        Assert.All(ThemeService.DensityFontTable, e => Assert.Equal(Levels.Length, e.Values.Length));
        foreach (var level in Levels)
            Assert.Equal(AllKeys.OrderBy(k => k), ThemeService.DensityValues(level, 1.0).Keys.Cast<string>().OrderBy(k => k));
        Assert.Equal(AllKeys.Count(), AllKeys.Distinct().Count());
    }

    [Fact]
    public void Values_grow_from_super_compact_to_relaxed()
    {
        foreach (var (key, values) in ThemeService.DensityTable)
            for (var i = 1; i < values.Length; i++)
                Assert.True(Parts(values[i - 1]).Zip(Parts(values[i])).All(p => p.First <= p.Second),
                    $"{key} shrinks from {Levels[i - 1]} to {Levels[i]}");
        foreach (var (key, values) in ThemeService.DensityFontTable)
            Assert.True(values.SequenceEqual(values.Order()), $"{key} is not ordered");
    }

    [Fact]
    public void Sizes_sit_on_a_4px_grid_and_paddings_on_2px()
    {
        foreach (var (key, values) in ThemeService.DensityTable)
            for (var i = 0; i < values.Length; i++)
            {
                // Gaps between lines of text are small, so they step by 2.
                if (values[i] is double d) Assert.True(d % (key.EndsWith("Spacing") ? 2 : 4) == 0, $"{key} {Levels[i]} = {d} is off the grid");
                // Comfortable keeps today's 7 and 9 px paddings (ghost and danger buttons, inputs);
                // super-compact rows need 1 px so two lines of text fit a 32 px pitch.
                else Assert.All(Parts(values[i]), v => Assert.True(v % 2 == 0
                    || (Levels[i] == Level.Comfortable && v is 7 or 9)
                    || (Levels[i] == Level.SuperCompact && key == "RowMargin" && v == 1),
                    $"{key} {Levels[i]} has an odd padding {v}"));
            }
    }

    [Theory]
    [InlineData(0.92)]
    [InlineData(1.0)]
    [InlineData(1.10)]
    public void Row_fonts_never_go_below_11px(double fontMultiplier)
    {
        foreach (var level in Levels)
            foreach (var (key, _) in ThemeService.DensityFontTable)
                Assert.True((double)ThemeService.DensityValues(level, fontMultiplier)[key]! >= ThemeService.MinFontSize, $"{key} {level}");
    }

    [Fact]
    public void Shapes_defaults_match_comfortable()
    {
        var text = File.ReadAllText(Path.Combine(RepoRoot, "Themes", "Shapes.axaml"));
        var comfortable = ThemeService.DensityValues(Level.Comfortable, 1.0);
        foreach (var key in AllKeys)
        {
            var m = Regex.Match(text, $"<(x:Double|Thickness) x:Key=\"{key}\">([^<]+)</");
            Assert.True(m.Success, $"Shapes.axaml has no default for {key}");
            var expected = comfortable[key]!;
            object actual = m.Groups[1].Value == "Thickness" ? Thickness.Parse(m.Groups[2].Value.Trim()) : double.Parse(m.Groups[2].Value.Trim(), System.Globalization.CultureInfo.InvariantCulture);
            Assert.True(expected.Equals(actual), $"{key}: Shapes.axaml {actual}, Comfortable {expected}");
        }
    }

    [Fact]
    public void Density_keys_are_only_read_as_dynamic_resources()
    {
        var keys = string.Join("|", AllKeys);
        var offenders = Directory.EnumerateFiles(RepoRoot, "*.axaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), $@"StaticResource ({keys})\}}").Select(m => $"{Path.GetFileName(f)}: {m.Groups[1].Value}"))
            .ToList();
        Assert.True(offenders.Count == 0, "A live density switch skips these: " + string.Join(", ", offenders));
    }

    private static double[] Parts(object value) => value switch
    {
        double d => [d],
        Thickness t => [t.Left, t.Top, t.Right, t.Bottom],
        _ => throw new InvalidOperationException(value.GetType().Name)
    };

    private static string FindRepoRoot()
    {
        for (var dir = AppContext.BaseDirectory; dir != null; dir = Path.GetDirectoryName(dir))
            if (File.Exists(Path.Combine(dir, "NullWave.csproj"))) return dir;
        throw new InvalidOperationException("Could not find repo root.");
    }
}
