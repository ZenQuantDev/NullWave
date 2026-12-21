using System.Linq;
using System.Text.Json;
using NullWave.Helpers;
using NullWave.Models;
using Xunit;

namespace NullWave.Tests;

/// <summary>Sidebar sections (FUTURE-DESIGN 6): saved order, migration and that hiding loses nothing.</summary>
public class SidebarSectionsTests
{
    [Fact]
    public void An_empty_or_missing_order_is_todays_layout()
    {
        Assert.Equal(SidebarSections.DefaultOrder, SidebarSections.Normalize(null));
        Assert.Equal(SidebarSections.DefaultOrder, SidebarSections.Normalize(new string[0]));
    }

    [Fact]
    public void A_saved_order_drops_unknown_and_repeated_ids_and_adds_missing_ones_last()
    {
        var order = SidebarSections.Normalize(new[] { "unpinned", "nonsense", "unpinned", "filters" });
        Assert.Equal(new[] { "unpinned", "filters", "sources", "folders" }, order);
    }

    [Theory]
    [InlineData("filters", -1, "filters,sources,folders,unpinned")]   // stays put at the top
    [InlineData("filters", 1, "sources,filters,folders,unpinned")]
    [InlineData("unpinned", -2, "filters,unpinned,sources,folders")]
    [InlineData("unpinned", 1, "filters,sources,folders,unpinned")]   // stays put at the bottom
    [InlineData("missing", 1, "filters,sources,folders,unpinned")]
    public void Moving_a_section_changes_only_its_place(string id, int delta, string expected) =>
        Assert.Equal(expected, string.Join(",", SidebarSections.Move(null, id, delta)));

    [Fact]
    public void Old_preferences_without_the_new_fields_show_the_same_sidebar_as_before()
    {
        var old = JsonSerializer.Deserialize<Preferences>("""{"ShowSidebarFilters":true,"ShowSidebarSources":false}""")!;
        Assert.Equal(SidebarSections.DefaultOrder, SidebarSections.Normalize(old.SidebarSectionOrder));
        Assert.Empty(old.SidebarCollapsedSections);
        Assert.True(old.ShowSidebarFolders && old.ShowSidebarUnpinned);
        Assert.False(old.ShowSidebarSources); // the old switch still decides
    }

    [Fact]
    public void Order_and_folded_sections_survive_a_save_and_load_and_hiding_changes_no_data()
    {
        var p = new Preferences { SidebarSectionOrder = SidebarSections.Move(null, "sources", -1), ShowSidebarFolders = false };
        p.SidebarCollapsedSections.Add("filters");
        p.PinnedItems.Add(new PinnedItemData { Key = "search:x", Type = NavItemType.SavedSearch, Label = "x", TargetQuery = "x" });

        var back = JsonSerializer.Deserialize<Preferences>(JsonSerializer.Serialize(p))!;

        Assert.Equal(new[] { "sources", "filters", "folders", "unpinned" }, SidebarSections.Normalize(back.SidebarSectionOrder));
        Assert.Equal(new[] { "filters" }, back.SidebarCollapsedSections);
        Assert.False(back.ShowSidebarFolders);
        Assert.Single(back.PinnedItems); // hiding a section never removes what is in it
    }
}
