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

    // What went to the system: (text, failed, also in the window).
    private readonly System.Collections.Generic.List<(string Text, bool Failed, bool InWindow)> _native = [];

    private void SystemMessages(bool accepts = true, bool on = true, bool focused = false)
    {
        ToastService.Instance.NativeEnabled = () => on;
        ToastService.Instance.AppFocused = () => focused;
        ToastService.Instance.Native = (_, text, failed, inWindow) => { if (accepts) _native.Add((text, failed, inWindow)); return accepts; };
    }

    private static string[] InWindow => ToastService.Instance.ActiveToasts.Where(t => !t.IsDismissing).Select(t => t.Message).ToArray();

    // The owner started in Russian, switched to English during a playlist download, and its message came with the Russian title.
    [Fact]
    public Task A_message_from_before_a_language_switch_ends_in_the_new_language() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var l = LocalizationService.Instance;
        l.SetLanguage("ru-RU");
        try
        {
            string? title = null;
            SystemMessages();
            ToastService.Instance.Native = (t, _, _, _) => { title = t; return true; };
            var activity = ToastService.Instance.StartLiveActivity(l["Toast_Batch_Title"], "1/2");
            var named = ToastService.Instance.StartLiveActivity("Моё имя", "1/2"); // not one of ours: stays
            l.SetLanguage("en-US");
            ToastService.Instance.CompleteLiveActivity(activity, "2");
            Assert.Equal("Downloading playlist", title);
            Assert.Equal("Моё имя", named.Title);
        }
        finally { l.SetLanguage("en-US"); }
    }, System.Threading.CancellationToken.None);

    [Fact]
    public void In_front_nothing_goes_to_the_system()
    {
        SystemMessages(focused: true);
        ToastService.Instance.CompleteLiveActivity(ToastService.Instance.StartLiveActivity("Import", "1/2"), "done");
        Assert.Empty(_native);
        Assert.Equal(["done"], InWindow);
    }

    [Fact]
    public void A_finished_import_goes_to_the_system_when_not_in_front()
    {
        SystemMessages();
        ToastService.Instance.CompleteLiveActivity(ToastService.Instance.StartLiveActivity("Import", "1/2"), "done");
        Assert.Equal([("done", false, false)], _native);
        Assert.Empty(InWindow);
    }

    [Fact]
    public void An_error_goes_to_both()
    {
        SystemMessages();
        ToastService.Instance.Show("boom", ToastType.Error);
        Assert.Equal([("boom", true, true)], _native);
        Assert.Equal(["boom"], InWindow);
    }

    [Fact]
    public void A_short_note_stays_in_the_window()
    {
        SystemMessages();
        ToastService.Instance.Show("Link copied");
        Assert.Empty(_native);
        Assert.Equal(["Link copied"], InWindow);
    }

    [Fact]
    public void An_important_message_replaces_the_one_of_its_scope()
    {
        SystemMessages();
        ToastService.Instance.Show("still downloading", scope: "download");
        ToastService.Instance.Show("downloaded", ToastType.Success, scope: "download", important: true);
        Assert.Equal([("downloaded", false, false)], _native);
        Assert.Empty(InWindow);
    }

    [Fact]
    public void A_muted_kind_goes_nowhere()
    {
        SystemMessages();
        ToastService.Instance.IsTypeEnabled = _ => false;
        ToastService.Instance.Show("done", ToastType.Success, important: true);
        Assert.Empty(_native);
        Assert.Empty(InWindow);
    }

    [Fact]
    public void A_refused_message_shows_in_the_window()
    {
        SystemMessages(accepts: false);
        ToastService.Instance.CompleteLiveActivity(ToastService.Instance.StartLiveActivity("Import", "1/2"), "done");
        ToastService.Instance.Show("saved", ToastType.Success, important: true);
        Assert.Equal(["done", "saved"], InWindow);
    }

    [Fact]
    public void Switched_off_changes_nothing()
    {
        SystemMessages(on: false);
        ToastService.Instance.CompleteLiveActivity(ToastService.Instance.StartLiveActivity("Import", "1/2"), "done");
        ToastService.Instance.Show("boom", ToastType.Error);
        Assert.Empty(_native);
        Assert.Equal(["done", "boom"], InWindow);
    }

    [Fact]
    public void A_toast_with_a_button_also_shows_in_the_window()
    {
        SystemMessages();
        ToastService.Instance.CompleteLiveActivity(ToastService.Instance.StartLiveActivity("Import", "1/2"), "done", actionText: "Follow", actionCallback: () => { });
        Assert.Equal([("done", false, true)], _native);
        Assert.Equal(["done"], InWindow);
    }

    [Fact]
    public void Paths_in_the_details_never_leave_the_app()
    {
        SystemMessages();
        ToastService.Instance.Show("boom", ToastType.Error, detailedMessage: "C:/Users/me/secret.mp3");
        Assert.DoesNotContain("secret", _native[0].Text);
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

        ToastService.Instance.CompleteLiveActivity(toast, "Done");
        ToastService.Instance.ResumeAutoDismiss(toast, ms: 60);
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
    public void A_longer_text_stays_longer_and_a_short_one_as_long_as_asked()
    {
        Assert.Equal(4000, ToastService.Instance.Show("Saved", title: "Done").DurationMs);
        Assert.Equal(12_000, ToastService.Instance.Show(new string('a', 196), title: "Info").DurationMs);
        Assert.Equal(15_000, ToastService.Instance.Show("Saved", title: "Done", durationMs: 15_000, scope: "x").DurationMs);
    }

    [Fact]
    public async Task An_error_stays_until_it_is_closed()
    {
        var error = ToastService.Instance.Show("boom", ToastType.Error, scope: "s");
        ToastService.Instance.ResumeAutoDismiss(error, ms: 20); // the pointer was over it
        await Task.Delay(100);
        Assert.False(error.IsDismissing);

        ToastService.Instance.Show("worked now", ToastType.Success, scope: "s"); // it is no error any more
        ToastService.Instance.ResumeAutoDismiss(error, ms: 20);
        await Task.Delay(150);
        Assert.True(error.IsDismissing);
    }

    [Fact]
    public void Only_the_two_newest_errors_stay_so_that_other_messages_still_get_a_place()
    {
        var errors = Enumerable.Range(0, 4).Select(i => ToastService.Instance.Show("boom " + i, ToastType.Error)).ToList();
        Assert.Equal([true, true, false, false], errors.Select(ToastService.Instance.IsCountingDown));
    }

    [Fact]
    public void The_same_message_again_counts_instead_of_stacking()
    {
        for (var i = 0; i < 3; i++) ToastService.Instance.Show("boom", ToastType.Error);
        ToastService.Instance.Show("boom", ToastType.Warning); // another kind is another message
        Assert.Equal([3, 1], ToastService.Instance.ActiveToasts.Select(t => t.Count));
        Assert.Equal("×3", ToastService.Instance.ActiveToasts[0].CountText);
        Assert.Equal("", ToastService.Instance.ActiveToasts[1].CountText);

        var scoped = ToastService.Instance.Show("not found", scope: "s");
        ToastService.Instance.Show("not found", scope: "s");
        Assert.Equal(2, scoped.Count);
        ToastService.Instance.Show("found", scope: "s");
        Assert.Equal(1, scoped.Count);
    }

    [Fact]
    public void A_repeat_of_a_waiting_message_counts_there()
    {
        for (var i = 0; i < ToastService.MaxVisibleToasts; i++) ToastService.Instance.Show("text " + i);
        var waiting = ToastService.Instance.Show("later");
        Assert.Same(waiting, ToastService.Instance.Show("later"));
        Assert.Equal(2, waiting.Count);
        Assert.False(ToastService.Instance.IsCountingDown(waiting)); // or it would be gone before it is shown
    }

    [Fact]
    public void Messages_with_a_button_are_never_merged()
    {
        // Two Undo buttons undo two different things.
        ToastService.Instance.Show("Removed", actionText: "Undo", actionCallback: () => { });
        ToastService.Instance.Show("Removed", actionText: "Undo", actionCallback: () => { });
        Assert.Equal(2, ToastService.Instance.ActiveToasts.Count);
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
