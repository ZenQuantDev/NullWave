using NullWave.Helpers;
using Xunit;

namespace NullWave.Tests;

public class RadioStationCatalogTests
{
    [Theory]
    [InlineData("https://www.nts.live/1", true)]
    [InlineData("https://nts.live/", true)]
    [InlineData("https://events.live/show", false)] // ends with "nts.live" but is another site
    public void A_known_radio_site_is_matched_by_its_whole_name(string url, bool known) =>
        Assert.Equal(known, RadioStationCatalog.TryGetChannels(url, out _, out _));
}
