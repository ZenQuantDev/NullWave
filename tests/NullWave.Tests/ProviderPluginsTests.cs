using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Plugins.AccuWeather;
using NullWave.Plugins.Contracts;
using NullWave.Plugins.LastFm;
using NullWave.Plugins.ListenBrainz;
using NullWave.Plugins.MetNorway;
using NullWave.Plugins.MusicBrainz;
using NullWave.Plugins.OpenMeteo;
using NullWave.Plugins.Shared;
using NullWave.Plugins.WeatherApi;
using NullWave.Services;
using NullWave.Services.Plugins;
using NullWave.Services.Security;
using Xunit;

namespace NullWave.Tests;

// Step 3b providers: response parsing against documented (or live-checked) shapes, and the shared code paths.
public class ProviderPluginsTests
{
    private static JsonElement Json(string text) => JsonDocument.Parse(text).RootElement;

    // --- Local AI (OpenAICompatPlugin, shared by LM Studio, llama.cpp, Jan, KoboldCpp) ---

    [Theory]
    [InlineData(null, "http://127.0.0.1:1234")]
    [InlineData("localhost:1234", "http://127.0.0.1:1234")]
    [InlineData("http://localhost:1234/v1", "http://127.0.0.1:1234")]
    [InlineData("192.168.1.5", "http://192.168.1.5:1234")]
    [InlineData("192.168.1.5:9000/", "http://192.168.1.5:9000")]
    [InlineData("https://ai.example.com/v1/", "https://ai.example.com:443")]
    [InlineData("file:///etc/passwd", "http://127.0.0.1:1234")]
    public void Ai_server_address_is_normalized(string? input, string expected) =>
        Assert.Equal(expected, OpenAICompatPlugin.NormalizeAddress(input, 1234));

    [Fact]
    public void Ai_request_asks_for_json_the_way_each_server_understands()
    {
        var request = new ModelRequest("m", "p") { MaxTokens = 99 };

        var schema = JsonSerializer.Serialize(OpenAICompatPlugin.BuildBody(request, JsonMode.JsonSchema));
        Assert.Contains("\"type\":\"json_schema\"", schema);
        Assert.Contains("\"max_tokens\":99", schema);
        Assert.Contains("\"reasoning_effort\":\"none\"", schema);
        Assert.Contains("\"chat_template_kwargs\":{\"enable_thinking\":false}", schema);
        Assert.Contains("\"messages\":[{\"role\":\"user\",\"content\":\"p\"}]", schema);

        Assert.Contains("\"type\":\"json_object\"", JsonSerializer.Serialize(OpenAICompatPlugin.BuildBody(request, JsonMode.JsonObject)));
        Assert.False(OpenAICompatPlugin.BuildBody(request, JsonMode.None).ContainsKey("response_format"));
    }

    [Fact]
    public void Ai_models_and_answer_are_read_from_the_openai_shapes()
    {
        Assert.Equal(new[] { "qwen2.5-7b", "llama-3.2-3b" },
            OpenAICompatPlugin.ParseModels(Json("""{"object":"list","data":[{"id":"text-embedding-nomic-embed-text-v1.5"},{"id":"qwen2.5-7b"},{"id":"llama-3.2-3b"}]}""")));
        Assert.Empty(OpenAICompatPlugin.ParseModels(Json("""{"error":"x"}""")));

        Assert.Equal("{\"indices\":[1]}",
            OpenAICompatPlugin.ParseAnswer(Json("""{"choices":[{"message":{"role":"assistant","content":"{\"indices\":[1]}"}}]}""")));
        Assert.Null(OpenAICompatPlugin.ParseAnswer(Json("""{"choices":[{"message":{"content":[{"type":"text"}]}}]}""")));
    }

    [Theory]
    [InlineData("""{"weather":[{"main":"Rain"}],"main":{}}""")]
    [InlineData("""{"weather":{"main":"Rain"},"main":{"temp":3}}""")]
    [InlineData("""{"weather":[],"main":{"temp":3}}""")]
    public void OpenWeather_ignores_a_reply_with_missing_or_odd_fields(string json) =>
        Assert.Null(NullWave.Plugins.OpenWeather.OpenWeatherPlugin.Parse(JsonDocument.Parse(json)));


    // --- Weather ---

    [Fact]
    public void Open_meteo_live_shape_parses()
    {
        var report = OpenMeteoPlugin.Parse(Json("""
            {"current_units":{"temperature_2m":"°C","weather_code":"wmo code"},
             "current":{"time":"2026-12-06T08:45","interval":900,"temperature_2m":0.3,"weather_code":61}}
            """))!;
        Assert.Equal("Rain", report.Condition);
        Assert.Equal(0.3, report.TemperatureC);
        Assert.Null(OpenMeteoPlugin.Parse(Json("""{"error":true,"reason":"bad"}""")));
    }

    [Fact]
    public void Met_norway_live_shape_parses_and_drops_the_day_suffix()
    {
        var report = MetNorwayPlugin.Parse(Json("""
            {"properties":{"timeseries":[{"time":"2026-12-06T08:00:00Z","data":{
              "instant":{"details":{"air_temperature":0.2}},
              "next_1_hours":{"summary":{"symbol_code":"clearsky_day"}},
              "next_6_hours":{"summary":{"symbol_code":"cloudy"}}}}]}}
            """))!;
        Assert.Equal("Clear", report.Condition);
        Assert.Equal(0.2, report.TemperatureC);
        Assert.Equal("clearsky", report.Description);
    }

    [Theory]
    [InlineData("heavyrainandthunder", "Thunderstorm")]
    [InlineData("lightsleetshowers", "Snow")]
    [InlineData("lightrainshowers", "Drizzle")]
    [InlineData("heavyrain", "Rain")]
    [InlineData("fog", "Fog")]
    [InlineData("partlycloudy", "Clouds")]
    [InlineData("fair", "Clear")]
    public void Met_norway_symbols_map_to_mood_conditions(string symbol, string condition) =>
        Assert.Equal(condition, MetNorwayPlugin.Condition(symbol));

    [Fact]
    public void Accuweather_current_conditions_parse()
    {
        var report = AccuWeatherPlugin.Parse(Json("""
            [{"WeatherText":"Thunderstorms","WeatherIcon":15,"Temperature":{"Metric":{"Value":21.5,"Unit":"C"},"Imperial":{"Value":71.0}}}]
            """))!;
        Assert.Equal("Thunderstorm", report.Condition);
        Assert.Equal(21.5, report.TemperatureC);
        Assert.Equal("Thunderstorms", report.Description);
        Assert.Null(AccuWeatherPlugin.Parse(Json("""{"Code":"Unauthorized"}""")));
    }

    [Theory]
    [InlineData(1, "Clear")]
    [InlineData(7, "Clouds")]
    [InlineData(11, "Fog")]
    [InlineData(18, "Rain")]
    [InlineData(22, "Snow")]
    [InlineData(37, "Haze")]
    [InlineData(42, "Thunderstorm")]
    public void Accuweather_icons_map_to_mood_conditions(int icon, string condition) =>
        Assert.Equal(condition, AccuWeatherPlugin.Condition(icon));

    [Fact]
    public void Weatherapi_current_parses()
    {
        var report = WeatherApiPlugin.Parse(Json("""
            {"location":{"name":"Oslo"},"current":{"temp_c":-3.0,"condition":{"text":"Light snow ","code":1213}}}
            """))!;
        Assert.Equal("Snow", report.Condition);
        Assert.Equal(-3.0, report.TemperatureC);
        Assert.Equal("Light snow", report.Description);
    }

    [Theory]
    [InlineData(1000, "Clear")]
    [InlineData(1003, "Clouds")]
    [InlineData(1030, "Mist")]
    [InlineData(1147, "Fog")]
    [InlineData(1153, "Drizzle")]
    [InlineData(1195, "Rain")]
    [InlineData(1276, "Thunderstorm")]
    [InlineData(1258, "Snow")]
    public void Weatherapi_codes_map_to_mood_conditions(int code, string condition) =>
        Assert.Equal(condition, WeatherApiPlugin.Condition(code));

    // --- Music data ---

    [Fact]
    public void Listenbrainz_token_check_and_listen_payload()
    {
        Assert.Equal("alice", ListenBrainzPlugin.ParseValidation(Json("""{"code":200,"message":"Token valid.","valid":true,"user_name":"alice"}""")));
        Assert.Null(ListenBrainzPlugin.ParseValidation(Json("""{"code":200,"message":"Token invalid.","valid":false}""")));

        var listen = JsonSerializer.Serialize(ListenBrainzPlugin.BuildListen(
            new TrackInfo("Song", "Band", "Album", TimeSpan.FromSeconds(200)), new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
        Assert.Contains("\"listen_type\":\"single\"", listen);
        Assert.Contains("\"listened_at\":1767225600", listen);
        Assert.Contains("\"artist_name\":\"Band\"", listen);
        Assert.Contains("\"release_name\":\"Album\"", listen);
        Assert.Contains("\"duration_ms\":200000", listen);
    }

    [Fact]
    public void Musicbrainz_recording_reads_credit_tags_by_count_and_cover()
    {
        var details = MusicBrainzPlugin.ParseRecording(Json("""
            {"recordings":[{"id":"r1","title":"Creep","artist-credit":[{"name":"Radiohead","joinphrase":" feat. "},{"name":"Guest"}],
              "releases":[{"id":"rel-1"}],"tags":[{"count":1,"name":"grunge"},{"count":5,"name":"alternative rock"}]}]}
            """), "Creep")!;
        Assert.Equal("Creep", details.Title);
        Assert.Equal("Radiohead feat. Guest", details.Artist);
        Assert.Equal(new[] { "alternative rock", "grunge" }, details.Tags);
        Assert.Equal("https://coverartarchive.org/release/rel-1/front-500", details.AlbumArtUrl);
        Assert.Null(MusicBrainzPlugin.ParseRecording(Json("""{"recordings":[]}"""), "Creep"));

        Assert.Equal("English rock band",
            MusicBrainzPlugin.ParseArtist(Json("""{"artists":[{"name":"Radiohead","disambiguation":"English rock band"}]}"""))!.Bio);
        Assert.Equal("\"a \\\"b\\\" \\\\c\"", MusicBrainzPlugin.Phrase(" a \"b\" \\c "));
    }

    [Fact]
    public void MusicBrainz_artists_with_one_name_can_be_told_apart()
    {
        var artists = MusicBrainzPlugin.ParseArtists(Json("""
            {"artists":[{"id":"a1","name":"Nova","disambiguation":"Danish duo","area":{"name":"Denmark"}},{"id":"a2","name":"Nova","area":{"name":"Japan"}},{"id":"a3","name":"Nova"},{"name":"No id"},{"id":"a4","name":" "}]}
            """));
        Assert.Equal([("a1", "Danish duo"), ("a2", "Japan"), ("a3", null)], artists.Select(a => (a.Id, a.About)));
        Assert.Empty(MusicBrainzPlugin.ParseArtists(Json("{}")));
    }

    [Fact]
    public void MusicBrainz_releases_leave_out_old_music_and_half_dates()
    {
        var releases = MusicBrainzPlugin.ParseReleases(Json("""
            {"release-groups":[
              {"id":"g1","title":"Album","primary-type":"Album","first-release-date":"2027-02-20"},
              {"id":"g2","title":"Song","primary-type":"Single","first-release-date":"2027-02-21"},
              {"id":"g3","title":"Film song","primary-type":"EP","secondary-types":["Soundtrack"],"first-release-date":"2027-02-22"},
              {"id":"g4","title":"Concert","primary-type":"Album","secondary-types":["Live"],"first-release-date":"2027-02-22"},
              {"id":"g5","title":"Hits","primary-type":"Album","secondary-types":["Soundtrack","Compilation"],"first-release-date":"2027-02-22"},
              {"id":"g6","title":"Some day","primary-type":"Album","first-release-date":"2027"},
              {"id":"g7","title":"Never","primary-type":"Album","first-release-date":""},
              {"id":"g8","title":"Radio show","primary-type":"Broadcast","first-release-date":"2027-02-22"},
              {"id":"g9","title":"No kind","first-release-date":"2027-02-22"},
              {"title":"No id","primary-type":"Album","first-release-date":"2027-02-22"}]}
            """));
        Assert.Equal([("g1", "album"), ("g2", "single"), ("g3", "ep"), ("g9", "album")], releases.Select(r => (r.Id, r.Kind)));
        Assert.Equal(new DateOnly(2027, 2, 20), releases[0].Date);
        Assert.Equal("https://coverartarchive.org/release-group/g1/front-250", releases[0].CoverUrl);
        Assert.Empty(MusicBrainzPlugin.ParseReleases(Json("{}")));
    }

    [Fact]
    public void MusicBrainz_is_asked_for_releases_only_with_one_of_its_ids()
    {
        var url = MusicBrainzPlugin.ReleasesUrl("20244d07-534f-4eff-b4d4-930878889970", new(2027, 1, 5), new(2027, 3, 1))!;
        Assert.Equal("arid:20244d07-534f-4eff-b4d4-930878889970 AND firstreleasedate:[2027-01-05 TO 2027-03-01]", Uri.UnescapeDataString(url.Split("query=")[1].Split('&')[0]));
        Assert.Null(MusicBrainzPlugin.ReleasesUrl("399", new(2027, 1, 5), new(2027, 3, 1)));
        Assert.Null(MusicBrainzPlugin.ReleasesUrl("x OR artist:*", new(2027, 1, 5), new(2027, 3, 1)));
    }

    // Shaped like the real answer for a famous song: concerts first, the album version far down.
    private const string ManyRecordings = """
        {"recordings":[
          {"title":"Creep","length":259000,"artist-credit":[{"name":"Radiohead"}],"releases":[{"id":"r1","title":"Bootleg","status":"Bootleg","release-group":{"id":"g1","primary-type":"Album","secondary-types":["Live"]}}]},
          {"title":"Creep","artist-credit":[{"name":"Radiohead"}],"releases":[{"id":"r2","title":"Mix","status":"Official","release-group":{"id":"g2","primary-type":"Album"}},{"id":"r3","title":"Mix 2","status":"Official","release-group":{"id":"g3","primary-type":"Album"}}]},
          {"title":"Creep (acoustic)","length":261000,"artist-credit":[{"name":"Radiohead"}],"releases":[{"id":"r4","title":"A","status":"Official","release-group":{"id":"g4","primary-type":"Single"}},{"id":"r5","title":"B","status":"Official","release-group":{"id":"g5","primary-type":"EP"}},{"id":"r6","title":"C","status":"Official","release-group":{"id":"g6","primary-type":"EP"}}]},
          {"title":"CREEP","length":237000,"artist-credit":[{"name":"Radiohead"}],"releases":[
            {"id":"r7","title":"Hits","status":"Official","release-group":{"id":"g7","primary-type":"Album","secondary-types":["Compilation"]}},
            {"id":"r8","title":"Creep","status":"Official","release-group":{"id":"g8","primary-type":"Single"}},
            {"id":"r9","title":"Pablo Honey","status":"Official","release-group":{"id":"g9","primary-type":"Album"}}]}]}
        """;

    [Fact]
    public void MusicBrainz_takes_the_album_version_and_not_the_first_hit()
    {
        var found = MusicBrainzPlugin.ParseRecording(Json(ManyRecordings), "Creep")!;
        Assert.Equal((TimeSpan.FromSeconds(237), "Pablo Honey", "https://coverartarchive.org/release-group/g9/front-500"), (found.Duration, found.Album, found.AlbumArtUrl));
    }

    [Theory]
    [InlineData("""{"title":"Creep","artist-credit":[{"name":"Radiohead"}]}""")]
    [InlineData("""{"title":"Creep","length":null,"artist-credit":[{"name":"Radiohead"}],"releases":null}""")]
    [InlineData("""{"title":"Creep","length":0,"artist-credit":[{"name":"Radiohead"}],"releases":[{"title":"No id"}]}""")]
    [InlineData("""{"title":"Creep","length":1e300,"artist-credit":[{"name":"Radiohead"}],"releases":[{"id":"r","status":"Bootleg","title":"Tape"}]}""")]
    public void A_recording_with_little_data_has_no_length_and_no_album(string recording)
    {
        var found = MusicBrainzPlugin.ParseRecording(Json("{\"recordings\":[" + recording + "]}"), "Creep")!;
        Assert.Equal(("Radiohead", null, null), (found.Artist, found.Duration, found.Album));
    }

    [Fact]
    public void Song_lengths_come_from_MusicBrainz()
    {
        var source = new MusicBrainzPlugin();
        Assert.Same(source, new NullWave.Services.Integration.MetadataLookup(() => null, () => [new FakeReleases(), source]).LengthSource);
        Assert.Null(new NullWave.Services.Integration.MetadataLookup(() => null, () => [new FakeReleases()]).LengthSource);
    }

    [Theory]
    [InlineData(System.Net.HttpStatusCode.ServiceUnavailable, 2, true)] // "busy", as MusicBrainz answers about every second request
    [InlineData(System.Net.HttpStatusCode.BadRequest, 1, false)]
    public async Task MusicBrainz_is_asked_again_only_when_it_was_busy(System.Net.HttpStatusCode first, int requests, bool found)
    {
        var calls = 0;
        var plugin = await MusicBrainz(_ => Interlocked.Increment(ref calls) == 1 ? new(first) : Answer(ManyRecordings), _ => new(System.Net.HttpStatusCode.InternalServerError));
        Assert.Equal(found, await plugin.GetTrackInfoAsync("Creep", "Radiohead") != null);
        Assert.Equal(requests, calls);
    }

    private const string Lookup = """[{"artist_credit_name":"Radiohead","recording_name":"Creep","recording_mbid":"rec-1","release_name":"Pablo Honey","artist_mbids":["art-1"]}]""";
    private const string SongTags = """{"rec-1":{"recording":{"length":236666},"release":{"name":"Pablo Honey"},"tag":{"recording":[{"tag":"alternative rock","count":16,"genre_mbid":"g1"},{"tag":"90s","count":30}]}}}""";
    private const string OneSong = """{"recordings":[{"title":"Creep","length":237000,"artist-credit":[{"name":"Radiohead"}],"releases":[{"id":"r9","title":"Pablo Honey","status":"Official","release-group":{"id":"g9","primary-type":"Album"}}]}]}""";

    private static HttpResponseMessage Answer(string json) => new() { Content = new StringContent(json) };

    private static async Task<MusicBrainzPlugin> MusicBrainz(Func<Uri, HttpResponseMessage> musicBrainz, Func<Uri, HttpResponseMessage> listenBrainz)
    {
        var plugin = new MusicBrainzPlugin();
        await plugin.InitializeAsync(new NullWave.Plugins.Testing.FakePluginHost(http: new NullWave.Plugins.Testing.StubHandler(r =>
            r.RequestUri!.Host == "musicbrainz.org" ? musicBrainz(r.RequestUri) : listenBrainz(r.RequestUri))));
        return plugin;
    }

    private static HttpResponseMessage ListenBrainz(Uri url) => Answer(url.AbsolutePath.StartsWith("/acr-lookup") ? Lookup : SongTags);

    [Theory]
    [InlineData("""{"r":{"tag":{"recording":[{"tag":"grunge","count":1}],"release_group":[{"tag":"rock","count":9}],"artist":[{"tag":"british","count":9}]}}}""", "grunge")]
    [InlineData("""{"r":{"tag":{"recording":[],"release_group":[{"tag":"rock","count":9}],"artist":[{"tag":"british","count":9}]}}}""", "rock")]
    [InlineData("""{"r":{"tag":{"artist":[{"tag":"british","count":9}]}}}""", "british")]
    [InlineData("""{"r":{"tag":{}}}""", null)]
    [InlineData("""{"other":{"tag":{"recording":[{"tag":"grunge","count":1}]}}}""", null)]
    [InlineData("""{"r":{"tag":{"recording":[{"tag":7},{"tag":" "},"text",{"count":1}]}}}""", null)]
    [InlineData("[]", null)]
    public void Tags_come_from_the_song_then_the_album_then_the_artist(string json, string? expected) =>
        Assert.Equal(expected == null ? [] : [expected], ListenBrainzData.ParseTags(Json(json), "r"));

    [Fact]
    public void Genres_come_before_other_tags() => Assert.Equal(["techno", "house", "seen by me", "old"], ListenBrainzData.ParseTags(Json("""
        {"r":{"tag":{"recording":[{"tag":"old","count":1},{"tag":"seen by me","count":9},{"tag":"house","count":1,"genre_mbid":"g1"},{"tag":"techno","count":2,"genre_mbid":"g2"}]}}}
        """), "r"));

    [Theory]
    [InlineData("Creep", "Radiohead", true)]
    [InlineData("creep (Remastered)", "radiohead", true)]
    [InlineData("Creep", "Radiohead feat. Somebody", true)]
    [InlineData("Creeping", "Radiohead", false)]
    [InlineData("Creep", "TLC", false)]
    [InlineData("Creep", "Radio", false)]
    [InlineData("!!!", "Radiohead", false)]
    [InlineData("Creep", "", false)]
    public void A_song_with_another_name_is_not_taken(string title, string artist, bool taken) =>
        Assert.Equal(taken ? "rec-1" : null, ListenBrainzData.ParseLookup(Json(Lookup), title, artist));

    [Fact]
    public void Names_are_compared_without_accents()
    {
        Assert.Equal("r", ListenBrainzData.ParseLookup(Json("""[{"artist_credit_name":"Beyoncé","recording_name":"Halo","recording_mbid":"r"}]"""), "Halo", "Beyonce"));
        Assert.Equal("r", ListenBrainzData.ParseLookup(Json("""[{"artist_credit_name":"Кино","recording_name":"Группа крови","recording_mbid":"r"}]"""), "Группа крови", "КИНО"));
        Assert.Null(ListenBrainzData.ParseLookup(Json("[]"), "Halo", "Beyonce"));
        Assert.Null(ListenBrainzData.ParseLookup(Json("{}"), "Halo", "Beyonce"));
    }

    [Fact]
    public async Task A_song_without_tags_gets_them_from_ListenBrainz()
    {
        var plugin = await MusicBrainz(_ => Answer(OneSong), ListenBrainz);
        var found = (await plugin.GetTrackInfoAsync("Creep", "Radiohead"))!;
        Assert.Equal(["alternative rock", "90s"], found.Tags);
        Assert.Equal(("Pablo Honey", "https://coverartarchive.org/release-group/g9/front-500", TimeSpan.FromSeconds(237)), (found.Album, found.AlbumArtUrl, found.Duration));
    }

    [Fact]
    public async Task Tags_of_MusicBrainz_win()
    {
        var plugin = await MusicBrainz(_ => Answer(OneSong.Replace("\"length\"", "\"tags\":[{\"count\":1,\"name\":\"grunge\"}],\"length\"")), ListenBrainz);
        Assert.Equal(["grunge"], (await plugin.GetTrackInfoAsync("Creep", "Radiohead"))!.Tags);
    }

    [Fact]
    public async Task A_busy_MusicBrainz_does_not_lose_the_tags()
    {
        var plugin = await MusicBrainz(_ => new(System.Net.HttpStatusCode.ServiceUnavailable), ListenBrainz);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var found = (await plugin.GetTrackInfoAsync("Creep", "Radiohead"))!;
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(7), $"took {clock.Elapsed}"); // the app waits 8 seconds
        // Its song may be another version, so ListenBrainz never names an album, a cover or a length.
        Assert.Equal(("Creep", "Radiohead", null, null, null), (found.Title, found.Artist, found.Album, found.AlbumArtUrl, found.Duration));
        Assert.Equal(["alternative rock", "90s"], found.Tags);
    }

    [Theory]
    [InlineData(500, "")]
    [InlineData(200, "<html>")]
    [InlineData(200, "[]")]
    [InlineData(200, "[{\"recording_mbid\":5}]")]
    public async Task A_failing_ListenBrainz_changes_nothing(int status, string body)
    {
        var plugin = await MusicBrainz(url => Answer(url.AbsolutePath.EndsWith("/artist") ? """{"artists":[{"id":"art-1","name":"Radiohead","disambiguation":"band"}]}""" : OneSong),
            _ => new((System.Net.HttpStatusCode)status) { Content = new StringContent(body) });
        var found = (await plugin.GetTrackInfoAsync("Creep", "Radiohead"))!;
        Assert.Equal(("Pablo Honey", 0), (found.Album, found.Tags.Count));
        var artist = (await plugin.GetArtistInfoAsync("Radiohead"))!;
        Assert.Equal(("band", 0), (artist.Bio, artist.SimilarArtists.Count));
    }

    [Fact]
    public async Task A_broken_MusicBrainz_is_still_reported_when_ListenBrainz_knows_nothing()
    {
        var plugin = await MusicBrainz(_ => throw new HttpRequestException("down"), _ => Answer("[]"));
        await Assert.ThrowsAsync<HttpRequestException>(() => plugin.GetTrackInfoAsync("Creep", "Radiohead")); // the app counts failures to tell "unknown" from "down"
        plugin = await MusicBrainz(_ => throw new HttpRequestException("down"), ListenBrainz);
        Assert.Equal(2, (await plugin.GetTrackInfoAsync("Creep", "Radiohead"))!.Tags.Count);
    }

    [Fact]
    public async Task Six_similar_artists_best_first()
    {
        const string similar = """[{"name":"C","score":3},{"name":"A","score":9},{"name":"B","score":5},{"name":"H","score":1},{"name":"D","score":3},{"name":"a","score":2},{"name":" ","score":99},{"score":98},{"name":"E","score":2},{"name":"F","score":2},{"name":"G","score":1}]""";
        Assert.Equal(["A", "B", "C", "D", "E", "F"], ListenBrainzData.ParseSimilar(Json(similar)));
        Assert.Empty(ListenBrainzData.ParseSimilar(Json("{}")));

        Uri? asked = null;
        var plugin = await MusicBrainz(_ => Answer("""{"artists":[{"id":"art-1","name":"Radiohead"}]}"""), url => { asked = url; return Answer(similar); });
        Assert.Equal(6, (await plugin.GetArtistInfoAsync("Radiohead"))!.SimilarArtists.Count);
        Assert.Contains("artist_mbids=art-1&", asked!.Query);
    }
}

// Libre.fm runs the Last.fm code with another site config: no user keys, its own URLs and stored-key names.
[Collection("Database")] // PreferencesService writes prefs.json in the shared data dir
public sealed class ScrobbleSiteTests : IDisposable
{
    private readonly PreferencesService _prefs = new();
    private readonly string _keyFile = Path.Combine(Path.GetTempPath(), $"nw-scrobble-site-{Guid.NewGuid():N}.enc");

    public ScrobbleSiteTests() => _prefs.ResetToDefaults();

    public void Dispose()
    {
        _prefs.ResetToDefaults();
        File.Delete(_keyFile);
    }

    private sealed class TokenServer : HttpMessageHandler
    {
        public Uri? Last;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Last = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"token":"t123"}""") });
        }
    }

    private sealed class RefusingServer : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden)
                { Content = new StringContent("""{"error":10,"message":"Invalid API key"}""") });
        }
    }

    [Fact]
    public async Task Lookups_stop_after_five_refusals_in_a_row()
    {
        var site = new ScrobbleSite("https://libre.fm/2.0/", "https://libre.fm/api/auth/", "LibreFm:SessionKey", "LibreFm:Username",
            FixedKey: "0123456789abcdef0123456789abcdef");
        var manifest = new PluginManifest("librefm", "Libre.fm", "NullWave", "1.0.0", "d", new[] { ProviderKind.Scrobble }, false,
            PluginAvailability.Installed)
        {
            Permissions = new PluginPermissions
            {
                Network = true,
                ApiKeys = new[] { "LibreFm:SessionKey", "LibreFm:Username" },
                AllowedDomains = new[] { "libre.fm" }
            }
        };
        var server = new RefusingServer();
        var plugin = new LastFmPlugin(site);
        await plugin.InitializeAsync(new PluginHost(_prefs, new KeyStoreService(_keyFile), manifest, httpInner: server));

        for (var i = 0; i < 20; i++) Assert.Null(await plugin.GetTrackInfoAsync("t", "a"));

        Assert.Equal(5, server.Calls);
        Assert.Equal(MetadataCapabilities.None, plugin.Capabilities); // lookups move to another source
        await plugin.BeginConnectAsync();
        Assert.Equal(6, server.Calls); // signing in is still tried
    }

    [Fact]
    public async Task Refused_lookups_do_not_stop_the_plays() // a key without Last.fm Pro
    {
        var stub = new NullWave.Plugins.Testing.StubHandler(r => r.Method == HttpMethod.Post
            ? new(HttpStatusCode.OK) { Content = new StringContent("{}") }
            : new(HttpStatusCode.Forbidden) { Content = new StringContent("""{"error":26,"message":"Pro Required"}""") });
        var host = new NullWave.Plugins.Testing.FakePluginHost(http: stub);
        foreach (var key in new[] { "LastFm", "LastFm:Secret", "LastFm:SessionKey", "LastFm:Username" }) host.SetApiKey(key, "x");
        var plugin = new LastFmPlugin();
        await plugin.InitializeAsync(host);

        for (var i = 0; i < 6; i++) Assert.Null(await plugin.GetTrackInfoAsync("t", "a"));

        Assert.Equal(MetadataCapabilities.None, plugin.Capabilities);
        Assert.True(await plugin.ScrobbleAsync(new TrackInfo("t", "a"), DateTime.UtcNow));
    }

    [Fact]
    public async Task A_site_with_a_fixed_key_is_ready_without_user_keys_and_signs_in_on_its_own_server()
    {
        var site = new ScrobbleSite("https://libre.fm/2.0/", "https://libre.fm/api/auth/", "LibreFm:SessionKey", "LibreFm:Username",
            FixedKey: "0123456789abcdef0123456789abcdef");
        var manifest = new PluginManifest("librefm", "Libre.fm", "NullWave", "1.0.0", "d", new[] { ProviderKind.Scrobble }, false,
            PluginAvailability.Installed)
        {
            Permissions = new PluginPermissions
            {
                Network = true, AccessApiKeys = true,
                ApiKeys = new[] { "LibreFm:SessionKey", "LibreFm:Username" },
                AllowedDomains = new[] { "libre.fm" }
            }
        };
        var server = new TokenServer();
        var plugin = new LastFmPlugin(site);

        Assert.True(await plugin.InitializeAsync(new PluginHost(_prefs, new KeyStoreService(_keyFile), manifest, httpInner: server)));
        Assert.False(plugin.IsConnected);

        var start = await plugin.BeginConnectAsync();

        Assert.Equal("libre.fm", server.Last!.Host);
        Assert.Equal($"https://libre.fm/api/auth/?api_key={site.FixedKey}&token=t123", start!.AuthorizeUrl);
    }
}

// The OpenAI-style AI plugins over real HTTP, against a minimal local server.
[Collection("Database")] // PreferencesService writes prefs.json in the shared data dir
public sealed class OpenAICompatHttpTests : IDisposable
{
    private readonly PreferencesService _prefs = new();
    private readonly string _keyFile = Path.Combine(Path.GetTempPath(), $"nw-ai-{Guid.NewGuid():N}.enc");

    public OpenAICompatHttpTests() => _prefs.ResetToDefaults();

    public void Dispose()
    {
        _prefs.ResetToDefaults();
        File.Delete(_keyFile);
    }

    // Answers each HTTP request with respond(requestText) -> (status, json body); one request per connection.
    private static (int Port, Task Loop) Serve(Func<string, (int Status, string Body)> respond, CancellationToken ct)
    {
        var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var loop = Task.Run(async () =>
        {
            using var _ = ct.Register(listener.Stop);
            while (!ct.IsCancellationRequested)
            {
                using var client = await listener.AcceptTcpClientAsync(ct);
                var stream = client.GetStream();
                var buffer = new byte[64 * 1024];
                var request = "";
                while (true) // headers, then as many body bytes as Content-Length says (bodies here are ASCII)
                {
                    var read = await stream.ReadAsync(buffer, ct);
                    if (read == 0) break;
                    request += System.Text.Encoding.UTF8.GetString(buffer, 0, read);
                    var headersEnd = request.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                    if (headersEnd < 0) continue;
                    var length = System.Text.RegularExpressions.Regex.Match(request, @"Content-Length: (\d+)",
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    if (request.Length - (headersEnd + 4) >= (length.Success ? int.Parse(length.Groups[1].Value) : 0)) break;
                }
                var (status, body) = respond(request);
                var bytes = System.Text.Encoding.UTF8.GetBytes(body);
                var head = $"HTTP/1.1 {status} X\r\nContent-Type: application/json\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n";
                await stream.WriteAsync(System.Text.Encoding.UTF8.GetBytes(head), ct);
                await stream.WriteAsync(bytes, ct);
            }
        }, ct);
        return (port, loop);
    }

    private PluginHost Host() => new(_prefs, new KeyStoreService(_keyFile),
        PluginDiscoveryTests.ReadBundledManifest("NullWave.Plugins.LmStudio"));

    [Fact]
    public async Task A_new_address_is_used_at_once_without_reinitializing()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var (port, _) = Serve(_ => (200, """{"data":[{"id":"m1"}]}"""), cts.Token);
        var host = Host();
        host.SetSetting("address", "127.0.0.1:1"); // nothing listens on port 1
        var plugin = new NullWave.Plugins.LmStudio.LmStudioPlugin();

        Assert.False(await plugin.InitializeAsync(host));

        host.SetSetting("address", $"127.0.0.1:{port}");
        Assert.True(await plugin.PingAsync()); // e.g. the AI re-probe that runs right after a setting change
        Assert.Equal(new[] { "m1" }, await plugin.ListModelsAsync());
        cts.Cancel();
    }

    [Theory]
    [InlineData("nothing", 1)]
    [InlineData("reasoning_effort", 2)] // a model that cannot think
    [InlineData("response_format", 3)] // thinking stays off
    [InlineData("response_format|reasoning_effort", 4)]
    public async Task Generate_retries_without_the_fields_the_server_rejects(string rejected, int expectedCalls)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var calls = 0;
        var last = "";
        var (port, _) = Serve(request =>
        {
            if (request.StartsWith("GET")) return (200, """{"data":[]}""");
            calls++;
            last = request;
            return rejected.Split('|').Any(request.Contains)
                ? (400, """{"error":"unknown field"}""")
                : (200, """{"choices":[{"message":{"content":"{\"indices\":[0]}"}}]}""");
        }, cts.Token);
        var host = Host();
        host.SetSetting("address", $"127.0.0.1:{port}");
        var plugin = new NullWave.Plugins.LmStudio.LmStudioPlugin();
        Assert.True(await plugin.InitializeAsync(host));

        Assert.Equal("{\"indices\":[0]}", await plugin.GenerateAsync(new ModelRequest("m", "p")));
        Assert.Equal(expectedCalls, calls);
        Assert.Equal(!rejected.Contains("reasoning_effort"), last.Contains("reasoning_effort"));
        cts.Cancel();
    }
}

public class NewBundledPluginsTests
{
    [Theory]
    [InlineData("NullWave.Plugins.LmStudio", "lmstudio", false)]
    [InlineData("NullWave.Plugins.LlamaCpp", "llamacpp", false)]
    [InlineData("NullWave.Plugins.Jan", "jan", false)]
    [InlineData("NullWave.Plugins.KoboldCpp", "koboldcpp", false)]
    [InlineData("NullWave.Plugins.AccuWeather", "accuweather", false)]
    [InlineData("NullWave.Plugins.WeatherApi", "weatherapi", false)]
    [InlineData("NullWave.Plugins.OpenMeteo", "openmeteo", true)]
    [InlineData("NullWave.Plugins.MetNorway", "metnorway", false)]
    [InlineData("NullWave.Plugins.ListenBrainz", "listenbrainz", false)]
    [InlineData("NullWave.Plugins.LibreFm", "librefm", false)]
    [InlineData("NullWave.Plugins.MusicBrainz", "musicbrainz", true)]
    [InlineData("NullWave.Plugins.Lrclib", "lrclib", false)]
    public void New_bundled_plugins_load_on_this_host_and_only_the_free_keyless_ones_start_on(string project, string id, bool on)
    {
        var manifest = PluginDiscoveryTests.ReadBundledManifest(project);

        Assert.Equal(id, manifest.Id);
        Assert.Equal(on, manifest.EnabledByDefault);
        Assert.True(ContractsInfo.IsCompatible(manifest.ApiVersion));
        Assert.True(AppVersionInfo.Satisfies(AppVersionInfo.Current, manifest.MinHostVersion!));
        Assert.All(manifest.Settings, s => Assert.True(Enum.IsDefined(s.Kind)));
        Assert.StartsWith(project + ".", manifest.EntryPoint, StringComparison.Ordinal);
    }

    [Fact]
    public void A_plugin_that_ships_off_stays_off_until_toggled_but_legacy_flags_still_win()
    {
        var prefs = new NullWave.Models.Preferences();

        Assert.False(PluginEnabledState.Resolve(prefs, "openmeteo", byDefault: false));
        Assert.True(PluginEnabledState.Resolve(prefs, "user.plugin"));

        PluginEnabledState.Persist(prefs, "openmeteo", true);
        Assert.True(PluginEnabledState.Resolve(prefs, "openmeteo", byDefault: false));

        prefs.EnableOllama = true;
        Assert.True(PluginEnabledState.Resolve(prefs, "ollama", byDefault: false));
    }
}
