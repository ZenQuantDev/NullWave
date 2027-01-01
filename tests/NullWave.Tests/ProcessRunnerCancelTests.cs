using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using Xunit;

namespace NullWave.Tests;

/// <summary>Cancelling a download must stop the child process, not leave it running.</summary>
public class ProcessRunnerCancelTests
{
    [Fact]
    public async Task Cancel_stops_a_long_running_process_quickly()
    {
        var (exe, args) = OperatingSystem.IsWindows()
            ? ("ping", new[] { "-n", "30", "127.0.0.1" })
            : ("sleep", new[] { "30" });
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
        var clock = Stopwatch.StartNew();

        var result = await ProcessRunner.RunWithStreamingAsync(exe, args, ct: cts.Token);

        Assert.True(result.Canceled);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), $"took {clock.Elapsed}");
    }

    [Fact]
    public async Task Many_running_helpers_do_not_hold_up_the_rest_of_the_app()
    {
        var (exe, args) = OperatingSystem.IsWindows()
            ? ("ping", new[] { "-n", "30", "127.0.0.1" })
            : ("sleep", new[] { "30" });
        using var cts = new CancellationTokenSource();
        var helpers = new Task[Environment.ProcessorCount * 2];
        for (var i = 0; i < helpers.Length; i++) helpers[i] = ProcessRunner.RunWithStreamingAsync(exe, args, ct: cts.Token);
        try
        {
            var ran = new TaskCompletionSource();
            var clock = Stopwatch.StartNew();
            ThreadPool.QueueUserWorkItem(_ => ran.SetResult());
            await ran.Task;
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(3), $"other work waited {clock.Elapsed}");
        }
        finally
        {
            cts.Cancel();
            await Task.WhenAll(helpers);
        }
    }
}
