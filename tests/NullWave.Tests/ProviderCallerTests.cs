using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;
using NullWave.Services.Plugins;
using Xunit;

namespace NullWave.Tests;

public class ProviderCallerTests
{
    private sealed class Stub : IPlugin
    {
        public string Id => "stub";
        public string Name => "Stub";
        public string Description => "stub";
        public PluginState State { get; set; } = PluginState.Available;
        public bool IsEnabled { get; set; } = true;
        public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default) => Task.FromResult(true);
        public Task ShutdownAsync(CancellationToken ct = default) => Task.CompletedTask;
    }

    [Fact]
    public async Task Failed_calls_are_counted_so_bulk_jobs_can_tell_down_from_unknown()
    {
        var before = ProviderCaller.Failures;
        await ProviderCaller.CallAsync<string>(new Stub(), _ => throw new InvalidOperationException("boom"));
        await ProviderCaller.CallAsync<string>(new Stub(), _ => throw new RequestsPausedException("paused"));
        Assert.Equal(before + 2, ProviderCaller.Failures);

        await ProviderCaller.CallAsync<string>(new Stub(), _ => Task.FromResult<string?>("ok"));
        Assert.Equal(before + 2, ProviderCaller.Failures);
    }

    [Fact]
    public async Task A_throwing_provider_returns_null()
    {
        var result = await ProviderCaller.CallAsync<string>(new Stub(), _ => throw new InvalidOperationException("boom"));
        Assert.Null(result);
    }

    [Fact]
    public async Task A_provider_that_ignores_its_token_returns_the_fallback_within_the_timeout()
    {
        var clock = Stopwatch.StartNew();
        var result = await ProviderCaller.CallAsync(new Stub(), _ => new TaskCompletionSource<bool>().Task,
            fallback: false, timeout: TimeSpan.FromMilliseconds(200));

        Assert.False(result);
        Assert.True(clock.ElapsedMilliseconds < 3000, $"Took {clock.ElapsedMilliseconds} ms");
    }

    [Fact]
    public async Task A_provider_that_honours_the_timeout_token_returns_null()
    {
        var result = await ProviderCaller.CallAsync<string>(new Stub(), async t =>
        {
            await Task.Delay(Timeout.Infinite, t);
            return "never";
        }, TimeSpan.FromMilliseconds(100));

        Assert.Null(result);
    }

    [Fact]
    public async Task Cancelling_the_caller_token_still_throws()
    {
        using var cts = new CancellationTokenSource();
        var call = ProviderCaller.CallAsync<string>(new Stub(), async t =>
        {
            await Task.Delay(Timeout.Infinite, t);
            return "never";
        }, TimeSpan.FromSeconds(30), cts.Token);
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);
    }

    [Fact]
    public async Task A_provider_that_blocks_does_not_block_the_caller()
    {
        using var release = new ManualResetEventSlim(false);
        var call = ProviderCaller.CallAsync<string>(new Stub(), _ =>
        {
            release.Wait(TimeSpan.FromSeconds(5));
            return Task.FromResult<string?>("ok");
        });

        Assert.False(call.IsCompleted, "The provider's blocking work ran on the caller's thread");
        release.Set();
        Assert.Equal("ok", await call);
    }

    [Fact]
    public async Task A_normal_answer_passes_through()
    {
        Assert.Equal("ok", await ProviderCaller.CallAsync<string>(new Stub(), _ => Task.FromResult<string?>("ok")));
    }
}
