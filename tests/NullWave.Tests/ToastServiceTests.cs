using System;
using System.Linq;
using System.Threading.Tasks;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public class ToastServiceTests : IDisposable
{
    public ToastServiceTests()
    {
        // Ensure a completely clean slate before every test
        ToastService.Instance.ResetForTests();
    }

    public void Dispose()
    {
        // Clean up after the test to prevent state bleeding into the next test
        ToastService.Instance.ResetForTests();
    }

    [Fact]
    public void A_muted_kind_does_not_show_but_errors_and_high_priority_always_do()
    {
        ToastService.Instance.IsTypeEnabled = _ => false;

        ToastService.Instance.Show("info", ToastType.Info);
        ToastService.Instance.Show("done", ToastType.Success);
        Assert.Empty(ToastService.Instance.ActiveToasts);

        ToastService.Instance.Show("boom", ToastType.Error);
        ToastService.Instance.Show("test", ToastType.Info, priority: ToastPriority.High);
        Assert.Equal(["boom", "test"], ToastService.Instance.ActiveToasts.Select(t => t.Message));
    }

    [Fact]
    public void UpdateLiveActivity_with_title_updates_the_title()
    {
        var toast = ToastService.Instance.StartLiveActivity("Working", "step 1", scope: "unit-title-1");

        ToastService.Instance.UpdateLiveActivity(toast, "step 2", title: "Still working");

        Assert.Equal("Still working", toast.Title);
        Assert.Equal("step 2", toast.Message);
    }

    [Fact]
    public void StartLiveActivity_reuses_scoped_activity_and_updates_its_title()
    {
        var first  = ToastService.Instance.StartLiveActivity("Old title", "old", scope: "unit-title-2");
        var second = ToastService.Instance.StartLiveActivity("New title", "new", scope: "unit-title-2");

        Assert.Same(first, second);
        Assert.Equal("New title", second.Title);
        Assert.Equal("new", second.Message);
    }

    [Fact]
    public void CompleteLiveActivity_sets_final_message_type_and_progress()
    {
        var toast = ToastService.Instance.StartLiveActivity("Working", "step 1", scope: "unit-title-3");

        ToastService.Instance.CompleteLiveActivity(toast, "All done", finalType: ToastType.Success);

        Assert.Equal("All done", toast.Message);
        Assert.Equal(ToastType.Success, toast.Type);
        Assert.True(toast.IsCompleted);
        Assert.False(toast.IsIndeterminate);
        Assert.Equal(100, toast.ProgressValue);
    }

    [Fact]
    public async Task A_running_activity_does_not_vanish_after_the_pointer_leaves_or_after_the_run_before_it()
    {
        var toast = ToastService.Instance.StartLiveActivity("Working", "step 1", scope: "unit-live");
        ToastService.Instance.ResumeAutoDismiss(toast, ms: 20);
        await Task.Delay(100);
        Assert.False(toast.IsDismissing);

        ToastService.Instance.CompleteLiveActivity(toast, "Done", lingerMs: 60);
        Assert.Same(toast, ToastService.Instance.StartLiveActivity("Working", "again", scope: "unit-live"));
        await Task.Delay(150);
        Assert.False(toast.IsDismissing);
        Assert.False(toast.IsCompleted);
    }

    [Fact]
    public void Show_with_scope_reuses_existing_toast_and_updates_title()
    {
        var toast = ToastService.Instance.Show("first", ToastType.Info, scope: "unit-title-4");
        var again = ToastService.Instance.Show("second", ToastType.Warning, title: "Renamed", scope: "unit-title-4");

        Assert.Same(toast, again);
        Assert.Equal("Renamed", again.Title);
        Assert.Equal("second", again.Message);
    }

    [Fact]
    public void Showing_toasts_from_several_threads_does_not_break_the_list()
    {
        // Mood Mix starts from a background thread while other toasts come and go.
        System.Threading.Tasks.Parallel.For(0, 400, i =>
        {
            ToastService.Instance.Show("text", ToastType.Info, scope: "unit-thread-" + i);
            ToastService.Instance.StartLiveActivity("Working", "text", scope: "unit-live-" + i % 3);
        });
    }
}
