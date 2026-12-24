using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NullWave.Models;

namespace NullWave.Helpers;

/// <summary>
/// Single source of truth for track identity, title/artist cleaning, and fuzzy matching.
/// Replaces: TitleSanitizer, TrackTitleParser, LibraryService.CleanYouTubeArtifacts,
/// NormalizeArtistKey, SplitArtistCredits, TitlesLooselyMatch, IsDuplicate.
/// </summary>
public static partial class TrackNormalizer
{
    // --- Regex patterns ---
    
    // A bracket whose text holds an upload word. Words of spaced scripts need a word boundary; Chinese, Japanese and
    // Korean words do not have one ("公式MV" is one word to the regex), so they are matched as plain text.
    [GeneratedRegex(@"[\(\[\{«「『【（［〔][^\)\]\}»」』】）］〕]*?(?:\b(?:official|video|audio|music|lyric|lyrics|visualizer|clip|explicit|clean|hq|hd|4k|uncensored|download|caption|captions|cc|unreleased|spatial|atmos|mv|m/v|pv|oficial|officiel\w*|offiziell\w*|ufficiale|paroles|letra|testo|legendado|videoclip|musikvideo|vídeo|áudio|официальн\w*|клип|премьера|аудио|видео|текст|лирика)s?\b|公式|官方|歌詞|歌词|音源|完整版|高清|가사|공식|뮤직비디오)[^\)\]\}»」』】）］〕]*?[\)\]\}»」』】）］〕]", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex BracketGarbageRegex();

    [GeneratedRegex(@"\b(official\s+video|official\s+music\s+video|official\s+audio|official\s+m/?v|lyric\s+video|lyrics|official\s+visualizer|unreleased|explicit\s+version|clean\s+version|video\s+oficial|audio\s+oficial|clip\s+officiel|offizielles\s+video)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex LooseGarbageRegex();

    // The same words without brackets, only at the very end: "晴天 官方MV", "First Love 歌詞".
    [GeneratedRegex(@"\s*(?:官方\s*(?:完整版|高清版?|音[频頻])?\s*(?:MV)?|公式\s*(?:MV|音源)?|歌詞付き|歌詞|歌词|动态歌词|가사|공식\s*MV|뮤직비디오)\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex LooseCjkTrailingRegex();

    // "Artist「Title」" (Japanese) and "Artist 'Title'" (Korean): no dash, the quotes mark the title.
    [GeneratedRegex(@"^(.+?)\s*[「『](.+?)[」』]\s*$", RegexOptions.Compiled)]
    private static partial Regex CornerQuotedRegex();

    [GeneratedRegex(@"^(.+?)\s+['""‘“](.+?)['""’”]\s*$", RegexOptions.Compiled)]
    private static partial Regex SpacedQuotedRegex();

    [GeneratedRegex(@"[\s,\-\|]+(ft\.?|feat\.?|featuring|with)\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex TrailingFeatureRegex();

    // "feat. Guest" outside brackets, up to a " - " or a bracket. Used both to cut the guest out and to read the name.
    private const string GuestWords = @"(?:ft\.?|feat\.?|featuring|фит\.?|при\s+уч(?:\.|астии)?)";

    [GeneratedRegex(@"\s+" + GuestWords + @"\s+.+?(?=\s+[-–—]\s|\s*[\(\[]|$)", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex FeatureRegex();

    [GeneratedRegex(@"^(.+?)\s*(?:\/\/\/|\/\/|⧸|⧵|~|∞|·|•)\s*(.+)$", RegexOptions.Compiled)]
    private static partial Regex ExoticSeparatorRegex();

    // YouTube names an auto-made artist channel "<Artist> - Topic" and translates the word for each viewer language.
    [GeneratedRegex(@"\s*-\s*(?:Topic|Тема|Thema|Tema|Tópico|Temat|Argomento|Thème|トピック|주제)\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex TopicSuffixRegex();

    /// <summary>True for a channel name like "Artist - Topic" (or its translation).</summary>
    public static bool HasTopicSuffix(string name) => TopicSuffixRegex().IsMatch(name);

    /// <summary>"Artist - Topic" (or its translation) becomes "Artist".</summary>
    public static string StripTopicSuffix(string name) => TopicSuffixRegex().Replace(name, "").Trim();

    [GeneratedRegex(@"(?<=\S)\s+official(?:\s+channel)?\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex OfficialSuffixRegex();

    /// <summary>The artist behind a channel name, for asking online sources: "Artist Official" and "Artist - Topic" are "Artist".
    /// Saved names are not changed with it: the songs a library already has would become a second artist.</summary>
    public static string ArtistOfChannel(string name) => OfficialSuffixRegex().Replace(StripTopicSuffix(name), "").Trim();

    // "Bad Bunny x Drake": a lone lowercase x or × between spaces is a collaboration (an upper-case X in a name is not).
    [GeneratedRegex(@"\s*(?:,|&|\bfeat\.?\b|\bft\.?\b|\bfeaturing\b|(?<=\s)(?-i:[x×])(?=\s))\s*", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex ArtistSeparatorRegex();

    [GeneratedRegex(@"\b(?:ft\.?|feat\.?|featuring|with|vs\.?)\s+(.+?)(?=\s*[\(\[\-–-]|$)", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex FeatureArtistRegex();

    [GeneratedRegex(@"[\(\[](.*?)[\)\]]", RegexOptions.Compiled)]
    private static partial Regex BracketContentRegex();

    [GeneratedRegex(@"\b(?:remix|mix|edit|live|remaster(?:ed)?|version|slowed|sped|reverb|part|pt|acoustic|instrumental|demo|mono|stereo|bonus|cover|extended|reprise|session|\d{4})\b", RegexOptions.IgnoreCase)]
    private static partial Regex VersionTagRegex();

    // The guest's name from "Song ft. Guest" or "Artist ft. Guest - Song".
    [GeneratedRegex(@"\s+" + GuestWords + @"\s+(.+?)(?=\s+[-–—]\s|\s*[\(\[]|$)", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex TitleGuestRegex();

    [GeneratedRegex(@"\s+", RegexOptions.Compiled)]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex(@"[\s\-\|,•·]+$", RegexOptions.Compiled)]
    private static partial Regex TrailingPunctuationRegex();

    // Emoji and music notes an uploader tacks on the end ("Adele 🎵"). Letters outside the BMP are not in this range.
    [GeneratedRegex(@"(?:\s*(?:[\uD83C-\uD83E][\uDC00-\uDFFF]|[♪♫♥\uFE0F\u200D]))+\s*$")]
    private static partial Regex TrailingEmojiRegex();

    // --- Constants ---
    
    private static readonly string[] ClassicSeparators = { " - ", " – ", " — " };
    
    private static readonly HashSet<string> PlaceholderTitles = new(StringComparer.OrdinalIgnoreCase)
    {
        "Unknown Title",
        "YouTube track",
        "SoundCloud track",
        "Spotify track",
        "Radio track",
        "Audiobook track"
    };

    private static readonly HashSet<string> DecorationTokens = new(StringComparer.Ordinal)
    {
        "official", "music", "video", "audio", "lyric", "lyrics",
        "ft", "feat", "featuring", "hd", "hq", "mv", "prod", "produced", "by",
        "and", "with", "of", "in", "on", "part", "pt", "the", "that", "this"
    };


    // CLEANING


    /// <summary>Strips YouTube clutter, bracket garbage, and trailing features from a title.</summary>
    public static string CleanTitle(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var cleaned = FlattenUnicodeFonts(raw);
        return ApplyScrubbingPasses(cleaned);
    }

    /// <summary>Strips Topic/VEVO/Music suffixes from an artist name. "Music" only when it is glued on ("AdeleMusic"): "Roxy Music" is a name.</summary>
    public static string CleanArtist(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var artist = raw.Trim();
        
        if (artist.EndsWith("Music", StringComparison.OrdinalIgnoreCase) && artist.Length > 5 && !char.IsWhiteSpace(artist[^6]))
            artist = artist[..^5];
        if (artist.EndsWith("VEVO", StringComparison.OrdinalIgnoreCase) && artist.Length > 4)
            artist = artist[..^4];
        
        artist = TopicSuffixRegex().Replace(artist, "").Trim();
        return StripNativeAlias(artist);
    }


    /// <summary>"BTS (방탄소년단)" -> "BTS": a Latin name followed by the same name in another script. "Кино (Kino)" is left alone.</summary>
    private static string StripNativeAlias(string artist)
    {
        var open = artist.LastIndexOfAny(['(', '（']);
        if (open <= 0 || artist[^1] is not (')' or '）')) return artist;
        var head = artist[..open].TrimEnd();
        var inner = artist[(open + 1)..^1];
        static bool Latin(char c) => char.IsLetter(c) && c < 'ɐ';
        static bool Foreign(char c) => char.IsLetter(c) && c >= 'ɐ';
        return head.Length > 0 && head.Any(Latin) && !head.Any(Foreign) && inner.Any(Foreign) && !inner.Any(Latin) ? head : artist;
    }

    /// <summary>"A x B" becomes "A, B"; "A con B" only when the library already knows both (con is also a plain word).</summary>
    public static string NormalizeCollab(string artist, IReadOnlySet<string>? libraryArtists = null)
    {
        var parts = ArtistSeparatorRegex().Split(artist).Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
        if (libraryArtists != null && parts.Count == 1 && ConWordRegex().Split(artist) is { Length: 2 } con
            && con.All(p => libraryArtists.Contains(NormalizeForCompare(CleanArtist(p.Trim())))))
            return $"{con[0].Trim()}, {con[1].Trim()}";
        return parts.Count > 1 && artist.Contains(',') == false && artist.Contains('&') == false && !FeatWordRegex().IsMatch(artist)
            ? string.Join(", ", parts)
            : artist;
    }

    [GeneratedRegex(@"\s+con\s+", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex ConWordRegex();

    [GeneratedRegex(@"\b(?:feat|ft|featuring)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex FeatWordRegex();

    // SPLITTING


    /// <summary>Tries to split "Artist - Title" or "Artist ~ Title" into parts.</summary>
    public static (string Artist, string Title)? TrySplit(string rawTitle)
    {
        if (string.IsNullOrWhiteSpace(rawTitle)) return null;

        var cleaned = CleanTitle(rawTitle);
        cleaned = FeatureRegex().Replace(cleaned, string.Empty).Trim();

        // Try exotic separators first (PASTEL GHOST ~ POSSESSION)
        var exoticMatch = ExoticSeparatorRegex().Match(cleaned);
        if (exoticMatch.Success)
        {
            var artist = exoticMatch.Groups[1].Value.Trim();
            var title = exoticMatch.Groups[2].Value.Trim();
            if (artist.Length > 1 && title.Length > 1)
                return (artist, title);
        }

        // Fallback to classic dash separators
        foreach (var sep in ClassicSeparators)
        {
            var idx = cleaned.IndexOf(sep, StringComparison.Ordinal);
            if (idx <= 0) continue;

            var artist = cleaned[..idx].Trim();
            var title = cleaned[(idx + sep.Length)..].Trim();

            if (artist.Length > 0 && title.Length > 0)
                return (artist, title);
        }

        foreach (var quoted in new[] { CornerQuotedRegex().Match(cleaned), SpacedQuotedRegex().Match(cleaned) })
            if (quoted.Success && quoted.Groups[1].Value.Trim() is { Length: > 0 } a && quoted.Groups[2].Value.Trim() is { Length: > 0 } t)
                return (a, t);

        return null;
    }

    /// <summary>Splits "Artist1, Artist2 & Artist3" into individual credits.</summary>
    public static List<string> SplitArtistCredits(string artist)
    {
        if (string.IsNullOrWhiteSpace(artist)) return new List<string>();
        return ArtistSeparatorRegex()
            .Split(artist)
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .ToList();
    }


    // NORMALIZATION (for grouping/searching)


    /// <summary>Normalizes artist name for grouping: lowercase, collapse separators, strip format chars.</summary>
    public static string NormalizeArtistKey(string artist)
    {
        if (string.IsNullOrWhiteSpace(artist)) return string.Empty;
        
        var stripped = new string(artist.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.Format).ToArray());
        var collapsed = WhitespaceRegex().Replace(stripped.Normalize(NormalizationForm.FormKC).Trim(), " ");
        return ArtistSeparatorRegex().Replace(collapsed, " & ").ToLowerInvariant();
    }

    /// <summary>Strips accents on Latin letters (é→e) and ё, then non-alphanumeric chars, for fuzzy comparison.
    /// Marks that make a different letter (й, ば) stay; a name made of symbols only is compared as it is.</summary>
    public static string NormalizeForCompare(string s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        if (Normalized.TryGetValue(s, out var known)) return known;
        if (Normalized.Count >= 50_000) Normalized.Clear(); // simple bound: the next pass refills what is still needed
        return Normalized[s] = Normalize(s);
    }

    // An import checks every new song against the whole library, so the same names are asked for again and again.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> Normalized = new(StringComparer.Ordinal);

    private static string Normalize(string s)
    {
        var decomposed = s.Normalize(NormalizationForm.FormD);
        var kept = new StringBuilder(decomposed.Length);
        var letter = '\0';
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) { letter = c; kept.Append(c); }
            else if (!(letter < '\u0300' || (letter is 'е' or 'Е' && c == '\u0308'))) kept.Append(c);
        }
        var folded = kept.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();
        var plain = new string(folded.Where(char.IsLetterOrDigit).ToArray());
        return plain.Length > 0 ? plain : folded.Trim();
    }


    // IDENTITY (for duplicate detection)


    /// <summary>Generates a canonical key for "is this the same track?" Used by IsDuplicate, RemoveDuplicates, M3U import.</summary>
    public static string IdentityKey(string? title, string? artist, string? url = null, string? filePath = null)
    {
        // URL takes priority (exact match)
        if (!string.IsNullOrWhiteSpace(url))
            return $"url:{url.ToLowerInvariant()}";
        
        // FilePath takes second priority (exact match)
        if (!string.IsNullOrWhiteSpace(filePath))
            return $"path:{filePath.ToLowerInvariant()}";
        
        // Fall back to normalized title+artist
        var normTitle = NormalizeForCompare(title ?? "");
        var normArtist = NormalizeForCompare(artist ?? "");
        return $"ta:{normArtist}|{normTitle}";
    }


    // FUZZY MATCHING (for VerifyLinks)


    /// <summary>Loose matching for VerifyLinks: handles "Artist - Title" splits, decorations, partial matches.</summary>
    public static bool LooselyMatch(string storedTitle, string embeddedTitle, string storedArtist = "", string embeddedArtist = "")
    {
        var cST = CleanTitle(storedTitle);
        var cET = CleanTitle(embeddedTitle);
        var cEA = CleanArtist(embeddedArtist);

        // Handle "Artist - Title" in embedded
        if (cET.Contains(" - "))
        {
            var s = cET.Split(new[] { " - " }, 2, StringSplitOptions.None);
            if (s.Length == 2)
            {
                var lN = NormalizeArtistKey(s[0]);
                var sAN = NormalizeArtistKey(storedArtist);
                var eAN = NormalizeArtistKey(cEA);
                
                if (lN == sAN || lN == eAN || string.IsNullOrWhiteSpace(cEA) || cEA.Equals("Unknown", StringComparison.OrdinalIgnoreCase))
                {
                    cEA = string.IsNullOrWhiteSpace(cEA) ? s[0].Trim() : cEA;
                    cET = s[1].Trim();
                }
            }
        }

        // Handle "Artist - Title" in stored
        if (cST.Contains(" - "))
        {
            var s = cST.Split(new[] { " - " }, 2, StringSplitOptions.None);
            if (s.Length == 2 && NormalizeArtistKey(s[0]) == NormalizeArtistKey(storedArtist))
                cST = s[1].Trim();
        }

        var a = NormalizeForCompare(cST);
        var b = NormalizeForCompare(cET);
        
        if (a.Length == 0 || b.Length == 0) return true;
        if (a == b) return true;

        var (shorter, longer) = a.Length <= b.Length ? (a, b) : (b, a);
        if (!longer.Contains(shorter, StringComparison.Ordinal)) return false;

        var (sRaw, lRaw) = a.Length <= b.Length ? (cST, cET) : (cET, cST);
        var known = Tokens(sRaw).Concat(Tokens(storedArtist)).Concat(Tokens(cEA)).ToHashSet(StringComparer.Ordinal);
        
        foreach (var t in ExtractContextTokens(lRaw)) known.Add(t);

        return !Tokens(lRaw).Any(t => !known.Contains(t) && !DecorationTokens.Contains(t));
    }


    // PLACEHOLDER DETECTION


    /// <summary>True for an empty title, a known placeholder, or a title that is just a web address.</summary>
    public static bool IsPlaceholderTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title)) return true;
        if (PlaceholderTitles.Contains(title)) return true;
        if (title.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            title.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    /// <summary>True for an empty artist or "Unknown" / "Unknown Artist".</summary>
    public static bool IsPlaceholderArtist(string? artist)
    {
        if (string.IsNullOrWhiteSpace(artist)) return true;
        return artist.Equals("Unknown", StringComparison.OrdinalIgnoreCase)
            || artist.Equals("Unknown Artist", StringComparison.OrdinalIgnoreCase);
    }


    // HELPERS (private)


    private static string FlattenUnicodeFonts(string input) =>
        string.IsNullOrEmpty(input) ? input : input.Normalize(NormalizationForm.FormKC);

    private static string ApplyScrubbingPasses(string input)
    {
        input = BracketGarbageRegex().Replace(input, "");
        input = LooseGarbageRegex().Replace(input, "");
        input = LooseCjkTrailingRegex().Replace(input, "");
        input = WhitespaceRegex().Replace(input, " ");
        input = TrailingEmojiRegex().Replace(input, "");
        input = TrailingPunctuationRegex().Replace(input, "");
        input = TrailingFeatureRegex().Replace(input, "");
        return input.Trim();
    }

    private static IEnumerable<string> ExtractContextTokens(string raw)
    {
        var tokens = new List<string>();
        foreach (Match m in FeatureArtistRegex().Matches(raw))
            tokens.AddRange(Tokens(m.Groups[1].Value));
        foreach (Match m in BracketContentRegex().Matches(raw))
            tokens.AddRange(Tokens(m.Groups[1].Value));
        return tokens;
    }

    private static HashSet<string> Tokens(string s) =>
        Regex.Matches(s.Normalize(NormalizationForm.FormKC).ToLowerInvariant(), @"[\p{L}\p{M}\p{N}]+")
            .Select(m => m.Value)
            .Where(w => w.Length > 1)
            .ToHashSet();

    /// <summary>Search fold: lowercase, strips accents (é→e, ü→u, ё→е) but keeps Cyrillic й.</summary>
    public static string SearchKey(string? s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        var d = s.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(d.Length);
        char prev = '\0';
        foreach (var c in d)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                bool cyrillicBase = prev >= '\u0400' && prev <= '\u04FF';
                if (!cyrillicBase || c == '\u0308') continue;
            }
            sb.Append(c);
            prev = c;
        }
        return sb.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();
    }

    /// <summary>Like TrySplit, but uses the artist we already know (yt-dlp channel) to resolve
    /// "Song – Artist" vs "Artist – Song".</summary>
    public static (string Artist, string Title)? SplitWithKnownArtist(string rawTitle, string? knownArtist)
    {
        var split = TrySplit(rawTitle);
        if (split is null || IsPlaceholderArtist(knownArtist)) return split;

        var known = NormalizeForCompare(CleanArtist(knownArtist!));
        if (known.Length == 0) return split;

        var (artist, title) = split.Value;
        if (!SameArtist(artist, known) && SameArtist(title, known)) return (title, artist);   // "Song – Artist" -> swap!
        return split;
    }

    private static bool SameArtist(string candidate, string knownNormalized)
    {
        var n = NormalizeForCompare(candidate);
        if (n.Length == 0) return false;
        if (n == knownNormalized) return true;
        var (shorter, longer) = n.Length <= knownNormalized.Length ? (n, knownNormalized) : (knownNormalized, n);
        return shorter.Length >= 4 && longer.Contains(shorter, StringComparison.Ordinal);
    }

    /// <summary>
    /// Tails " - X" that end at least <paramref name="minTracks"/> different titles of ONE artist: an
    /// album name the uploader appended to every song ("Haggstrom - Minecraft Volume Alpha").
    /// </summary>
    public static HashSet<string> SharedAlbumSuffixes(IEnumerable<string> titles, int minTracks = 3) =>
        titles.Select(SplitLastSegment).Where(s => s is not null).Select(s => s!.Value)
            .Where(s => !VersionTagRegex().IsMatch(s.Tail))   // " - Radio Edit" on 3 songs is not an album
            .GroupBy(s => s.Tail, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Select(s => s.Head).Distinct(StringComparer.OrdinalIgnoreCase).Count() >= minTracks)
            .Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Takes a known album name off the end of a title; null when the title does not end with one.</summary>
    public static (string Title, string Album)? StripAlbumSuffix(string title, HashSet<string> albums) =>
        SplitLastSegment(title) is { } s && albums.Contains(s.Tail) ? (s.Head, s.Tail) : null;

    private static (string Head, string Tail)? SplitLastSegment(string title)
    {
        var idx = title.LastIndexOf(" - ", StringComparison.Ordinal);
        if (idx <= 0) return null;
        var head = title[..idx].Trim();
        var tail = title[(idx + 3)..].Trim();
        return head.Length > 0 && tail.Length > 0 ? (head, tail) : null;
    }

    /// <summary>
    /// Clean-up for a track whose artist is already decided (file tags, the downloader, the user).
    /// It may drop a repeated artist ("C418 - Haggstrom" by C418 -> "Haggstrom") or undo a swap,
    /// but never re-splits the title: "Haggstrom - Minecraft Volume Alpha" by C418 is already right,
    /// and splitting it again turned the song name into the artist.
    /// </summary>
    public static (string Artist, string Title) TidyWithKnownArtist(string title, string? artist)
    {
        if (IsPlaceholderArtist(artist)) return ResolveArtistTitle(title, artist);

        var cleanArtist = CleanArtist(artist!);
        var cleanTitle = CleanTitle(title);
        if (string.IsNullOrWhiteSpace(cleanTitle)) cleanTitle = title.Trim();

        var known = NormalizeForCompare(cleanArtist);
        if (known.Length > 0 && TrySplit(cleanTitle) is { } split)
        {
            if (SameArtist(split.Artist, known)) return (WithTitleGuest(cleanArtist, cleanTitle), split.Title);
            if (SameArtist(split.Title, known)) return (WithTitleGuest(cleanArtist, cleanTitle), split.Artist);
        }
        return (cleanArtist, cleanTitle);
    }

    /// <summary>Normalised comparison keys for the given artists, skipping placeholders.</summary>
    public static HashSet<string> ArtistKeys(IEnumerable<string?> artists) =>
        artists.Where(a => !IsPlaceholderArtist(a)).Select(a => NormalizeForCompare(CleanArtist(a!))).ToHashSet();

    /// <summary>Central fallback: tries to split, otherwise uses the known artist and cleans the title.
    /// <paramref name="libraryArtists"/> (from <see cref="ArtistKeys"/>) catches "Song - Artist" lyrics uploads.</summary>
    public static (string Artist, string Title) ResolveArtistTitle(string rawTitle, string? knownArtist,
        IReadOnlySet<string>? libraryArtists = null)
    {
        if (SplitWithKnownArtist(rawTitle, knownArtist) is { } s)
        {
            // shortcut: swapped only for lyrics uploads whose right side is an artist already in the library and
            // whose left side is not. The first song of a new artist keeps the order; yt-dlp offers nothing better.
            var reversed = libraryArtists != null && rawTitle.Contains("lyric", StringComparison.OrdinalIgnoreCase)
                && libraryArtists.Contains(NormalizeForCompare(s.Title)) && !libraryArtists.Contains(NormalizeForCompare(s.Artist));
            var (artistName, songName) = reversed ? (s.Title, s.Artist) : s;
            return (NormalizeCollab(StripNativeAlias(WithTitleGuest(artistName, rawTitle)), libraryArtists), songName);
        }
        var artist = IsPlaceholderArtist(knownArtist) ? "Unknown" : NormalizeCollab(CleanArtist(knownArtist!), libraryArtists);
        var t = CleanTitle(rawTitle);
        return (artist, string.IsNullOrWhiteSpace(t) ? rawTitle.Trim() : t);
    }

    /// <summary>TrySplit drops "ft. Guest" from the title; the guest is a second artist, so it moves to the artist field.</summary>
    public static string WithTitleGuest(string artist, string rawTitle)
    {
        foreach (Match m in TitleGuestRegex().Matches(CleanTitle(rawTitle)))
        {
            var guest = m.Groups[1].Value.Trim();
            var key = NormalizeForCompare(guest);
            if (key.Length > 0 && !NormalizeForCompare(artist).Contains(key, StringComparison.Ordinal)) artist = $"{artist}, {guest}";
        }
        return artist;
    }

    /// <summary>True when the text contains a separator character some uploaders use (~, ∞, ·, •, ⧸ or ///).</summary>
    public static bool HasExoticSeparator(string s) =>
        s.Contains('~') || s.Contains('∞') || s.Contains('·') || s.Contains('•') || s.Contains('⧸') || s.Contains("///");
}