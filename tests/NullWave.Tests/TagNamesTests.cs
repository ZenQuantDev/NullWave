using System.Collections.Generic;
using System.Linq;
using NullWave.Helpers;
using NullWave.Services.Integration;
using Xunit;

namespace NullWave.Tests;

public class TagNamesTests
{
    [Theory]
    [InlineData("Hip Hop", "hip-hop")]
    [InlineData("HipHop", "hip-hop")]
    [InlineData("R&B", "r&b")]
    [InlineData("rnb", "r&b")]
    [InlineData("Drum & Bass", "drum and bass")]
    [InlineData("D'n'B", "drum and bass")]
    [InlineData("Lo Fi", "lo-fi")]
    [InlineData(" Shoegaze ", "Shoegaze")]
    public void One_spelling_per_tag(string tag, string expected) => Assert.Equal([expected], TagNames.Clean([tag]));

    [Fact]
    public void Repeated_and_blocked_tags_go_and_the_limit_holds() =>
        Assert.Equal(["Rock", "hip-hop", "a", "b", "c"], TagNames.Clean(["Rock", "rock", "seen live", "", "hip hop", "Hip-Hop", "a", "b", "c", "d"]));

    [Theory]
    [InlineData("Hip-Hop/Rap", 2004, "hip-hop|Rap|2004")]
    [InlineData("Rock; Pop", 0, "Rock|Pop")]
    [InlineData("Music", 2024, "")]           // yt-dlp: the YouTube category and the day of the upload
    [InlineData("People & Blogs", 2024, "")]
    [InlineData(null, 1999, "")]
    [InlineData("Jazz", 9999, "Jazz")]
    public void Genre_and_year_of_a_file(string? genre, int year, string expected) =>
        Assert.Equal(expected, string.Join("|", TagNames.FromFile(genre == null ? null : [genre], (uint)year)));

    [Theory]
    [InlineData("1999", true)]
    [InlineData("90s", false)]
    [InlineData("3000", false)]
    public void Years_are_told_apart(string tag, bool year) => Assert.Equal(year, TagNames.IsYear(tag));

    [Fact]
    public void The_common_spellings_are_known_to_the_profile_chart() =>
        Assert.All(new[] { "hip hop", "rnb", "lo fi", "synth pop", "k pop" }, t => Assert.NotNull(TagTaxonomy.Normalize(TagNames.Clean([t]).Single())));
}
