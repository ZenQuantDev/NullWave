using System;
using Material.Icons;
using NullWave.Helpers;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class SeasonalGreetingTests
{
    [Theory]
    [InlineData(2026, 12, 23, null)]
    [InlineData(2026, 12, 24, "Toast_Season_Christmas|christmas-2026")]
    [InlineData(2026, 12, 26, "Toast_Season_Christmas|christmas-2026")]
    [InlineData(2026, 12, 27, null)]
    [InlineData(2026, 12, 30, null)]
    [InlineData(2026, 12, 31, "Toast_Season_NewYear|newyear-2027")]
    [InlineData(2027, 1, 1, "Toast_Season_NewYear|newyear-2027")]
    [InlineData(2027, 1, 2, "Toast_Season_NewYear|newyear-2027")]
    [InlineData(2027, 1, 3, null)]
    [InlineData(2026, 6, 15, null)]
    public void Greeting_only_appears_around_Christmas_and_New_Year(int y, int m, int d, string? expected)
    {
        var result = SeasonalGreeting.For(new DateOnly(y, m, d));
        Assert.Equal(expected, result is { } r ? $"{r.Key}|{r.Id}" : null);
    }

    [Fact]
    public void New_Year_greeting_has_one_id_across_the_year_change()
    {
        Assert.Equal(SeasonalGreeting.For(new DateOnly(2026, 12, 31))!.Value.Id, SeasonalGreeting.For(new DateOnly(2027, 1, 1))!.Value.Id);
    }

    [Theory]
    [InlineData("christmas", "playedOnChristmas")]
    [InlineData("newyear", "playedOnNewYear")]
    public void Holiday_badges_are_in_the_catalog_with_known_text_and_icon(string id, string metric)
    {
        BadgeCatalog.Load();
        var def = BadgeCatalog.GetById(id);
        Assert.NotNull(def);
        Assert.Equal(metric, def!.Rule!.Metric);
        Assert.True(Enum.TryParse<MaterialIconKind>(def.Icon, out _), "icon must be a real Material icon");
        var loc = LocalizationService.Instance;
        Assert.NotEqual(def.NameKey, loc[def.NameKey]);
        Assert.NotEqual(def.DescKey, loc[def.DescKey]);
        Assert.False(BadgeRuleEvaluator.IsEarned(def.Rule, _ => 0, null));
        Assert.True(BadgeRuleEvaluator.IsEarned(def.Rule, _ => 1, null));
    }
}
