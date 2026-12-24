using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using Serilog;

namespace NullWave.Services.SmartSorting;

public partial class LocalAIService
{
    /// <summary>How long a ranking may take, waiting for its turn included, before keyword ranking is used instead.</summary>
    internal static TimeSpan RankTimeout { get; set; } = TimeSpan.FromSeconds(90);

    /// <summary>Asks the local AI to pick tracks that fit a mood, weather and temperature. If the AI is unreachable, busy or too slow, a keyword-based ranking is used instead.</summary>
    public async Task<string[]> RankTracksForMoodAsync(string mood, string weather, double temperature, Track[] candidateTracks, int maxResults = 20, CancellationToken ct = default)
    {
        if (candidateTracks == null || candidateTracks.Length == 0) return Array.Empty<string>();
        if (!_isReachable) return GetLocalFallbackRanking(mood, weather, candidateTracks, maxResults);

        // A hung Ollama must not freeze mood playlists or AI search, nor hold the one AI slot forever.
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(RankTimeout);
        try
        {
            if (!await _aiEngineLock.WaitAsync(RankTimeout, ct))
            {
                Log.Warning("[LocalAI] AI is busy; using keyword ranking");
                return GetLocalFallbackRanking(mood, weather, candidateTracks, maxResults);
            }
        }
        catch (OperationCanceledException) { return GetLocalFallbackRanking(mood, weather, candidateTracks, maxResults); }
        ct = deadline.Token;
        try
        {
            var activeModel = await ResolveActiveModelAsync();
            var map = candidateTracks.Select((t, i) => new { i, Id = t.Id.ToString() }).ToDictionary(x => x.i, x => x.Id);
            var fullPrompt = BuildIndexedMoodPrompt(mood, weather, temperature, candidateTracks, maxResults);

            var request = new ModelRequest(activeModel, fullPrompt)
            {
                Temperature = 0.2, TopP = 0.9, MaxTokens = 256,
                // FIX (C5): Cap num_ctx at 8192
                ContextSize = Math.Min(8192, Math.Max(4096, 2048 + (120 * candidateTracks.Length)))
            };

            try
            {
                var text = await GenerateAsync(request, ct);
                if (text == null) return GetLocalFallbackRanking(mood, weather, candidateTracks, maxResults);
                if (ParseTrackIndicesFromResponse(text) is not { } picked)
                {
                    Log.Warning("[LocalAI] The ranking could not be read; using keyword ranking");
                    return GetLocalFallbackRanking(mood, weather, candidateTracks, maxResults);
                }
                return picked.Where(map.ContainsKey).Select(i => map[i]).Take(maxResults).ToArray();
            }
            catch (OperationCanceledException) when (deadline.IsCancellationRequested)
            {
                Log.Warning("[LocalAI] Ranking took longer than {Timeout}; using keyword ranking", RankTimeout);
                return GetLocalFallbackRanking(mood, weather, candidateTracks, maxResults);
            }
            catch { return GetLocalFallbackRanking(mood, weather, candidateTracks, maxResults); }
        }
        finally { _aiEngineLock.Release(); }
    }

    /// <summary>Turns a free request ("rainy evening drive") into genre and mood tags to look for; empty when the AI cannot answer.</summary>
    public async Task<string[]> SuggestTagsForRequestAsync(string request, CancellationToken ct = default)
    {
        if (!_isReachable) return Array.Empty<string>();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(RankTimeout);
        try { await _aiEngineLock.WaitAsync(deadline.Token); }
        catch (OperationCanceledException) { return Array.Empty<string>(); }
        try
        {
            var prompt = $$"""
            You are a music search engine.
            Listener's request: "{{CleanForPrompt(request)}}"
            Which genre and mood tags would songs for this request have on Last.fm?

            Respond ONLY with a valid JSON object of the form { "tags": [<tag>, <tag>, ...] }
            Rules: 4-8 tags, lowercase English, common short tags, best fit first, no markdown, no extra keys.
            """;
            var answer = await GenerateAsync(new ModelRequest(await ResolveActiveModelAsync(), prompt) { Temperature = 0.2, MaxTokens = 256, ContextSize = 4096 }, deadline.Token);
            if (string.IsNullOrWhiteSpace(answer)) return Array.Empty<string>();
            using var doc = JsonDocument.Parse(CleanMarkdown(answer));
            return ExtractTagArray(doc.RootElement);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[LocalAI] No tags for the request; searching by its words only");
            return Array.Empty<string>();
        }
        finally { _aiEngineLock.Release(); }
    }

    // They say nothing about a song, but "the" is inside "The Weeknd" and "other".
    private static readonly HashSet<string> FillerWords = new()
    {
        "the", "and", "for", "with", "from", "some", "that", "this", "song", "songs", "music", "track", "tracks", "playlist",
        "и", "в", "на", "с", "для", "под", "или", "что", "песни", "песня", "музыка", "музыку", "треки", "плейлист"
    };

    /// <summary>The words of a request worth looking for: no filler words, and short ones only in scripts where they carry meaning.</summary>
    internal static string[] SearchWords(string text) =>
        text.ToLowerInvariant().Split(new[] { ' ', ',', ';', '-', '_', '/' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(w => (w.Length > 2 || w.Any(c => c > '\u02FF')) && !FillerWords.Contains(w)).Distinct().ToArray();

    /// <summary>Asks the local AI for tags for one track; empty when the AI is unreachable.</summary>
    public async Task<string[]> GenerateTagsForTrackAsync(string title, string artist, string filePath, CancellationToken ct = default)
    {
        if (!_isReachable) return Array.Empty<string>();
        await _aiEngineLock.WaitAsync(ct);
        try
        {
            var activeModel = await ResolveActiveModelAsync();
            // FIX (C10): Removed File Path from the prompt
            var prompt = $$"""
            You are a deterministic music categorization engine.
            [TRACK METADATA]
            Artist: {{CleanForPrompt(artist)}}
            Title: {{CleanForPrompt(title)}}

            Respond ONLY with a valid JSON object matching this EXACT schema:
            { "tags": ["tag one", "tag two", "tag three"] }
            Rules: 3-8 tags, lowercase genre/mood words, no markdown, no extra keys.
            """;

            var answer = await GenerateAsync(new ModelRequest(activeModel, prompt) { MaxTokens = 2048, ContextSize = 4096 }, ct);
            var text = CleanMarkdown(answer ?? "");
            if (string.IsNullOrEmpty(text)) return Array.Empty<string>();

            using var jsonDoc = JsonDocument.Parse(text);
            return ExtractTagArray(jsonDoc.RootElement);
        }
        catch { return Array.Empty<string>(); }
        finally { _aiEngineLock.Release(); }
    }

    /// <summary>Asks the local model to tag many tracks in one request; returns empty tag lists when the AI isn't reachable or the answer can't be read.</summary>
    public async Task<List<string[]>> GenerateTagsBulkAsync(List<(int Index, string Title, string Artist, string FilePath)> tracks, CancellationToken ct = default)
    {
        if (!_isReachable) return Enumerable.Repeat(Array.Empty<string>(), tracks.Count).ToList();
        await _aiEngineLock.WaitAsync(ct);
        try
        {
            var activeModel = await ResolveActiveModelAsync();
            var sb = new StringBuilder();
            foreach (var t in tracks) sb.AppendLine($"{t.Index}. {CleanForPrompt(t.Title)} - {CleanForPrompt(t.Artist)}");
            // Every track number and no example tags: qwen2.5:7b copied a two-entry example and answered only two tracks.
            var shape = string.Join(", ", tracks.Select(t => $"\"{t.Index}\": [<tag>, ...]"));
            
            var prompt = $$"""
            You are a deterministic music categorization engine.
            Analyze these tracks:
            {{sb}}
            Respond ONLY with a valid JSON object matching this EXACT schema:
            { {{shape}} }
            Rules: the key is the track number, one entry for each of the {{tracks.Count}} tracks, 3-8 tags per track, lowercase genre/mood words, no markdown, no extra keys.
            """;

            var answer = await GenerateAsync(new ModelRequest(activeModel, prompt)
            {
                MaxTokens = 4096, ContextSize = Math.Max(4096, 2048 + (160 * tracks.Count))
            }, ct);
            if (answer == null) return Enumerable.Repeat(Array.Empty<string>(), tracks.Count).ToList();

            var map = ParseBulkTags(answer);
            return tracks.Select(t => map.TryGetValue(t.Index, out var tags) ? tags : Array.Empty<string>()).ToList();
        }
        catch { return Enumerable.Repeat(Array.Empty<string>(), tracks.Count).ToList(); }
        finally { _aiEngineLock.Release(); }
    }

    // Tracks are keys, not a list of objects: small models merged those objects into one, which lost every track but the last.
    /// <summary>Reads the bulk answer: track number to tags. Entries without tags are skipped.</summary>
    internal static Dictionary<int, string[]> ParseBulkTags(string answer)
    {
        using var doc = JsonDocument.Parse(CleanMarkdown(answer));
        var map = new Dictionary<int, string[]>();
        foreach (var entry in doc.RootElement.EnumerateObject())
            if (int.TryParse(entry.Name, out var id) && entry.Value.ValueKind is JsonValueKind.Array or JsonValueKind.String)
                map[id] = CleanTags(TagsIn(entry.Value));
        return map;
    }

    private static string CleanMarkdown(string s)
    {
        s = s.Trim();
        if (s.StartsWith("```json")) s = s[7..]; else if (s.StartsWith("```")) s = s[3..];
        if (s.EndsWith("```")) s = s[..^3];
        return s.Trim();
    }

    internal const int MaxTags = 8;

    /// <summary>Collects tags from a JSON reply, accepting several field names (tags, genre, mood, style...).</summary>
    internal static string[] ExtractTagArray(JsonElement root)
    {
        var result = new List<string>();
        foreach (var key in new[] { "tags", "genre", "genres", "mood", "moods", "style", "styles" })
        {
            if (!root.TryGetProperty(key, out var el)) continue;
            result.AddRange(TagsIn(el));
        }
        return CleanTags(result);
    }

    // A list of tags, or one text with commas: very small models (gemma-3-1b) answer that way.
    private static IEnumerable<string> TagsIn(JsonElement el) => el.ValueKind switch
    {
        JsonValueKind.Array => el.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!),
        JsonValueKind.String => el.GetString()!.Split(','),
        _ => []
    };

    // The prompt asks for 3-8 tags; models often return more, which would flood track tags.
    private static string[] CleanTags(IEnumerable<string> tags) =>
        tags.Select(t => t.Trim()).Where(t => t.Length > 1).Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxTags).ToArray();

    private string[] GetLocalFallbackRanking(string mood, string weather, Track[] candidates, int max)
    {
        var tokens = SearchWords(mood + " " + weather);
        return candidates.Select(t => {
            int score = 0;
            foreach (var tag in t.Tags) if (tokens.Any(tok => tag.ToLowerInvariant().Contains(tok))) score += 3;
            foreach (var tok in tokens) { if (t.Title.ToLowerInvariant().Contains(tok)) score++; if (t.Artist.ToLowerInvariant().Contains(tok)) score++; }
            return new { t.Id, score };
        }).Where(x => x.score > 0).OrderByDescending(x => x.score).Select(x => x.Id.ToString()).Take(max).ToArray(); // only real matches: the list may hold songs the AI was meant to judge
    }

    private static string CleanForPrompt(string? s) => string.IsNullOrEmpty(s) ? "" : s.Replace("\"", "'").Replace("{", "[").Replace("}", "]");

    // The answer format uses placeholders, never example numbers: small models (gemma3:4b) copy a
    // literal example such as [3, 0, 7] instead of ranking, which made every AI playlist the same.
    /// <summary>Builds the mood prompt: tracks are numbered so the model answers with indices, not titles.</summary>
    internal static string BuildIndexedMoodPrompt(string mood, string weather, double temp, Track[] tracks, int max)
    {
        var sb = new StringBuilder(tracks.Length * 120);
        for (int i = 0; i < tracks.Length; i++) sb.AppendLine($"[{i}] Title: \"{CleanForPrompt(tracks[i].Title)}\", Artist: \"{CleanForPrompt(tracks[i].Artist)}\", Tags: [{string.Join(", ", tracks[i].Tags.Take(3))}]");
        return $$"""
        You are a deterministic music recommendation engine. 
        Task: Select track indices from the list below that best fit the context.
        Tracks available:
        {{sb}}
        [DYNAMIC CONTEXT]
        Weather: {{CleanForPrompt(weather)}}
        Temperature: {{temp}}°C
        Target Moods: {{CleanForPrompt(mood)}}
        Max Results Requested: {{max}}

        Respond ONLY with a valid JSON object of the form { "indices": [<index>, <index>, ...] }
        Rules: use the bracketed numbers of the tracks above, best fit first, exactly {{max}} entries (fewer only if fewer tracks fit). No markdown, no explanations.
        """;
    }

    // FIX (C5): Tolerant parser that accepts strings, floats, and skips bad data
    /// <summary>The picked numbers, or null when the answer cannot be read.</summary>
    internal static int[]? ParseTrackIndicesFromResponse(string response)
    {
        var clean = CleanMarkdown(response);
        if (string.IsNullOrEmpty(clean)) return null;
        try
        {
            using var doc = JsonDocument.Parse(clean);
            JsonElement arr;
            if (doc.RootElement.ValueKind == JsonValueKind.Array) arr = doc.RootElement;
            else if (doc.RootElement.TryGetProperty("indices", out var p) && p.ValueKind == JsonValueKind.Array) arr = p;
            else return null;

            return arr.EnumerateArray().Select(e => {
                if (e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out var n)) return (int?)n;
                if (e.ValueKind == JsonValueKind.String && int.TryParse(e.GetString(), out var s)) return (int?)s;
                return (int?)null;
            }).Where(n => n.HasValue).Select(n => n!.Value).Distinct().ToArray();
        }
        catch { return null; }
    }
}