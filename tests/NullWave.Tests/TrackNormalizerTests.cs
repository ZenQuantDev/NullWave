using NullWave.Helpers;
using NullWave.Models;
using Xunit;

namespace NullWave.Tests;

public class TrackNormalizerTests
{

    // CLEANING


    [Theory]
    [InlineData("PASTEL GHOST - DARK BEACH (Official Video)", "PASTEL GHOST - DARK BEACH")]
    [InlineData("Tame Impala - The Less I Know The Better [Lyric Video]", "Tame Impala - The Less I Know The Better")]
    [InlineData("Eminem - Rap God (Explicit Version)", "Eminem - Rap God")]
    [InlineData("Daft Punk - Get Lucky (Four Tet Remix)", "Daft Punk - Get Lucky (Four Tet Remix)")]
    [InlineData("The Weeknd - Blinding Lights (Live)", "The Weeknd - Blinding Lights (Live)")]
    [InlineData("Dua Lipa - Levitating (Radio Edit)", "Dua Lipa - Levitating (Radio Edit)")]
    [InlineData("𝕳𝖊𝖑𝖑𝖔 𝖂𝖔𝖗𝖑𝖉", "Hello World")]
    public void CleanTitle_removes_YouTube_clutter(string input, string expected)
    {
        Assert.Equal(expected, TrackNormalizer.CleanTitle(input));
    }

    [Theory]
    [InlineData("EminemMusic", "Eminem")]
    [InlineData("EminemVEVO", "Eminem")]
    [InlineData("Eminem - Topic", "Eminem")]
    [InlineData("Любэ - Тема", "Любэ")]
    [InlineData("Rammstein - Thema", "Rammstein")]
    [InlineData("Shakira - Tema", "Shakira")]
    [InlineData("YOASOBI - トピック", "YOASOBI")]
    [InlineData("Eminem", "Eminem")]
    public void CleanArtist_removes_suffixes(string input, string expected)
    {
        Assert.Equal(expected, TrackNormalizer.CleanArtist(input));
    }


    // SPLITTING


    [Theory]
    [InlineData("PASTEL GHOST ~ DARK BEACH", "PASTEL GHOST", "DARK BEACH")]
    [InlineData("Tame Impala - The Less I Know The Better", "Tame Impala", "The Less I Know The Better")]
    [InlineData("Dr. Dre – I Need A Doctor", "Dr. Dre", "I Need A Doctor")]
    [InlineData("Eminem — Lose Yourself", "Eminem", "Lose Yourself")]
    public void TrySplit_handles_various_separators(string input, string expectedArtist, string expectedTitle)
    {
        var result = TrackNormalizer.TrySplit(input);
        Assert.NotNull(result);
        Assert.Equal(expectedArtist, result.Value.Artist);
        Assert.Equal(expectedTitle, result.Value.Title);
    }

    [Fact]
    public void TrySplit_returns_null_for_no_separator()
    {
        Assert.Null(TrackNormalizer.TrySplit("Just a title without artist"));
    }

    [Theory]
    [InlineData("Eminem, Dr. Dre & Skylar Grey", 3)]
    [InlineData("Eminem feat. Rihanna", 2)]
    [InlineData("Eminem ft. Nate Dogg", 2)]
    [InlineData("Solo Artist", 1)]
    public void SplitArtistCredits_counts_correctly(string input, int expectedCount)
    {
        Assert.Equal(expectedCount, TrackNormalizer.SplitArtistCredits(input).Count);
    }

    [Theory]
    [InlineData("Eminem feat. Rihanna")]
    [InlineData("Eminem Ft. Rihanna")]
    [InlineData("Eminem feat.Rihanna")]
    [InlineData("Eminem feat Rihanna")]
    [InlineData("Eminem featuring Rihanna")]
    public void The_dot_of_feat_is_not_part_of_the_guest(string input)
    {
        Assert.Equal(["Eminem", "Rihanna"], TrackNormalizer.SplitArtistCredits(input));
        Assert.Equal("eminem & rihanna", TrackNormalizer.NormalizeArtistKey(input));
    }


    // NORMALIZATION


    [Theory]
    [InlineData("Eminem", "eminem")]
    [InlineData("Dr. Dre", "dr. dre")]
    [InlineData("Eminem, Dr. Dre", "eminem & dr. dre")]
    [InlineData("Eminem & Dr. Dre", "eminem & dr. dre")]
    [InlineData("  Eminem  ", "eminem")]
    public void NormalizeArtistKey_produces_consistent_keys(string input, string expected)
    {
        Assert.Equal(expected, TrackNormalizer.NormalizeArtistKey(input));
    }

    [Theory]
    [InlineData("Café", "cafe")]
    [InlineData("Naïve", "naive")]
    [InlineData("HELLO WORLD", "helloworld")]
    [InlineData("Hello, World!", "helloworld")]
    public void NormalizeForCompare_strips_diacritics_and_punctuation(string input, string expected)
    {
        Assert.Equal(expected, TrackNormalizer.NormalizeForCompare(input));
    }


    // IDENTITY


    [Fact]
    public void IdentityKey_prefers_url_over_path_over_title()
    {
        var key1 = TrackNormalizer.IdentityKey("Title", "Artist", "https://youtube.com/watch?v=abc", "/path/to/file.mp3");
        Assert.StartsWith("url:", key1);

        var key2 = TrackNormalizer.IdentityKey("Title", "Artist", null, "/path/to/file.mp3");
        Assert.StartsWith("path:", key2);

        var key3 = TrackNormalizer.IdentityKey("Title", "Artist", null, null);
        Assert.StartsWith("ta:", key3);
    }


    // FUZZY MATCHING


    [Theory]
    [InlineData("Lose Yourself", "Eminem", "Lose Yourself", "Eminem", true)]
    [InlineData("Lose Yourself", "Eminem", "Lose Yourself (Official Video)", "Eminem", true)]
    [InlineData("Stan", "Eminem", "Lose Yourself", "Eminem", false)]
    public void LooselyMatch_handles_decorations(string t1, string a1, string t2, string a2, bool expected)
    {
        // LooselyMatch signature: (storedTitle, embeddedTitle, storedArtist, embeddedArtist)
        Assert.Equal(expected, TrackNormalizer.LooselyMatch(t1, t2, a1, a2));
    }


    // PLACEHOLDER DETECTION


    [Theory]
    [InlineData("Unknown Title", true)]
    [InlineData("YouTube track", true)]
    [InlineData("https://youtube.com/watch?v=abc", true)]
    [InlineData("Real Title", false)]
    [InlineData("", true)]
    [InlineData(null, true)]
    public void IsPlaceholderTitle_detects_correctly(string? input, bool expected)
    {
        Assert.Equal(expected, TrackNormalizer.IsPlaceholderTitle(input));
    }

    [Theory]
    [InlineData("Unknown", true)]
    [InlineData("Unknown Artist", true)]
    [InlineData("Eminem", false)]
    [InlineData("", true)]
    [InlineData(null, true)]
    public void IsPlaceholderArtist_detects_correctly(string? input, bool expected)
    {
        Assert.Equal(expected, TrackNormalizer.IsPlaceholderArtist(input));
    }

    [Theory]
    [InlineData("Numb (Official Music Video) [4K UPGRADE] – Linkin Park", "Linkin Park", "Linkin Park", "Numb")]
    [InlineData("Linkin Park - Numb", "Linkin Park", "Linkin Park", "Numb")]
    [InlineData("Группа крови – Кино", "Кино", "Кино", "Группа крови")]
    [InlineData("Кино - Группа крови", "Кино", "Кино", "Группа крови")]
    [InlineData("Eminem - Role Model", "EminemMusic", "Eminem", "Role Model")]
    [InlineData("MONA — Иордан (Official Music Video)", "RAAVA MUSIC", "MONA", "Иордан")]
    [InlineData("Daft Punk - Get Lucky", "Unknown", "Daft Punk", "Get Lucky")]
    public void SplitWithKnownArtist_resolves_order(string raw, string known, string expectedArtist, string expectedTitle)
    {
        var result = TrackNormalizer.SplitWithKnownArtist(raw, known);
        Assert.NotNull(result);
        Assert.Equal(expectedArtist, result.Value.Artist);
        Assert.Equal(expectedTitle, result.Value.Title);
    }

    [Theory]
    [InlineData("Ё", "е")] // Cyrillic yo folds to ye
    [InlineData("ё", "е")]
    [InlineData("Eminem", "eminem")]
    [InlineData("Мот", "мот")]
    public void SearchKey_folds_cyrillic_and_latin(string input, string expected)
    {
        Assert.Equal(expected, TrackNormalizer.SearchKey(input));
    }

    [Theory]
    [InlineData("Eminem - Godzilla ft. Juice WRLD (Official Music Video)", "Lyrical Lemonade", "Eminem, Juice WRLD", "Godzilla")]
    [InlineData("Eminem - Godzilla (feat. Juice WRLD)", "Eminem", "Eminem", "Godzilla (feat. Juice WRLD)")]   // bracket form stays in the title, as before
    [InlineData("Eminem - Godzilla ft. Eminem", "Eminem", "Eminem", "Godzilla")]                               // no duplicate credit
    [InlineData("Daft Punk - One More Time", "Daft Punk", "Daft Punk", "One More Time")]
    public void A_guest_in_the_title_becomes_a_second_artist(string raw, string channel, string artist, string title)
        => Assert.Equal((artist, title), TrackNormalizer.ResolveArtistTitle(raw, channel));

    [Theory]
    [InlineData("Мот feat. Jony - Сопрано", "Мот", "Мот, Jony", "Сопрано")]                      // guest before the dash used to swallow the song
    [InlineData("Eminem ft. Nate Dogg - Till I Collapse (Remix)", "x", "Eminem, Nate Dogg", "Till I Collapse (Remix)")]
    [InlineData("Eminem - Godzilla при уч. Juice WRLD", "x", "Eminem, Juice WRLD", "Godzilla")]
    [InlineData("Кино - Группа крови [Официальное видео]", "Kino", "Кино", "Группа крови")]
    [InlineData("米津玄師 - Lemon 【公式MV】", "Kenshi", "米津玄師", "Lemon")]
    [InlineData("YOASOBI「夜に駆ける」 Official Music Video", "YOASOBI", "YOASOBI", "夜に駆ける")]
    [InlineData("【MV】YOASOBI「夜に駆ける」", "Ayase", "YOASOBI", "夜に駆ける")]
    [InlineData("宇多田ヒカル - First Love (Official Audio) 歌詞", "x", "宇多田ヒカル", "First Love")]
    [InlineData("BTS (방탄소년단) '봄날 (Spring Day)' Official MV", "HYBE", "BTS", "봄날 (Spring Day)")]
    [InlineData("周杰伦 - 晴天 官方MV", "x", "周杰伦", "晴天")]
    [InlineData("Bad Bunny - Tití Me Preguntó (Video Oficial)", "Bad Bunny", "Bad Bunny", "Tití Me Preguntó")]
    [InlineData("Stromae - Papaoutai (Clip officiel)", "Stromae", "Stromae", "Papaoutai")]
    [InlineData("Rammstein - Sonne (Offizielles Video)", "Rammstein", "Rammstein", "Sonne")]
    [InlineData("Rosalía - DESPECHÁ (Letra / Lyrics)", "x", "Rosalía", "DESPECHÁ")]
    public void Titles_in_other_languages_are_cleaned_and_split(string raw, string channel, string artist, string title)
        => Assert.Equal((artist, title), TrackNormalizer.ResolveArtistTitle(raw, channel));

    [Theory]
    [InlineData("Bad Bunny x Drake - Mía (Audio Oficial)", "x", "Bad Bunny, Drake", "Mía")]
    [InlineData("Daddy Yankee × Snow - Informer", "x", "Daddy Yankee, Snow", "Informer")]
    [InlineData("X Ambassadors - Renegades", "X Ambassadors", "X Ambassadors", "Renegades")]   // a capital X in a name is not a collab
    [InlineData("BTS (방탄소년단) - Dynamite", "HYBE", "BTS", "Dynamite")]                      // native name in brackets is dropped
    [InlineData("Кино (Kino) - Группа крови", "x", "Кино (Kino)", "Группа крови")]              // Cyrillic first: left alone
    public void Collabs_and_native_names_are_normalised(string raw, string channel, string artist, string title)
        => Assert.Equal((artist, title), TrackNormalizer.ResolveArtistTitle(raw, channel));

    [Fact]
    public void Con_is_a_collab_only_when_the_library_knows_both_artists()
    {
        var known = TrackNormalizer.ArtistKeys(["Shakira", "Bizarrap"]);
        Assert.Equal(("Shakira, Bizarrap", "Session 53"), TrackNormalizer.ResolveArtistTitle("Shakira con Bizarrap - Session 53", "x", known));
        Assert.Equal(("Shakira con Bizarrap", "Session 53"), TrackNormalizer.ResolveArtistTitle("Shakira con Bizarrap - Session 53", "x"));
    }

    // Cleaning twice must change nothing more: the library cleans what the downloader already cleaned.
    [Theory]
    [InlineData("Eminem - Godzilla ft. Juice WRLD (Official Music Video)", "Lyrical Lemonade")]
    [InlineData("Мот feat. Jony - Сопрано", "Мот")]
    [InlineData("Bad Bunny x Drake - Mía (Audio Oficial)", "x")]
    [InlineData("YOASOBI「夜に駆ける」 Official Music Video", "YOASOBI")]
    [InlineData("BTS (방탄소년단) '봄날 (Spring Day)' Official MV", "HYBE")]
    [InlineData("周杰伦 - 晴天 官方MV", "x")]
    public void Cleaning_is_stable_on_a_second_pass(string raw, string channel)
    {
        var first = TrackNormalizer.ResolveArtistTitle(raw, channel);
        Assert.Equal(first, TrackNormalizer.TidyWithKnownArtist(first.Title, first.Artist));
    }

    [Fact]
    public void ResolveArtistTitle_prefixed_audio_variant_matches_clean_twin()
    {
        var a = TrackNormalizer.ResolveArtistTitle("Tame Impala - The Less I Know The Better (Audio)", "Tame Impala");
        var b = TrackNormalizer.ResolveArtistTitle("The Less I Know The Better", "Tame Impala");
        Assert.Equal(TrackNormalizer.IdentityKey(b.Title, b.Artist), TrackNormalizer.IdentityKey(a.Title, a.Artist));
    }

    // Regression: a playlist of re-uploads ("C418 - Haggstrom - Minecraft Volume Alpha" by channel SMORT)
    // ended up as artist "Haggstrom", title "Minecraft Volume Alpha": the library cleaned the
    // downloader's already-correct result a second time and split the title again.
    [Fact]
    public void Download_then_library_cleaning_keeps_the_real_artist_and_full_title()
    {
        var resolved = TrackNormalizer.ResolveArtistTitle("C418 - Haggstrom - Minecraft Volume Alpha", "SMORT");
        Assert.Equal(("C418", "Haggstrom - Minecraft Volume Alpha"), resolved);

        var tidied = TrackNormalizer.TidyWithKnownArtist(resolved.Title, resolved.Artist);
        Assert.Equal(resolved, tidied);
        Assert.Equal(tidied, TrackNormalizer.TidyWithKnownArtist(tidied.Title, tidied.Artist)); // stable on every pass
    }

    [Theory]
    [InlineData("C418 - Haggstrom", "C418", "C418", "Haggstrom")]      // repeated artist is dropped
    [InlineData("Haggstrom - C418", "C418", "C418", "Haggstrom")]      // swapped order is fixed
    [InlineData("Wet Hands - Minecraft Volume Alpha", "C418", "C418", "Wet Hands - Minecraft Volume Alpha")]
    [InlineData("C418  - Sweden", "C418", "C418", "Sweden")]          // double spaces from uploads
    [InlineData("Daft Punk - One More Time", "Unknown Artist", "Daft Punk", "One More Time")] // no artist yet: split
    public void Tidy_only_removes_the_known_artist_never_re_splits(string title, string artist, string expectedArtist, string expectedTitle)
        => Assert.Equal((expectedArtist, expectedTitle), TrackNormalizer.TidyWithKnownArtist(title, artist));

    [Fact]
    public void A_tail_shared_by_three_songs_of_one_artist_is_their_album()
    {
        var titles = new[] { "Haggstrom - Minecraft Volume Alpha", "Wet Hands - Minecraft Volume Alpha", "Sweden - Minecraft Volume Alpha", "Sweden" };
        var albums = TrackNormalizer.SharedAlbumSuffixes(titles);
        Assert.Equal(("Haggstrom", "Minecraft Volume Alpha"), TrackNormalizer.StripAlbumSuffix(titles[0], albums));
        Assert.Null(TrackNormalizer.StripAlbumSuffix("Sweden", albums));
    }

    [Theory]
    [InlineData("Radio Edit")]
    [InlineData("Remastered 2011")]
    [InlineData("Live")]
    public void Version_labels_are_never_taken_for_an_album(string tail)
        => Assert.Empty(TrackNormalizer.SharedAlbumSuffixes(new[] { $"A - {tail}", $"B - {tail}", $"C - {tail}" }));

    [Fact]
    public void Two_songs_are_not_enough_to_call_a_tail_an_album()
        => Assert.Empty(TrackNormalizer.SharedAlbumSuffixes(new[] { "Intro - Part One", "Outro - Part One" }));
}