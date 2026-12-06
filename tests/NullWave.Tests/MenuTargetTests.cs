using System.Collections.Generic;
using Avalonia.Controls;
using NullWave.Models;
using NullWave.ViewModels;
using NullWave.Views.Menus;
using Xunit;

namespace NullWave.Tests;

/// <summary>Which tracks a right-click action hits, and how the shared menu tidies its entries.</summary>
public class MenuTargetTests
{
    private static readonly Track A = new() { Title = "A" }, B = new() { Title = "B" }, C = new() { Title = "C" };

    [Fact]
    public void Clicking_inside_a_multi_selection_targets_the_whole_selection()
        => Assert.Equal(new[] { A, B }, LibraryViewModel.ResolveTargets(A, new[] { A, B }, null));

    [Fact]
    public void Clicking_outside_the_selection_targets_only_the_clicked_track()
        => Assert.Equal(new[] { C }, LibraryViewModel.ResolveTargets(C, new[] { A, B }, null));

    [Fact]
    public void An_explicit_list_wins_over_the_selection()
        => Assert.Equal(new[] { C }, LibraryViewModel.ResolveTargets(new List<Track> { C }, new[] { A, B }, A));

    [Fact]
    public void No_scope_falls_back_to_selection_then_focused_track_then_nothing()
    {
        Assert.Equal(new[] { A, B }, LibraryViewModel.ResolveTargets(null, new[] { A, B }, C));
        Assert.Equal(new[] { C }, LibraryViewModel.ResolveTargets(null, new Track[0], C));
        Assert.Empty(LibraryViewModel.ResolveTargets(null, new Track[0], null));
    }

    [Fact]
    public void Tidy_drops_nulls_and_stray_separators()
    {
        var item = new MenuItem();
        var result = AppMenu.Tidy(new object?[] { new Separator(), null, item, new Separator(), null, new Separator(), new Separator() });
        Assert.Equal(new object[] { item }, result);
    }

    [Fact]
    public void Tidy_keeps_one_separator_between_groups()
    {
        var a = new MenuItem();
        var b = new MenuItem();
        var result = AppMenu.Tidy(new object?[] { a, new Separator(), null, new Separator(), b });
        Assert.Equal(3, result.Count);
        Assert.IsType<Separator>(result[1]);
    }
}
