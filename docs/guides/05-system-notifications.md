# Guide 05: System notifications

**State:** built on 26-Dec-2026, **hidden**. Design: [NEXT-FEATURES.md, part 5](../NEXT-FEATURES.md#5-system-notifications).

**Open and unverified**
- **A real click** on a message is not tried (the code brings NullWave to the front, on Windows and Linux).
- **Linux:** the message and the click are tested against a stand-in notification service (`LinuxToastSinkTests`); not tried with the real desktop.
- Tried: one real message on Windows from a test program, and one from NullWave in the Windows Sandbox.
- Left as it is: collected messages that Windows refuses come back as one summary; on Linux, a desktop needing more than a second to answer could show a message twice.
- When shown: the paragraph in `GUIDE.md`, `PLANS.md`.

## What it does

A switch in Settings > General, section Notifications, off by default: "Also show as system notifications". When NullWave is not in front: finished activities (imports, scans, lists), a finished single download, updated song details, a downloaded update, a playlist that could not be read, a followed list unread for a week, the streak reminder, and all errors. New songs in a followed list give no message. No message at song changes.

## Where the code is

- `Services/System/ToastService.cs` asks `NotificationRouter.cs` where a message goes
- `Services/System/NativeToastQueue.cs` (`INativeToastSink`), `WindowsToastSink.cs`, `LinuxToastSink.cs`
- `Views/Settings/GeneralTab.axaml` (the card)
- `Helpers/Platform/WinRt.cs` (Windows calls shared with the media controls)
- Tests `ToastServiceTests.cs`, `NativeToastQueueTests.cs`, `NativeToastTextTests.cs`, `NotificationRouterTests.cs`

## Rules and reasons

- At most one message in 10 seconds; the rest is collected ("4 finished, 1 failed").
- No message may be lost: a refused one shows in the window. A message with a button, and every error, always shows in the window too.
- Text sent to the system has no detail text (it can hold paths).
- "In front" means any NullWave window is active.

## Built differently from the plan

- `Offer(title, text, failed, inWindow)`: the queue must know whether the window already shows it.
- The Windows app id is not a constant: the sink asks Windows for the running process's id (installer `velopack.NullWave`, `WindowsAppName` for portable and development; a run with `NULLWAVE_HOME` has none) and looks for the shortcut in `shell:AppsFolder` first, because Windows cannot show messages without one.
- Linux keeps the D-Bus connection open, because GNOME removes an app's messages when it closes.
- `Dispose` sends what is waiting at once.

## Not built

Buttons, covers, sounds, a list of old messages, messages at song changes.
