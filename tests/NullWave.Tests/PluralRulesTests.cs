using NullWave.Helpers.Localization;
using Xunit;

namespace NullWave.Tests;

public class PluralRulesTests
{
    [Theory]
    [InlineData(1, "one")]
    [InlineData(2, "few")]
    [InlineData(5, "many")]
    [InlineData(11, "many")]
    [InlineData(14, "many")]
    [InlineData(21, "one")]
    [InlineData(22, "few")]
    [InlineData(25, "many")]
    [InlineData(100, "many")]
    public void Russian_plural_categories_follow_cardinal_rules(int count, string expected)
    {
        Assert.Equal(expected, PluralRules.GetCategory(count, "ru-RU"));
    }

    [Theory]
    [InlineData(1, "one")]
    [InlineData(2, "many")]
    public void Non_Russian_locales_use_one_or_many(int count, string expected)
    {
        Assert.Equal(expected, PluralRules.GetCategory(count, "en-US"));
    }
}
