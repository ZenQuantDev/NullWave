# Guide 05: System notifications

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:subagent-driven-development or superpowers:executing-plans, task by task. Read [the shared rules](README.md) first; they are part of every task.

**Corrections of 26-Dec-2026** (they win over the text below; why: [PLAN-0.7.2.md](../PLAN-0.7.2.md)):

- A collected message that the system refuses 10 s later is handed back and shows in the window.
- A toast with a button always shows in the window too, or the button would be lost.
- Failures are counted apart from what finished.

```csharp
/// <param name="summary">Text for collected messages: how many finished, how many failed.</param>
/// <param name="refused">The system did not take a collected message that the window has not shown.</param>
public sealed class NativeToastQueue(INativeToastSink sink, TimeProvider clock, Func<int, int, string> summary, Action<string, string> refused) : IDisposable
{ public bool Offer(string title, string text, bool failed = false); }
// ToastService: Func<string, string, bool, bool>? Native   (title, text, failed)
```

- Errors always show in the window too, so `refused` is not called when everything collected was an error.
- `Dispose` sends what is waiting at once, not after 10 s.
- `Toast_Native_Failed`: "{0} failed" / "Ошибок: {0}"; with both: "4 finished, 1 failed".

**Built on 26-Dec-2026, hidden. What differs from the text below:**

- `NativeToastQueue.Offer(title, text, failed, inWindow)` and `ToastService.Native` (title, text, failed, inWindow): the queue has to know whether the window shows a message already, or a refused one would come twice or not at all.
- The app id is not a constant. `WindowsToastSink` asks Windows for the id of the running process: the installer's start code sets `velopack.NullWave`, `WindowsAppName` the portable and development ones, a run with `NULLWAVE_HOME` has none.
- Before sending, it looks for the shortcut in `shell:AppsFolder`. The setting alone does not help: Windows answers "Element not found" for an app without a shortcut and also for one that never sent a message.
- Shown for: every running activity that ends (imports, scans, lists), a finished single download, updated song details, a downloaded update, a playlist that could not be read, a followed list that could not be read for a week, the streak reminder, and all errors.
- Not shown for new songs in a followed list: those have no message at all, only their place on the page.
- Linux: the D-Bus connection stays open, because GNOME takes the messages of an app away when its connection closes. **Written and compiled, not tried on Linux.**
- **A click** brings NullWave to the front (added 26-Dec-2026); **open for the owner:** try it with a real message. When it is shown to everyone, add the paragraph in `GUIDE.md`.

**Goal:** A message from Windows or Linux when something finished or failed while NullWave was not in front.

**Architecture:** `ToastService` stays the only place that shows messages. It asks `NotificationRouter.Decide` (built, tested, unused) where a message goes. A small queue in front of an `INativeToastSink` limits how many leave the app.

**Tech Stack:** WinRT through raw calls (as `SmtcMediaControls`), D-Bus through `Tmds.DBus.Protocol`. No new package.

**Spec:** [NEXT-FEATURES.md, part 5](../NEXT-FEATURES.md#5-system-notifications). **Default until the owner answers:** no message at song changes.

## Constraints of this feature

- One switch, off by default: "Also show as system notifications".
- Only results that took a while, errors, and the streak reminder. Never progress, never short notes such as "Link copied".
- At most one message in 10 seconds.
- If the system refuses a message, it shows in the window instead. No message may be lost.

## Review Focus

1. The system's message fails (no shortcut, notifications off): the toast must appear in the window. (Task 3)
2. A download of 200 songs ends in one minute: not 200 messages. (Task 2)
3. An error with `&`, `<` or quotes in it: the Windows message is XML. (Task 4)
4. "Not in front" with a second window (Settings, Profile) in front: that is still NullWave. (Task 3)
5. A run with `NULLWAVE_HOME` has no Start menu shortcut: no error, only the toast in the window. (Task 4)

## First step: does a click reach the running app?

- [ ] A throwaway program (in the scratchpad, not in the repository) shows one toast with the id of `WindowsAppName` (`NullWave.Dev`), and one with the id of the installed app.

| Question | Where |
|---|---|
| Does the message appear, with the logo and "NullWave"? | installed, portable, development run |
| What does a click do while the program runs? | nothing, a second start, or an event |
| What does a click do an hour later, from the notification centre? | the same three |
| Does a `launch="nullwave://show"` with `activationType="protocol"` start `Program.cs` with that link? | installed only: the link is registered only there |

**Decision after it:** if a click starts the program again, `SingleInstancePipe` already brings the open window to the front and nothing more is needed. If a click does nothing, version 1 only shows messages; say so in `GUIDE.md`. A COM class for clicks is not built.

---

### Task 1: The Windows calls move into a shared file

**Files:** Create `Helpers/Platform/WinRt.cs`; Modify `Services/System/SmtcMediaControls.cs`

- [ ] **Step 1:** Move `Slot`, `Check`, `Release`, `QueryInterface`, `Call`, `SetInt`, `SetPtr`, `SetLong`, `SetBool`, `GetPtr`, `SetString`, `ActivationFactory`, `ActivateInstance` and the imports `WindowsCreateString`, `WindowsDeleteString`, `RoGetActivationFactory`, `RoActivateInstance` into `internal static unsafe class WinRt`, unchanged. `Handler` and `AddHandler` stay: only the media controls use them.
- [ ] **Step 2:** Build, run all tests, then play a song on Windows and use the media keys and the volume overlay. Expected: as before. This task changes nothing the user can see.

---

### Task 2: One message in ten seconds

**Files:** Create `Services/System/NativeToastQueue.cs`; Test `tests/NullWave.Tests/NativeToastQueueTests.cs`

**Interfaces, produced:**

```csharp
public interface INativeToastSink
{
    /// <summary>False when the system did not take it; the caller then shows it in the window.</summary>
    bool Show(string title, string text);
}
/// <summary>The first message goes out at once; what comes in the next 10 seconds is collected into one.</summary>
public sealed class NativeToastQueue(INativeToastSink sink, TimeProvider clock, Func<int, string> summary) : IDisposable
{
    public bool Offer(string title, string text);
}
```

- [ ] **Step 1: Failing tests** (a sink that records, `FakeTimeProvider`)

```csharp
[Fact] public void Many_results_become_two_messages()
{
    for (var i = 0; i < 5; i++) Assert.True(_queue.Offer("Download", $"Song {i}"));
    Assert.Equal(["Song 0"], _sink.Texts);
    _clock.Advance(TimeSpan.FromSeconds(10));
    Assert.Equal(["Song 0", "4 finished"], _sink.Texts);
}

[Fact] public void A_single_late_message_keeps_its_own_text()
{
    _queue.Offer("A", "one"); _queue.Offer("B", "two");
    _clock.Advance(TimeSpan.FromSeconds(10));
    Assert.Equal(["one", "two"], _sink.Texts);
}

[Fact] public void A_refused_message_is_told_to_the_caller()
{
    _sink.Accepts = false;
    Assert.False(_queue.Offer("A", "one"));
}
```

- [ ] **Step 2:** `--filter "FullyQualifiedName~NativeToastQueueTests"`. Expected: build error. **Step 3:** Implement with `clock.CreateTimer`. After the collected message a new 10 seconds begin. **Step 4:** 3 passed.

---

### Task 3: `ToastService` asks the router

**Files:** Modify `Services/System/ToastService.cs` (`Show`, `CompleteLiveActivity`, `ResetForTests`), `Models/Settings/Preferences.cs`, `ViewModels/Shell/MainViewModel.Integration.cs` (where `IsTypeEnabled` is set), the caller of the streak reminder; Test `tests/NullWave.Tests/ToastServiceTests.cs`

**Interfaces, produced on `ToastService`:** `Func<string, string, bool>? Native { get; set; }` (title, text; null = not available), `Func<bool> NativeEnabled`, `Func<bool> AppFocused` (default true). `Show` gets a last optional parameter `bool important = false`. `Preferences.SystemNotifications` (`bool`, false).

- [ ] **Step 1: Failing tests**

| Test | Checks |
|---|---|
| `In_front_nothing_goes_to_the_system` | focused, switch on, `CompleteLiveActivity`: 0 native, 1 in the window |
| `A_finished_import_goes_to_the_system_when_not_in_front` | 1 native; the live toast is dismissed in the window |
| `An_error_goes_to_both` | 1 native, 1 in the window |
| `A_short_note_stays_in_the_window` | `Show("Link copied")`, not focused: 0 native, 1 in the window |
| `A_muted_kind_goes_nowhere` | `IsTypeEnabled` false: 0 and 0 |
| `A_refused_message_shows_in_the_window` | `Native` returns false: 1 in the window |
| `Off_or_hidden_changes_nothing` | switch off, and `ShowFutureFeatures` false: 0 native |

- [ ] **Step 2: Implement.** `important` is true for the streak reminder; `CompleteLiveActivity` and errors are important by themselves. Call `Decide(type, IsTypeEnabled(type), NativeEnabled() && isImportant, AppFocused())`. Text for the system: title and message, never `DetailedMessage` (it can hold paths). `AppFocused` = any window of the app `IsActive`; it must be read on the UI thread, so do it inside the existing `RunOnUiThread`.
- [ ] **Step 3:** `--filter "FullyQualifiedName~Toast|FullyQualifiedName~NotificationRouter"`. Expected: all pass, the old ones unchanged.

---

### Task 4: Windows and Linux

**Files:** Create `Services/System/WindowsToastSink.cs`, `Services/System/LinuxToastSink.cs`; Test `tests/NullWave.Tests/NativeToastTextTests.cs`

- [ ] **Step 1: Failing test** for the XML, which is the part that can be tested:

```csharp
[Fact] public void The_text_cannot_break_out_of_the_xml()
{
    var xml = WindowsToastSink.Xml("A & B", "<b>\"x\"</b>");
    var texts = System.Xml.Linq.XDocument.Parse(xml).Descendants("text").Select(t => t.Value);
    Assert.Equal(["A & B", "<b>\"x\"</b>"], texts);
}
```

Texts are cut at 200 characters, without half an emoji (`FileNamer` shows how); characters XML forbids are removed.

- [ ] **Step 2: Windows.** `Windows.Data.Xml.Dom.XmlDocument` with `LoadXml`, `ToastNotificationManager.CreateToastNotifierWithId(appId)`, `ToastNotification`, `Show`. App id: from `WindowsAppName` for portable and development, the installer's own id otherwise (look it up in the installed shortcut during the first step and write it into the code as a constant). Every failure is caught, logged once and returns false.
- [ ] **Step 3: Linux.** `org.freedesktop.Notifications.Notify` with app name, icon `nullwave`, title, text, no buttons; call as in `KeepAwake.InhibitMessage`. The text is markup there: escape `&`, `<`, `>`. No desktop service: false.
- [ ] **Step 4:** By hand: Windows installed and portable, GNOME, KDE.

---

### Task 5: The switch, documents, full check

- [ ] Card in Settings > Notifications under the three switches:

| Key | English | Russian |
|---|---|---|
| `Settings_Notifications_System_Title` | Also show as system notifications | Показывать и как системные уведомления |
| `Settings_Notifications_System_Desc` | When NullWave is not in front: finished downloads and imports, and errors. | Когда NullWave не на переднем плане: завершённые загрузки и импорт, ошибки. |
| `Toast_Native_Summary` | {0} finished | Завершено: {0} |

"Test notification" waits 3 seconds when the switch is on, so the user can click another window.

- [ ] `PLANS.md` and the comment on `NotificationRouter` ("not wired in yet") change. `GUIDE.md`: one paragraph.
- [ ] [The checks at the end](README.md#checks-at-the-end-of-every-feature). Proposed commit: `feat: system notifications for finished work, off by default`

## Not in this plan

Buttons in system messages, covers, sounds, a list of old messages, messages at song changes, a COM class for clicks.
