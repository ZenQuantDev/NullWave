using NullWave.Taskbar;
using Xunit;

namespace NullWave.Tests;

/// <summary>A sung line that is too long for its place is shown in parts, one after another, and never moves.</summary>
public sealed class SungPartsTests
{
    private static bool Fits(string text) => text.Length <= 25; // as if every letter were equally wide

    [Fact]
    public void A_short_line_stays_whole() => Assert.Equal(["Flashing lights"], SungParts.Split("Flashing lights", Fits));

    [Fact] // one word alone at the end would be gone before it is read
    public void A_long_line_is_cut_between_words_into_parts_of_similar_length()
    {
        const string line = "She don't believe in shooting stars, but she believes in shoes and cars";
        var parts = SungParts.Split(line, Fits);
        Assert.Equal(line, string.Join(" ", parts));
        Assert.Equal(["She don't believe", "in shooting stars,", "but she believes", "in shoes and cars"], parts); // filled up one by one, the last would be "cars"
    }

    [Fact] // Japanese has no spaces, and a picture sign is two characters
    public void A_line_without_spaces_is_cut_between_letters()
    {
        var line = string.Concat(Enumerable.Repeat("夜に駆ける🎵", 9));
        var parts = SungParts.Split(line, Fits);
        Assert.Equal(line, string.Concat(parts));
        Assert.All(parts, p => { Assert.True(Fits(p)); Assert.False(char.IsLowSurrogate(p[0])); });
    }

    [Fact]
    public void Nothing_fits_a_place_without_room_and_it_still_ends() => Assert.NotEmpty(SungParts.Split("la la la", _ => false));

    [Theory]
    [InlineData(40, 3, 3)]    // the next line comes after 3 s: all of it in this time
    [InlineData(40, 20, 4)]   // a long pause follows: as fast as it is sung, not over the whole pause
    [InlineData(40, 0, 4)]    // the last line: nothing follows
    public void The_time_ends_with_the_next_line(int letters, double gap, double time) =>
        Assert.Equal(time, SungParts.Time(new string('a', letters), gap), 3);

    [Theory]
    [InlineData(0, 0, 2)]
    [InlineData(1.5, 0, 0.5)]
    [InlineData(2, 1, 0)]     // the last part stays until the next line
    [InlineData(99, 1, 0)]
    public void Each_part_has_time_for_its_length(double since, int part, double left)
    {
        var (now, rest) = SungParts.At(["aaaa", "bb"], 3, since);
        Assert.Equal(part, now);
        Assert.Equal(left, rest, 3);
    }

    [Theory] // the line must be seen on a dark and on a light taskbar
    [InlineData(0x88, 0x17, 0x98, false)] // a dark purple, the Windows accent of the owner
    [InlineData(0x00, 0x00, 0x00, false)]
    [InlineData(0xEA, 0xB3, 0x08, true)]
    [InlineData(0xFF, 0xFF, 0xFF, true)]
    public void A_colour_that_cannot_be_seen_gets_lighter_or_darker(byte r, byte g, byte b, bool light)
    {
        Assert.True(LineColour.Contrast((r, g, b), light) < 3);
        Assert.True(LineColour.Contrast(LineColour.Readable((r, g, b), light), light) >= 3);
    }

    [Theory]
    [InlineData(0xD4, 0x81, 0x9A, false)]
    [InlineData(0x88, 0x17, 0x98, true)]
    public void A_colour_that_can_be_seen_stays(byte r, byte g, byte b, bool light) => Assert.Equal((r, g, b), LineColour.Readable((r, g, b), light));
}
