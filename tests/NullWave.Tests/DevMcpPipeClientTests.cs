using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using NullWave.DevMcp;
using Xunit;

namespace NullWave.Tests;

/// <summary>tools/NullWave.DevMcp/PipeClient.cs (linked source) against an in-test pipe server; no real app.</summary>
public sealed class DevMcpPipeClientTests : IDisposable
{
    private readonly string _home = Path.Combine(Path.GetTempPath(), "nw-devmcp-test-" + Guid.NewGuid().ToString("N"));
    private readonly string _pipeName = "nullwave-devmcp-test-" + Guid.NewGuid().ToString("N");
    private readonly TaskCompletionSource _firstSessionClosed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public DevMcpPipeClientTests() => Directory.CreateDirectory(_home);

    public void Dispose()
    {
        try { Directory.Delete(_home, true); } catch (IOException) { }
    }

    private void WriteDiscovery(int pid) =>
        File.WriteAllText(Path.Combine(_home, PipeClient.DiscoveryFileName),
            $$"""{"pipe":"{{_pipeName}}","pid":{{pid}},"version":"0.6.6","startedUtc":"2026-12-06T16:49:17.70Z"}""");

    /// <summary>Serves <paramref name="sessions"/> clients; each answers up to <paramref name="perSession"/> requests like the app.</summary>
    private Task Serve(int sessions, int perSession) => Task.Run(async () =>
    {
        for (int s = 0; s < sessions; s++)
        {
            await ServeOne(perSession);
            _firstSessionClosed.TrySetResult();
        }
    });

    private async Task ServeOne(int perSession)
    {
        await using var server = new NamedPipeServerStream(_pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await server.WaitForConnectionAsync();
        using var reader = new StreamReader(server, Encoding.UTF8);
        await using var writer = new StreamWriter(server, new UTF8Encoding(false)) { AutoFlush = true };
        for (int i = 0; i < perSession; i++)
        {
            var line = await reader.ReadLineAsync();
            if (line == null) break;
            var req = JsonDocument.Parse(line).RootElement;
            var id = req.GetProperty("id").GetInt32();
            var cmd = req.GetProperty("cmd").GetString();
            if (cmd == "fail")
                await writer.WriteLineAsync($$"""{"id":{{id}},"ok":false,"error":"unknown command 'fail'"}""");
            else
            {
                await writer.WriteLineAsync($$"""{"id":{{id - 100}},"ok":true,"result":"stale"}"""); // must be skipped
                await writer.WriteLineAsync($$$"""{"id":{{{id}}},"ok":true,"result":{"cmd":"{{{cmd}}}","args":{{{req.GetProperty("args").GetRawText()}}}}}""");
            }
        }
    }

    [Fact]
    public void ParseDiscovery_ReadsFields_AndRejectsBadFiles()
    {
        var d = PipeClient.ParseDiscovery("""{"pipe":"nullwave-dev-12345","pid":12345,"version":"0.6.6","startedUtc":"2026-12-06T16:49:17.70Z"}""");
        Assert.Equal(new Discovery("nullwave-dev-12345", 12345, "0.6.6", "2026-12-06T16:49:17.70Z"), d);
        Assert.Equal(new Discovery("p", 1, null, null), PipeClient.ParseDiscovery("""{"pipe":"p","pid":1}"""));
        Assert.Null(PipeClient.ParseDiscovery("not json"));
        Assert.Null(PipeClient.ParseDiscovery("[]"));
        Assert.Null(PipeClient.ParseDiscovery("""{"pid":1}"""));
        Assert.Null(PipeClient.ParseDiscovery("""{"pipe":"","pid":1}"""));
        Assert.Null(PipeClient.ParseDiscovery("""{"pipe":"p","pid":"1"}"""));
    }

    [Fact]
    public void ReadLiveDiscovery_IgnoresMissingAndStaleFiles()
    {
        Assert.Null(PipeClient.ReadLiveDiscovery(_home));
        WriteDiscovery(int.MaxValue); // no such process: a file left behind by a crash
        Assert.Null(PipeClient.ReadLiveDiscovery(_home));
        WriteDiscovery(Environment.ProcessId);
        Assert.Equal(_pipeName, PipeClient.ReadLiveDiscovery(_home)?.Pipe);
    }

    [Fact]
    public async Task Call_WithoutApp_SaysHowToStartIt()
    {
        using var client = new PipeClient(_home);
        var ex = await Assert.ThrowsAsync<DevControlException>(() => client.CallAsync("ping"));
        Assert.Contains("--dev --home", ex.Message);
    }

    [Fact]
    public async Task Call_SendsRequest_MatchesId_SurfacesErrors_AndReconnects()
    {
        WriteDiscovery(Environment.ProcessId);
        var server = Serve(sessions: 2, perSession: 2);
        using var client = new PipeClient(_home);

        var result = await client.CallAsync("navigate", new Dictionary<string, object?> { ["page"] = "Settings/General" });
        Assert.Equal("navigate", result.GetProperty("cmd").GetString());
        Assert.Equal("Settings/General", result.GetProperty("args").GetProperty("page").GetString());

        var error = await Assert.ThrowsAsync<DevControlException>(() => client.CallAsync("fail"));
        Assert.Equal("unknown command 'fail'", error.Message);

        // The first session ended after two requests (like an app restart on the same pipe): the client reconnects.
        await _firstSessionClosed.Task.WaitAsync(TimeSpan.FromSeconds(10));
        result = await client.CallAsync("state");
        Assert.Equal("state", result.GetProperty("cmd").GetString());
        Assert.Equal(JsonValueKind.Object, result.GetProperty("args").ValueKind);

        await client.CallAsync("ping");
        await server.WaitAsync(TimeSpan.FromSeconds(10));
    }
}
