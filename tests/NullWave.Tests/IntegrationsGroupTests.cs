using System.Linq;
using NullWave.Plugins.Contracts;
using NullWave.ViewModels.Settings;
using Xunit;

namespace NullWave.Tests;

public class IntegrationsGroupTests
{
    [Fact]
    public void Rows_are_grouped_by_kind_and_only_the_first_of_each_kind_gets_a_heading()
    {
        var rows = new[] { ("a", ProviderKind.Weather), ("b", ProviderKind.Download), ("c", ProviderKind.Weather) };
        var grouped = IntegrationsHubViewModel.Group(rows, r => r.Item2).ToList();

        Assert.Equal(["b", "a", "c"], grouped.Select(g => g.Item.Item1)); // stable within a kind
        Assert.Equal([ProviderKind.Download, ProviderKind.Weather, (ProviderKind?)null], grouped.Select(g => g.Header));
    }
}
