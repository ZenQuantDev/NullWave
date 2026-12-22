using System.Collections.Generic;
using System.Text.Json;
using NullWave.Plugins.Contracts;
using NullWave.Plugins.LastFm;
using NullWave.Plugins.Ollama;
using Xunit;

namespace NullWave.Tests;

public class BundledPluginParsingTests
{
    [Fact]
    public void LastFm_signature_skips_format_and_appends_the_secret()
    {
        var withFormat = new SortedDictionary<string, string> { ["method"] = "auth.getToken", ["api_key"] = "k", ["format"] = "json" };
        var without = new SortedDictionary<string, string> { ["method"] = "auth.getToken", ["api_key"] = "k" };

        // md5("api_keykmethodauth.getTokens")
        Assert.Equal("fcb68e4c03131d77e8851e889687a441", LastFmPlugin.Sign(without, "s"));
        Assert.Equal(LastFmPlugin.Sign(without, "s"), LastFmPlugin.Sign(withFormat, "s"));
        Assert.NotEqual(LastFmPlugin.Sign(without, "s"), LastFmPlugin.Sign(without, "other"));
    }

    [Fact]
    public void LastFm_track_info_reads_tags_art_and_numbers_and_strips_read_more()
    {
        using var doc = JsonDocument.Parse("""
        {"track":{"name":"Song","artist":{"name":"Band"},"listeners":"1200","playcount":"5000",
          "toptags":{"tag":[{"name":"rock"},{"name":"indie"}]},
          "album":{"image":[{"size":"small","#text":"s.jpg"},{"size":"extralarge","#text":"xl.jpg"}]},
          "wiki":{"summary":"Nice song. <a href=\"https://last.fm\">Read more on Last.fm</a>"}}}
        """);

        var info = LastFmPlugin.ParseTrackInfo(doc.RootElement, "x", "y")!;

        Assert.Equal("Song", info.Title);
        Assert.Equal("Band", info.Artist);
        Assert.Equal(new[] { "rock", "indie" }, info.Tags);
        Assert.Equal("xl.jpg", info.AlbumArtUrl);
        Assert.Equal("Nice song.", info.Summary);
        Assert.Equal(1200, info.Listeners);
        Assert.Equal(5000, info.PlayCount);
    }

    [Fact]
    public void LastFm_search_without_results_is_null()
    {
        using var doc = JsonDocument.Parse("""{"results":{"trackmatches":{"track":[]}}}""");
        Assert.Null(LastFmPlugin.ParseSearch(doc.RootElement));
    }

    [Fact]
    public void LastFm_artist_info_reads_bio_image_and_similar()
    {
        using var doc = JsonDocument.Parse("""
        {"artist":{"name":"Band","stats":{"listeners":"42"},
          "image":[{"size":"mega","#text":"m.jpg"}],
          "similar":{"artist":[{"name":"Other"}]},
          "bio":{"summary":"Bio text <a href=\"x\">Read more</a>"}}}
        """);

        var info = LastFmPlugin.ParseArtistInfo(doc.RootElement, "Band")!;

        Assert.Equal("Bio text", info.Bio);
        Assert.Equal("m.jpg", info.ImageUrl);
        Assert.Equal(42, info.Listeners);
        Assert.Equal(new[] { "Other" }, info.SimilarArtists);
    }

    [Fact]
    public void Ollama_body_carries_the_request_options_and_json_format()
    {
        var body = OllamaPlugin.BuildBody(new ModelRequest("m", "p") { MaxTokens = 256, ContextSize = 8192, Temperature = 0.2 });
        var options = (Dictionary<string, object>)body["options"];

        Assert.Equal("json", body["format"]);
        Assert.Equal(false, body["stream"]);
        Assert.Equal(false, body["think"]);
        Assert.Equal(256, options["num_predict"]);
        Assert.Equal(8192, options["num_ctx"]);
        Assert.Equal(0.2, options["temperature"]);
        Assert.False(OllamaPlugin.BuildBody(new ModelRequest("m", "p") { Json = false }).ContainsKey("format"));
    }

    [Fact]
    public void Ollama_model_list_reads_names()
    {
        using var doc = JsonDocument.Parse("""{"models":[{"name":"qwen2.5:3b"},{"name":""}]}""");
        Assert.Equal(new[] { "qwen2.5:3b" }, OllamaPlugin.ParseModels(doc.RootElement));
    }
}
