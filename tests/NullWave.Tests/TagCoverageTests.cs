using System.Collections.Generic;
using System.Linq;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class TagCoverageTests
{
    private static Track T(string? album, params string[] tags) =>
        new() { Title = "t", Artist = "a", Album = album, Tags = tags.ToList(), MediaType = MediaType.Music };

    [Fact]
    public void Counts_tagged_songs_average_and_missing_albums()
    {
        var c = TagCoverage.Compute([T("x", "rock", "Indie"), T(null, "rock"), T("y"), T("z", " ")]);
        Assert.Equal(4, c.Total);
        Assert.Equal(2, c.Tagged);
        Assert.Equal(50, c.TaggedPercent);
        Assert.Equal(1, c.NoAlbum);
        Assert.Equal(0.8, c.AverageTags);   // (2 + 1 + 0 + 0) / 4 = 0.75, rounded to one place
    }

    [Fact]
    public void Top_tags_ignore_case_and_count_a_song_once()
    {
        var c = TagCoverage.Compute([T("a", "Rock", "rock", "pop"), T("a", "ROCK"), T("a", "jazz")]);
        Assert.Equal(("rock", 2), c.TopTags[0]);
        Assert.Equal(3, c.TopTags.Count);
    }

    [Fact]
    public void Radio_and_audiobooks_are_left_out_and_empty_library_is_zero()
    {
        var radio = new Track { Title = "r", MediaType = MediaType.Radio, Tags = ["x"] };
        Assert.Equal(0, TagCoverage.Compute([radio]).Total);
        Assert.Equal(0, TagCoverage.Compute([]).TaggedPercent);
    }

    [Fact]
    public void Average_counts_a_repeated_tag_once_like_the_top_list() =>
        Assert.Equal(1, TagCoverage.Compute([T("a", "Rock", "rock ")]).AverageTags);
}
