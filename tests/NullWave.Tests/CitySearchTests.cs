using NullWave.Services.SmartSorting;
using Xunit;

namespace NullWave.Tests;

public class CitySearchTests
{
    [Fact]
    public void Parse_reads_places_and_leaves_out_repeated_and_broken_ones()
    {
        var found = CitySearch.Parse("""
        {"results":[
          {"name":"Berlin","latitude":52.52437,"longitude":13.41053,"admin1":"Berlin","country":"Германия"},
          {"name":"Berlin","latitude":44.46867,"longitude":-71.18508,"admin1":"New Hampshire","country":"United States"},
          {"name":"Berlin","latitude":44.5,"longitude":-71.2,"admin1":"New Hampshire","country":"United States"},
          {"name":"Nowhere","latitude":null}
        ]}
        """);

        Assert.Equal([new CityMatch("Berlin, Германия", 52.52, 13.41), new CityMatch("Berlin, New Hampshire, United States", 44.47, -71.19)], found);
    }

    [Fact]
    public void Parse_returns_nothing_when_no_city_matches() => Assert.Empty(CitySearch.Parse("""{"generationtime_ms":0.5}"""));
}
