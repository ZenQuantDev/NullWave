using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Services.DevControl;
using Xunit;

namespace NullWave.Tests;

public class DevControlTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static Task<JsonElement> Send(string line, DevCommandHandler handler, TimeSpan? timeout = null) =>
        DevControlServer.HandleLineAsync(line, handler, timeout ?? Timeout).ContinueWith(t => Parse(t.Result));

    private static DevCommandHandler Commands(bool scratch = false) => new DevControlCommands(null, () => scratch).ExecuteAsync;

    private static string Error(JsonElement response)
    {
        Assert.False(response.GetProperty("ok").GetBoolean());
        return response.GetProperty("error").GetString()!;
    }

    private enum Mode { Off, Fast }

    private sealed class FakeSettings
    {
        public bool CompactMode { get; set; }
        public int Count { get; set; } = 3;
        public double Ratio { get; set; }
        public Mode Mode { get; set; }
        public string? Name { get; set; } = "x";
        public string LastFmApiKey { get; set; } = "real-secret";
        public string YtDlpProxy { get; set; } = "http://user:pw@proxy";
        public int ReadOnly => 1;
        public object Complex { get; set; } = new();
    }

    [Fact]
    public async Task Ok_response_echoes_id_and_result()
    {
        var r = await Send("""{"id":7,"cmd":"echo","args":{"a":1}}""",
            (cmd, args, _) => Task.FromResult<object?>(new { cmd, a = args.GetProperty("a").GetInt32() }));
        Assert.Equal(7, r.GetProperty("id").GetInt32());
        Assert.True(r.GetProperty("ok").GetBoolean());
        Assert.Equal("echo", r.GetProperty("result").GetProperty("cmd").GetString());
    }

    [Theory]
    [InlineData("not json", "invalid JSON")]
    [InlineData("[1,2]", "JSON object")]
    [InlineData("""{"id":1}""", "missing \"cmd\"")]
    public async Task Malformed_requests_are_errors(string line, string expected)
        => Assert.Contains(expected, Error(await Send(line, Commands())));

    [Fact]
    public async Task Scroll_needs_a_distance_or_intoView()
        => Assert.Contains("delta", Error(await Send("""{"id":1,"cmd":"scroll","args":{"name":"x"}}""", Commands())));

    [Fact]
    public async Task Unknown_command_is_an_error()
        => Assert.Equal("unknown command 'nope'", Error(await Send("""{"id":1,"cmd":"nope"}""", Commands())));

    [Fact]
    public async Task Oversize_message_is_rejected()
    {
        var line = """{"id":1,"cmd":"ping","args":{"pad":" """ + new string('x', DevControlServer.MaxMessageBytes) + "\"}}";
        Assert.Contains("too large", Error(await Send(line, Commands())));
    }

    [Fact]
    public async Task Slow_command_times_out()
    {
        var r = await Send("""{"id":2,"cmd":"slow"}""",
            async (_, _, ct) => { await Task.Delay(5000, ct); return null; }, TimeSpan.FromMilliseconds(100));
        Assert.Contains("timeout", Error(r));
        Assert.Equal(2, r.GetProperty("id").GetInt32());
    }

    [Theory]
    [InlineData("""{"id":1,"cmd":"get_setting","args":{"name":"LastFmApiKey"}}""")]
    [InlineData("""{"id":1,"cmd":"set_setting","args":{"name":"SpotifyClientSecret","value":"x"}}""")]
    [InlineData("""{"id":1,"cmd":"set_setting","args":{"name":"YtDlpProxy","value":"x"}}""")]
    public async Task Secret_settings_are_refused(string line)
        => Assert.StartsWith("refused:", Error(await Send(line, Commands())));

    [Fact]
    public void List_settings_hides_secrets_and_skips_non_simple_properties()
    {
        var json = JsonSerializer.Serialize(DevControlCommands.ListSettings(new FakeSettings()));
        Assert.DoesNotContain("real-secret", json);
        Assert.DoesNotContain("user:pw", json);
        Assert.Contains("\"name\":\"LastFmApiKey\",\"type\":\"string\",\"value\":\"\\u003Chidden\\u003E\"", json);
        Assert.Contains("\"CompactMode\"", json);
        Assert.DoesNotContain("ReadOnly", json);
        Assert.DoesNotContain("Complex", json);
    }

    [Fact]
    public void Set_setting_drops_quotes_wrapped_twice_around_text()
    {
        var s = new FakeSettings();
        DevControlCommands.SetSetting(s, "Name", Parse("\"\\\"Light\\\"\""));
        Assert.Equal("Light", s.Name);
    }

    [Fact]
    public void Set_setting_converts_json_to_the_property_type()
    {
        var s = new FakeSettings();
        DevControlCommands.SetSetting(s, "CompactMode", Parse("true"));
        DevControlCommands.SetSetting(s, "Count", Parse("42"));
        DevControlCommands.SetSetting(s, "Ratio", Parse("0.5"));
        DevControlCommands.SetSetting(s, "Mode", Parse("\"fast\""));
        DevControlCommands.SetSetting(s, "Name", Parse("null"));
        Assert.True(s.CompactMode);
        Assert.Equal(42, s.Count);
        Assert.Equal(0.5, s.Ratio);
        Assert.Equal(Mode.Fast, s.Mode);
        Assert.Null(s.Name);

        Assert.Throws<DevCommandException>(() => DevControlCommands.SetSetting(s, "Count", Parse("\"7\"")));
        Assert.Throws<DevCommandException>(() => DevControlCommands.SetSetting(s, "Mode", Parse("\"Turbo\"")));
        Assert.Throws<DevCommandException>(() => DevControlCommands.SetSetting(s, "Missing", Parse("1")));
        Assert.Throws<DevCommandException>(() => DevControlCommands.SetSetting(s, "LastFmApiKey", Parse("\"x\"")));
        Assert.Equal("real-secret", s.LastFmApiKey);
    }

    [Theory]
    [InlineData("""{"id":1,"cmd":"seed","args":{"count":5}}""")]
    [InlineData("""{"id":1,"cmd":"remove_seeded"}""")]
    [InlineData("""{"id":1,"cmd":"invoke","args":{"path":"Settings.DevRemoveSeededCommand"}}""")]
    [InlineData("""{"id":1,"cmd":"invoke","args":{"path":"Settings.DevPurgeArtCacheCommand"}}""")]
    public async Task Destructive_commands_need_a_scratch_home(string line)
        => Assert.Equal(DevControlCommands.ScratchRefusal, Error(await Send(line, Commands(scratch: false))));

    [Fact]
    public void Scratch_home_is_any_folder_but_the_real_data_folders()
    {
        Assert.False(DevMode.IsScratchHomePath(null));
        Assert.False(DevMode.IsScratchHomePath(" "));
        foreach (var real in NullWavePaths.DefaultDataDirs)
            Assert.False(DevMode.IsScratchHomePath(real + Path.DirectorySeparatorChar));
        Assert.True(DevMode.IsScratchHomePath(Path.Combine(Path.GetTempPath(), "nw-scratch")));
    }

    [Fact]
    public void Screenshot_paths_are_limited_to_data_and_temp_dirs()
    {
        var outside = Path.Combine(Path.GetPathRoot(Path.GetTempPath())!, "Windows", "x.png"); // SystemDirectory is empty on Linux
        Assert.Throws<DevCommandException>(() => DevControlCommands.ResolveScreenshotPath(outside, restrict: true));
        Assert.Throws<DevCommandException>(() => DevControlCommands.ResolveScreenshotPath(Path.Combine(Path.GetTempPath(), "x.bmp"), restrict: true));
        Assert.Equal(outside, DevControlCommands.ResolveScreenshotPath(outside, restrict: false));

        var temp = Path.Combine(Path.GetTempPath(), "shot.png");
        Assert.Equal(temp, DevControlCommands.ResolveScreenshotPath(temp, restrict: true));
        Assert.StartsWith(Path.Combine(NullWavePaths.DataDir, "dev-screenshots"), DevControlCommands.ResolveScreenshotPath(null, restrict: true));
    }

    [Theory]
    [InlineData("settings/general", "Settings", "General")]
    [InlineData("Settings", "Settings", null)]
    [InlineData("library", "Library", null)]
    public void Page_names_are_validated_and_canonicalised(string input, string page, string? tab)
        => Assert.Equal((page, tab), DevControlCommands.ParsePage(input, null));

    [Fact]
    public void Unknown_pages_are_errors()
    {
        Assert.Throws<DevCommandException>(() => DevControlCommands.ParsePage("Nowhere", null));
        Assert.Throws<DevCommandException>(() => DevControlCommands.ParsePage("Settings/Nope", null));
    }

    [Theory]
    [InlineData("""{"id":1,"cmd":"pick","args":{"paths":["/outside/x.txt"]}}""", "data dir or the temp dir")]
    [InlineData("""{"id":1,"cmd":"click","args":{"name":"x","button":"middle"}}""", "left, right or double")]
    [InlineData("""{"id":1,"cmd":"controls","args":{"kind":"everything"}}""", "kind must be")]
    public async Task Test_commands_refuse_bad_input(string line, string expected)
        => Assert.Contains(expected, Error(await Send(line, Commands())));

    [Theory]
    [InlineData("DeleteTrackCommand", true)]
    [InlineData("Remove from library", true)]
    [InlineData("Удалить из библиотеки", true)]
    [InlineData("Add to queue", false)]
    [InlineData(null, false)]
    public void Click_knows_destructive_labels(string? label, bool destructive)
        => Assert.Equal(destructive, DevControlCommands.IsDestructiveLabel(label));

    [Fact]
    public async Task Delete_key_needs_a_scratch_home()
        => Assert.Equal(DevControlCommands.ScratchRefusal,
            Error(await Send("""{"id":1,"cmd":"key","args":{"gesture":"Delete"}}""", new DevControlCommands(null, () => false).ExecuteAsync)));

    [Fact]
    public void Startup_flags_parse_and_ignore_unknown_ones()
    {
        var f = DevStartupFlags.Parse(["--dev", "--home", "C:\\scratch", "--weird", "--page", "Settings/General", "--seed", "20", "--screenshot", "a.png", "--exit"]);
        Assert.Equal(new DevStartupFlags("C:\\scratch", "Settings/General", 20, "a.png", true), f);
        Assert.False(DevStartupFlags.Parse(["--dev", "--home", "x"]).HasDevOnlyWork);
        Assert.Null(DevStartupFlags.Parse(["--seed", "lots"]).Seed);
    }

    [Fact]
    public async Task End_to_end_over_a_named_pipe()
    {
        var name = "nullwave-dev-test-" + Guid.NewGuid().ToString("N");
        using var server = new DevControlServer(name, (cmd, args, _) =>
            cmd == "add"
                ? Task.FromResult<object?>(args.GetProperty("a").GetInt32() + args.GetProperty("b").GetInt32())
                : throw new DevCommandException($"unknown command '{cmd}'"));
        server.Start();

        // Two sessions in a row: the server must accept a new client after the first one leaves.
        // shortcut: on Linux a client can connect to the old socket just before the server replaces it and then
        // finds it broken, so a session is retried, as a real client would.
        for (int session = 0; session < 2; session++)
        {
            for (var attempt = 1; ; attempt++)
            {
                try { await Session(name); break; }
                catch (IOException) when (attempt < 5) { await Task.Delay(100); }
            }
        }
    }

    private static async Task Session(string name)
    {
        using var client = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
        await client.ConnectAsync(5000);
        using var reader = new StreamReader(client, Encoding.UTF8);
        var writer = new StreamWriter(client, new UTF8Encoding(false)) { AutoFlush = true }; // the client closes the stream

        await writer.WriteLineAsync("""{"id":1,"cmd":"add","args":{"a":2,"b":3}}""");
        var first = Parse((await reader.ReadLineAsync()) ?? throw new IOException("the pipe closed"));
        Assert.Equal(5, first.GetProperty("result").GetInt32());

        await writer.WriteLineAsync("""{"id":2,"cmd":"nope"}""");
        var second = Parse((await reader.ReadLineAsync()) ?? throw new IOException("the pipe closed"));
        Assert.Equal(2, second.GetProperty("id").GetInt32());
        Assert.Equal("unknown command 'nope'", Error(second));
    }
}
