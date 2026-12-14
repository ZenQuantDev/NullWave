using System.Collections.Generic;
using System.Linq;
using NullWave.ViewModels;
using Xunit;

namespace NullWave.Tests;

public class SavedSearchTests
{
    [Fact]
    public void New_search_goes_first_trimmed_and_a_repeat_moves_up_ignoring_case()
    {
        var l = new List<string> { "jazz", "tag:rock" };
        Assert.True(MainViewModel.AddSavedSearch(l, "  TAG:Rock "));
        Assert.Equal(new[] { "TAG:Rock", "jazz" }, l);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void Empty_search_is_not_saved(string? q)
    {
        var l = new List<string> { "a" };
        Assert.False(MainViewModel.AddSavedSearch(l, q));
        Assert.Single(l);
    }

    [Fact]
    public void List_keeps_only_the_newest_twenty()
    {
        var l = new List<string>();
        for (var i = 0; i < 25; i++) MainViewModel.AddSavedSearch(l, "q" + i);
        Assert.Equal(MainViewModel.MaxSavedSearches, l.Count);
        Assert.Equal("q24", l[0]);
        Assert.DoesNotContain("q0", l);
    }
}
