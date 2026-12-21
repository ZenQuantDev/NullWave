using System;
using System.IO;
using System.Linq;
using Material.Icons;
using NullWave.Helpers;
using NullWave.Helpers.Localization;
using Xunit;

namespace NullWave.Tests;

public class BadgeCatalogTests
{
    public BadgeCatalogTests() => BadgeCatalog.Load();

    private static string RepoFile(string relative)
    {
        var dir = AppContext.BaseDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, "NullWave.csproj")))
            dir = Path.GetDirectoryName(dir);
        Assert.NotNull(dir);
        return Path.Combine(dir!, relative);
    }

    [Fact]
    public void Catalog_loads() => Assert.True(BadgeCatalog.Definitions.Count >= 10);

    [Fact]
    public void Every_icon_is_a_real_MaterialIconKind()
    {
        foreach (var d in BadgeCatalog.Definitions.Values)
            Assert.True(Enum.TryParse<MaterialIconKind>(d.Icon, out _), $"{d.Id}: unknown icon '{d.Icon}'");
    }

    [Fact]
    public void Computed_badges_have_rules_and_granted_badges_do_not()
    {
        foreach (var d in BadgeCatalog.Definitions.Values)
            Assert.Equal(d.Kind == BadgeKind.Computed, d.Rule != null);
    }

    [Fact]
    public void Every_color_token_exists_in_Colors_axaml()
    {
        var xaml = File.ReadAllText(RepoFile(Path.Combine("Themes", "Colors.axaml")));
        foreach (var d in BadgeCatalog.Definitions.Values)
            Assert.True(xaml.Contains("x:Key=\"" + d.Color + "\""), $"{d.Id}: color '{d.Color}' not defined");
    }
}

public class HiddenBadgeTests
{
    public HiddenBadgeTests() => BadgeCatalog.Load();

    [Fact]
    public void Eggs_have_hidden_badges_and_they_are_never_computed_or_granted()
    {
        foreach (var id in new[] { HiddenBadges.ChristmasRose, HiddenBadges.NightOwl })
            Assert.Equal(BadgeKind.Hidden, BadgeCatalog.GetById(id)?.Kind);
        Assert.DoesNotContain(BadgeCatalog.GetComputed(), d => d.Kind == BadgeKind.Hidden);
        Assert.DoesNotContain(BadgeCatalog.GetGranted(), d => d.Kind == BadgeKind.Hidden);
    }

    [Fact]
    public void Night_owl_only_at_the_midnight_hour()
    {
        Assert.True(HiddenBadges.IsAfterMidnight(new DateTime(2026, 12, 22, 0, 30, 0)));
        Assert.False(HiddenBadges.IsAfterMidnight(new DateTime(2026, 12, 22, 1, 0, 0)));
        Assert.False(HiddenBadges.IsAfterMidnight(new DateTime(2026, 12, 22, 23, 59, 0)));
    }

    [Fact]
    public void Every_hidden_badge_has_names_in_both_languages()
    {
        foreach (var d in BadgeCatalog.Definitions.Values.Where(d => d.Kind == BadgeKind.Hidden))
            foreach (var lang in new[] { "en-US", "ru-RU" })
                Assert.True(Locales.GetDictionary(lang).ContainsKey(d.NameKey) && Locales.GetDictionary(lang).ContainsKey(d.DescKey), $"{d.Id} {lang}");
    }

    [Fact]
    public void Unlock_saves_a_badge_once_and_ignores_unknown_or_ordinary_ids()
    {
        var file = Path.Combine(Path.GetTempPath(), $"nw-badge-{Guid.NewGuid():N}.json");
        try
        {
            using var prefs = new NullWave.Services.PreferencesService(file);
            Assert.True(HiddenBadges.Unlock(prefs, HiddenBadges.NightOwl));
            Assert.False(HiddenBadges.Unlock(prefs, HiddenBadges.NightOwl));
            Assert.False(HiddenBadges.Unlock(prefs, "nosuchbadge"));
            Assert.False(HiddenBadges.Unlock(prefs, "founder"));
            Assert.Equal([HiddenBadges.NightOwl], prefs.Current.HiddenBadges);
        }
        finally { File.Delete(file); }
    }
}
