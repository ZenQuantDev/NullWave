using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using NullWave.Services.SmartSorting;
using Xunit;

namespace NullWave.Tests;

// Changes a static timeout, so it must not run alongside other AI tests.
[Collection("Database")]
public sealed class AIRankTimeoutTests : IDisposable
{
    private readonly TimeSpan _previousTimeout = LocalAIService.RankTimeout;

    public void Dispose() => LocalAIService.RankTimeout = _previousTimeout;

    // Answers ping and the model list, but never answers a generate request: a hung backend.
    private sealed class HungBackend : IMoodProvider
    {
        public ProviderDescriptor Descriptor { get; } = new("hung", ProviderKind.Mood, "Hung");
        public string Id => "hung";
        public string Name => "Hung";
        public string Description => "hung";
        public PluginState State { get; set; } = PluginState.Available;
        public bool IsEnabled { get; set; } = true;
        public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default) => Task.FromResult(true);
        public Task ShutdownAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task<bool> PingAsync(CancellationToken ct = default) => Task.FromResult(true);
        public Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<string>>(new[] { "qwen2.5:3b" });
        public Task<bool> PullModelAsync(string model, IProgress<double>? progress = null, CancellationToken ct = default) => Task.FromResult(true);
        public Task UnloadModelAsync(string model, CancellationToken ct = default) => Task.CompletedTask;
        public async Task<string?> GenerateAsync(ModelRequest request, CancellationToken ct = default)
        {
            await Task.Delay(Timeout.Infinite, ct);
            return null;
        }
    }

    [Fact]
    public async Task Hung_backend_falls_back_to_keyword_ranking_instead_of_waiting_forever()
    {
        LocalAIService.RankTimeout = TimeSpan.FromSeconds(1);
        var backend = new HungBackend();
        using var ai = new LocalAIService(() => backend);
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
        Assert.True(ai.IsReachable); // a slow answer is not "the backend is gone"
    }
}
