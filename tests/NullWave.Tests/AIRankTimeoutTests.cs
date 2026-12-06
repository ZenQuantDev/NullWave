using System;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Models;
using NullWave.Services.SmartSorting;
using Xunit;

namespace NullWave.Tests;

// Changes OLLAMA_HOST and a static timeout, so it must not run alongside other AI tests.
[Collection("Database")]
public sealed class AIRankTimeoutTests : IDisposable
{
    private readonly TcpListener _fakeOllama = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly TimeSpan _previousTimeout = LocalAIService.RankTimeout;

    public AIRankTimeoutTests()
    {
        _fakeOllama.Start();
        _ = ServeAsync();
    }

    public void Dispose()
    {
        _stop.Cancel();
        _fakeOllama.Stop();
        LocalAIService.RankTimeout = _previousTimeout;
        Environment.SetEnvironmentVariable("OLLAMA_HOST", null);
    }

    // Answers the model list, but never answers a generate request: a hung Ollama.
    private async Task ServeAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await _fakeOllama.AcceptTcpClientAsync(_stop.Token); }
            catch { return; }
            _ = Task.Run(async () =>
            {
                using var c = client;
                var stream = c.GetStream();
                var buffer = new byte[8192];
                var read = await stream.ReadAsync(buffer, _stop.Token);
                var request = Encoding.ASCII.GetString(buffer, 0, read);
                if (request.StartsWith("GET /api/tags", StringComparison.Ordinal))
                {
                    const string body = "{\"models\":[{\"name\":\"qwen2.5:3b\"}]}";
                    var response = $"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n{body}";
                    await stream.WriteAsync(Encoding.ASCII.GetBytes(response), _stop.Token);
                    return;
                }
                try { await Task.Delay(Timeout.Infinite, _stop.Token); } catch { }
            });
        }
    }

    [Fact]
    public async Task Hung_Ollama_falls_back_to_keyword_ranking_instead_of_waiting_forever()
    {
        var port = ((IPEndPoint)_fakeOllama.LocalEndpoint).Port;
        Environment.SetEnvironmentVariable("OLLAMA_HOST", $"http://127.0.0.1:{port}");
        LocalAIService.RankTimeout = TimeSpan.FromSeconds(1);
        using var ai = new LocalAIService();
        var tracks = new[]
        {
            new Track { Title = "Rainy Day", Artist = "A" },
            new Track { Title = "Sunny Song", Artist = "B" },
        };

        var clock = Stopwatch.StartNew();
        var first = ai.RankTracksForMoodAsync("calm", "rain", 12, tracks, 2);
        Assert.Same(first, await Task.WhenAny(first, Task.Delay(TimeSpan.FromSeconds(15))));
        await first; // keyword fallback, no exception

        // The AI slot was given back: a second request is not stuck behind the first.
        var second = ai.RankTracksForMoodAsync("calm", "rain", 12, tracks, 2);
        Assert.Same(second, await Task.WhenAny(second, Task.Delay(TimeSpan.FromSeconds(15))));
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(20));
        Assert.True(ai.IsReachable); // a slow answer is not "Ollama is gone"
    }
}
