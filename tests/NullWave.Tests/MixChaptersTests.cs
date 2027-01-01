using NullWave.Helpers;

namespace NullWave.Tests;

public class MixChaptersTests
{
    private const string Json = """
        {"title":"Summer Mix","chapters":[
          {"start_time":0,"end_time":200,"title":"Daft Punk - One More Time"},
          {"start_time":200.5,"end_time":400,"title":"Some Song (Official Video)"},
          {"start_time":400,"end_time":600}]}
        """;

    [Theory]
    [InlineData(25, 3, true)]
    [InlineData(19, 5, false)]   // too short
    [InlineData(60, 2, false)]   // too few chapters
    public void Offer_needs_a_long_video_with_enough_chapters(int minutes, int chapters, bool expected) =>
        Assert.Equal(expected, MixChapters.ShouldOffer(TimeSpan.FromMinutes(minutes), chapters));

    [Fact]
    public void Parse_numbers_the_chapters_and_tolerates_a_missing_title()
    {
        var list = MixChapters.Parse(Json);

        Assert.Equal(3, list.Count);
        Assert.Equal(new MixChapter(2, "Some Song (Official Video)", TimeSpan.FromSeconds(200.5)), list[1]);
        Assert.Equal("", list[2].Title);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("{\"chapters\":null}")]
    public void Parse_gives_an_empty_list_for_anything_unreadable(string json) =>
        Assert.Empty(MixChapters.Parse(json));

    [Fact]
    public void TrackInfo_splits_artist_and_title_or_keeps_the_uploader()
    {
        var chapters = MixChapters.Parse(Json);

        Assert.Equal(("Daft Punk", "One More Time"), MixChapters.TrackInfo(chapters[0], "DJ Someone"));
        Assert.Equal(("DJ Someone", "Some Song"), MixChapters.TrackInfo(chapters[1], "DJ Someone"));
        Assert.Equal("Track 03", MixChapters.TrackInfo(chapters[2], "DJ Someone").Title);
    }

    [Theory]
    [InlineData(3, "3. Investigations", "Investigations")]
    [InlineData(3, "03) Investigations", "Investigations")]
    [InlineData(3, "[03] Investigations", "Investigations")]
    [InlineData(3, "4. Investigations", "4. Investigations")]
    [InlineData(7, "7 Rings", "7 Rings")]
    [InlineData(1, "1.5 Seconds", "1.5 Seconds")]
    [InlineData(2, "2.", "2.")]
    public void The_list_number_of_a_chapter_is_not_part_of_the_title(int number, string chapter, string expected) =>
        Assert.Equal(expected, MixChapters.TrackInfo(new MixChapter(number, chapter, TimeSpan.Zero), "DJ").Title);

    [Theory]
    [InlineData("007 Song.mp3", 7)]
    [InlineData("12 - x.opus", 12)]
    [InlineData("no number.mp3", 0)]
    public void The_chapter_number_comes_from_the_file_name(string path, int expected) =>
        Assert.Equal(expected, MixChapters.NumberFromFileName(path));
}
