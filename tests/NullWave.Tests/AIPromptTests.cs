using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using NullWave.Models;
using NullWave.Services.SmartSorting;
using Xunit;

namespace NullWave.Tests;

public class AIPromptTests
{
    [Fact]
    public void Ranking_prompt_gives_the_model_no_example_numbers_to_copy()
    {
        // gemma3:4b answered with the literal example [3, 0, 7] for every request.
        var tracks = Enumerable.Range(0, 10).Select(i => new Track { Title = $"Song {i}", Artist = "A" }).ToArray();

        var prompt = LocalAIService.BuildIndexedMoodPrompt("calm", "rain", 12, tracks, 5);
        var answerFormat = prompt[prompt.IndexOf("Respond ONLY", System.StringComparison.Ordinal)..];

        Assert.Contains("<index>", answerFormat);
        Assert.DoesNotMatch(new Regex(@"\[\s*\d"), answerFormat);
        Assert.Contains("exactly 5 entries", answerFormat);
    }

    [Fact]
    public void AI_tags_are_capped_at_eight()
    {
        using var doc = JsonDocument.Parse("""{ "tags": ["a1","a2","a3","a4","a5","a6","a7","a8","a9","a10"] }""");
        Assert.Equal(LocalAIService.MaxTags, LocalAIService.ExtractTagArray(doc.RootElement).Length);
    }

    [Fact]
    public void A_tag_that_is_not_text_does_not_lose_the_others()
    {
        using var doc = JsonDocument.Parse("""{ "tags": ["metal", 80, null, "live"] }""");
        Assert.Equal(new[] { "metal", "live" }, LocalAIService.ExtractTagArray(doc.RootElement));
    }

    [Fact]
    public void Bulk_tags_are_read_by_track_number_and_bad_entries_are_skipped()
    {
        var map = LocalAIService.ParseBulkTags("""{ "1": ["metal", 5, "Metal"], "2": "jazz, cool", "3": 7, "note": ["x1"], "12": ["ambient"] }""");
        Assert.Equal(new[] { 1, 2, 12 }, map.Keys.Order());
        Assert.Equal(new[] { "metal" }, map[1]);
        Assert.Equal(new[] { "jazz", "cool" }, map[2]);
    }
}
