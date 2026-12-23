using System;
using System.Collections.Generic;
using System.Linq;
using NullWave.Plugins.Contracts;
using NullWave.Services.Plugins.Store;
using NullWave.ViewModels.Settings;
using Xunit;

namespace NullWave.Tests;

/// <summary>What the plugin store card shows for a signed list.</summary>
public class PluginStoreRowsTests
{
    private static StoreEntry E(string id, string version, string? name = null) =>
        new(id, name ?? id, "a", version, "d", [ProviderKind.Radio], "https://x", "00", "00");

    private static List<StoreRowViewModel> Rows(IEnumerable<StoreEntry> entries, params (string Id, string Version)[] installed) =>
        PluginStoreViewModel.RowsFor(new StoreIndex(1, entries.ToList()),
            installed.ToDictionary(i => i.Id, i => i.Version, StringComparer.OrdinalIgnoreCase), "0.7.0");

    [Fact]
    public void Each_plugin_is_one_row_with_its_newest_version_whatever_the_order()
    {
        var rows = Rows([E("b", "1.9.0"), E("b", "1.10.0"), E("b", "1.2.0"), E("a", "1.0.0")]);
        Assert.Equal(["a 1.0.0", "b 1.10.0"], rows.Select(r => $"{r.Name} {r.Version}"));
        Assert.All(rows, r => Assert.True(r.CanInstall));
    }

    [Fact]
    public void A_version_that_needs_a_newer_NullWave_does_not_hide_the_one_that_runs()
    {
        var rows = Rows([E("a", "1.0.0"), E("a", "2.0.0") with { MinHostVersion = "9.0.0" }, E("c", "1.0.0") with { ApiVersion = "99.0" }]);
        Assert.Equal("1.0.0", Assert.Single(rows).Version);
    }

    [Theory]
    [InlineData(null, StoreRowState.Available)]
    [InlineData("1.0.0", StoreRowState.UpdateAvailable)]
    [InlineData("1.1.0", StoreRowState.Installed)]
    [InlineData("1.2.0", StoreRowState.Installed)] // never offers a downgrade
    public void State_follows_the_installed_version(string? installed, StoreRowState expected) =>
        Assert.Equal(expected, StoreRowViewModel.StateFor("1.1.0", installed));

    [Theory]
    [InlineData("1.1.0", StoreRowState.Included)]
    [InlineData("1.0.0", StoreRowState.UpdateAvailable)]
    [InlineData(null, StoreRowState.Available)]
    public void A_plugin_that_ships_with_NullWave_is_offered_only_when_the_store_has_a_newer_one(string? inApp, StoreRowState expected)
    {
        var row = Assert.Single(PluginStoreViewModel.RowsFor(new StoreIndex(1, [E("lastfm", "1.1.0")]), new Dictionary<string, string>(), "0.7.1", _ => inApp));
        Assert.Equal((expected, expected != StoreRowState.Included), (row.State, row.CanInstall));
    }

    [Fact]
    public void A_row_names_the_websites_the_plugin_contacts()
    {
        Assert.Contains("a.example, b.example", Assert.Single(Rows([E("a", "1.0.0") with { AllowedDomains = ["a.example", "b.example"] }])).Contacts);
        Assert.Empty(Assert.Single(Rows([E("a", "1.0.0")])).Contacts);
    }

    [Fact]
    public void Entries_without_an_id_name_or_version_are_left_out() =>
        Assert.Empty(Rows([E(null!, "1.0.0", "x"), E("a", null!), E("b", "1.0.0", " ")]));

    [Fact]
    public void Every_list_problem_has_its_own_text()
    {
        var texts = Enum.GetValues<StoreListProblem>().Select(p => PluginStoreViewModel.Explain(new StoreListException(p, "raw"))).ToList();
        Assert.Equal(texts.Count, texts.Distinct().Count());
        Assert.All(texts, t => Assert.DoesNotContain("Settings_Store", t));
        Assert.Contains("too large", PluginStoreViewModel.Explain(new StoreException("too large")));
    }
}
