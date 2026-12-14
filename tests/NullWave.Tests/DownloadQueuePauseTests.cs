using System;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class DownloadQueuePauseTests
{
    private static DownloadService Service() => new(null!, null!, null!);   // the gate does not touch them

    [Fact]
    public async Task An_unpaused_queue_hands_out_a_slot_at_once()
        => await Service().WaitForSlotAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(2));

    [Fact]
    public async Task A_paused_queue_holds_a_new_download_until_resumed()
    {
        var s = Service();
        s.PauseQueue();
        Assert.True(s.QueuePaused);

        var wait = s.WaitForSlotAsync(CancellationToken.None);
        await Task.Delay(150);
        Assert.False(wait.IsCompleted);

        s.ResumeQueue();
        await wait.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.False(s.QueuePaused);
    }

    [Fact]
    public async Task Cancelling_while_paused_ends_the_wait_and_pausing_twice_changes_nothing()
    {
        var s = Service();
        s.PauseQueue(); s.PauseQueue();
        using var cts = new CancellationTokenSource();
        var wait = s.WaitForSlotAsync(cts.Token);
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => wait);
        s.ResumeQueue(); s.ResumeQueue();   // resuming an unpaused queue is harmless
        Assert.False(s.QueuePaused);
    }
}
