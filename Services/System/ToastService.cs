using System;
using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using NullWave.Models;

namespace NullWave.Services;

/// <summary>
/// Central notification hub.
/// Features: single-host routing (MainWindow vs SettingsWindow), scope grouping,
/// hover-pause, dismiss-all, hard cap of 4 visible toasts with an 8-deep overflow
/// queue (no silent drops), and High priority that is never evicted.
/// </summary>
public class ToastService : INotifyPropertyChanged
{
    public static ToastService Instance { get; } = new();

    public ObservableCollection<LiveNotification> ActiveToasts { get; } = new();
    // UI bridge for XAML that binds via ActiveNotifications
    public ObservableCollection<LiveNotification> ActiveNotifications => ActiveToasts;

    /// <summary>Says whether a kind of toast may appear; set from the notification settings. Errors and High priority always pass.</summary>
    public Func<ToastType, bool> IsTypeEnabled { get; set; } = _ => true;

    /// <summary>Hands a message to the operating system: title, text, failed, also shown in the window. False when the system does not take it. Null: not available.</summary>
    public Func<string, string, bool, bool, bool>? Native { get; set; }
    /// <summary>The user wants system notifications.</summary>
    public Func<bool> NativeEnabled { get; set; } = () => false;
    /// <summary>The user is looking at NullWave (any of its windows). Asked on the UI thread.</summary>
    public Func<bool> AppFocused { get; set; } = () => true;

    public const int MaxVisibleToasts = 4;
    public const int MaxQueuedToasts = 8;
    /// <summary>Errors stay until they are closed, but only the newest: with more of them no other message would find a place.</summary>
    private const int MaxStayingErrors = 2;

    private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _timers = new();
    // Shown toasts change on the UI thread, but Show and StartLiveActivity search them from any thread (Mood Mix, downloads).
    private readonly object _toastsLock = new();
    private readonly Queue<LiveNotification> _overflow = new();
    private readonly object _overflowLock = new();

    //  Single-host routing: only ONE window renders toasts at a time
    private bool _settingsHostActive;
    public bool SettingsHostActive
    {
        get => _settingsHostActive;
        set
        {
            if (_settingsHostActive != value)
            {
                _settingsHostActive = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Called by SettingsWindow on Opened/Closed.</summary>
    public void SetActiveHost(bool settingsWindowActive) => SettingsHostActive = settingsWindowActive;

    //  Dismiss-all pill
    public bool ShowDismissAll => ActiveToasts.Count > 2;
    public bool HasActiveNotifications => ActiveToasts.Count > 0;
    public RelayCommand DismissAllCommand { get; }

    private ToastService()
    {
        DismissAllCommand = new RelayCommand(() =>
        {
            foreach (var t in ActiveToasts.ToList()) Dismiss(t);
            lock (_overflowLock) _overflow.Clear();
        });
        ActiveToasts.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(ShowDismissAll));
            OnPropertyChanged(nameof(HasActiveNotifications));
        };
        LocalizationService.Instance.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(LocalizationService.Version)) RunOnUiThread(RetranslateTitles); };
    }

    /// <summary>A download that began before a language switch must not end with a message in the old language.</summary>
    private void RetranslateTitles()
    {
        List<LiveNotification> all;
        lock (_toastsLock) all = [.. ActiveToasts];
        lock (_overflowLock) all.AddRange(_overflow);
        foreach (var n in all) n.Title = LocalizationService.Instance.Retranslate(n.Title);
    }

    //  Test hooks (InternalsVisibleTo NullWave.Tests)
    internal void ResetForTests()
    {
        foreach (var cts in _timers.Values) cts.Cancel();
        _timers.Clear();
        lock (_overflowLock) _overflow.Clear();
        lock (_toastsLock) ActiveToasts.Clear();
        IsTypeEnabled = _ => true;
        Native = null;
        NativeEnabled = () => false;
        AppFocused = () => true;
    }

    //  Live activity (scope = reuse existing instead of stacking)
    /// <summary>Shows a toast that stays and can be updated (a download, a scan). With a scope, an existing activity of that scope is reused instead of stacking a second one.</summary>
    public LiveNotification StartLiveActivity(string title, string initialMessage, bool isIndeterminate = true, string? scope = null)
    {
        if (scope != null)
        {
            var existing = Find(t => t.IsLiveActivity && t.Scope == scope && !t.IsDismissing);
            if (existing != null)
            {
                // It may be the finished toast of the last run: stop its countdown and make it a running one again.
                if (_timers.TryRemove(existing.Id, out var old)) old.Cancel();
                RunOnUiThread(() =>
                {
                    existing.IsCompleted = false;
                    existing.Type = ToastType.Info;
                    existing.ShowActionButton = false;
                    existing.ActionCommand = null;
                });
                UpdateLiveActivity(existing, initialMessage, 0, isIndeterminate, title); // FIX: forward title
                return existing;
            }
        }

        var notification = new LiveNotification
        {
            Title = title,
            Message = initialMessage,
            Scope = scope ?? "Main",
            Type = ToastType.Info,
            IsLiveActivity = true,
            ShowProgressBar = true,
            IsIndeterminate = isIndeterminate,
            ProgressValue = 0,
            DurationMs = 60_000 // only used if it ever has to wait in the overflow queue
        };
        AddToast(notification);
        return notification;
    }

    /// <summary>Changes the text or progress of a running activity. Only the values you pass are changed.</summary>
    public void UpdateLiveActivity(LiveNotification? notification, string? message = null, double? progressValue = null, bool? isIndeterminate = null, string? title = null)
    {
        if (notification == null) return;

        void Apply()
        {
            if (!string.IsNullOrWhiteSpace(title)) notification.Title = title;
            if (message != null) notification.Message = message;
            if (progressValue.HasValue) notification.ProgressValue = progressValue.Value;
            if (isIndeterminate.HasValue) notification.IsIndeterminate = isIndeterminate.Value;
        }

        RunOnUiThread(Apply);
    }

    /// <summary>Turns a running activity into its final message (success by default), keeps it for lingerMs, then dismisses it. Can carry one action button.</summary>
    public void CompleteLiveActivity(LiveNotification? notification, string finalMessage,
        int lingerMs = 5000, ToastType finalType = ToastType.Success,
        string? actionText = null, Action? actionCallback = null, string? title = null)
    {
        if (notification == null) return;

        void Apply()
        {
            if (!string.IsNullOrWhiteSpace(title)) notification.Title = title;
            notification.Message = finalMessage;
            notification.Type = finalType;
            notification.IsIndeterminate = false;
            notification.ProgressValue = 100;
            notification.IsCompleted = true;

            if (!string.IsNullOrEmpty(actionText) && actionCallback != null)
            {
                notification.ShowActionButton = true;
                notification.ActionButtonText = actionText;
                notification.ActionCommand = new RelayCommand(() => { Dismiss(notification); actionCallback(); });
            }
            else
            {
                notification.ShowActionButton = false;
                notification.ActionCommand = null;
            }
        }

        RunOnUiThread(Apply);

        lingerMs = ReadingMs(notification.Title, finalMessage, lingerMs);
        // If it's on screen, start the linger countdown now; if it's still queued,
        // carry the linger time so DisplayToast schedules it when it finally shows.
        RunOnUiThread(() =>
        {
            if (OnlyInSystem(notification, IsTypeEnabled(finalType))) { Dismiss(notification); return; }
            notification.DurationMs = lingerMs;
            if (ActiveToasts.Contains(notification)) ScheduleDismiss(notification, lingerMs);
        });
    }

    //  Pathway 3: grouped + actionable toast
    /// <summary>Shows a toast. Switched-off kinds (see the notification settings) are skipped unless they are errors or high priority; at most a few are visible and the rest wait in a queue. A call with a scope updates the toast already showing for that scope instead of adding another.</summary>
    /// <param name="important">Work that took a while, or a reminder: goes to the system when NullWave is not in front. Errors do so by themselves.</param>
    public LiveNotification Show(
        string message, ToastType type = ToastType.Info, int durationMs = 4000,
        string title = "", string detailedMessage = "",
        string? actionText = null, Action? actionCallback = null, string? scope = null,
        ToastPriority priority = ToastPriority.Normal, bool important = false)
    {
        // Muted kind: hand back a detached toast so callers that update the result keep working.
        if (type != ToastType.Error && priority != ToastPriority.High && !IsTypeEnabled(type))
            return new LiveNotification { Message = message, Type = type };

        var existing = !string.IsNullOrEmpty(scope)
            ? Find(t => t.Scope == scope && !t.IsDismissing)
            : actionCallback == null ? FindSame(message, type, title) : null;

        var notification = existing ?? new LiveNotification
        {
            Scope = scope ?? "Main",
            IsLiveActivity = false,
            ShowProgressBar = false
        };

        // Live-update semantics: a scoped call NEVER spawns a second toast.
        // Keep the live activity's title; only new toasts fall back to the type name.
        if (!string.IsNullOrWhiteSpace(title)) notification.Title = title;
        else if (existing == null) notification.Title = LocalizationService.Instance["Toast_Title_" + type];

        notification.Count = existing is { IsLiveActivity: false } && existing.Message == message && existing.Type == type ? existing.Count + 1 : 1;
        notification.Message = message;
        notification.DetailedMessage = detailedMessage;
        notification.Type = type;
        notification.Priority = priority;
        notification.DurationMs = durationMs = ReadingMs(notification.Title, message, durationMs);

        // Reusing a live activity = completion: finalize its progress bar.
        if (existing != null && existing.IsLiveActivity)
        {
            existing.IsIndeterminate = false;
            existing.ProgressValue = 100;
            existing.IsCompleted = true;
        }

        if (!string.IsNullOrEmpty(actionText) && actionCallback != null)
        {
            notification.ShowActionButton = true;
            notification.ActionButtonText = actionText;
            notification.ActionCommand = new RelayCommand(() => { Dismiss(notification); actionCallback(); });
        }
        else
        {
            notification.ShowActionButton = false;
            notification.ActionCommand = null;
        }

        void ShowInWindow()
        {
            if (existing == null) AddToast(notification);
            else if (Find(t => t == notification) != null) ScheduleDismiss(notification, durationMs); // resets countdown on reuse; a waiting one has none
        }

        if (!important && type != ToastType.Error) ShowInWindow();
        else RunOnUiThread(() =>
        {
            if (!OnlyInSystem(notification, typeEnabled: true)) ShowInWindow();
            else if (existing != null) Dismiss(existing);
        });
        return notification;
    }

    /// <summary>Offers a message to the system. True when the system took it and the window does not have to show it.</summary>
    private bool OnlyInSystem(LiveNotification n, bool typeEnabled)
    {
        var route = NotificationRouter.Decide(n.Type, typeEnabled, NativeEnabled(), AppFocused());
        if (!route.Native || Native is not { } native) return false;
        var inWindow = route.InApp || n.ShowActionButton; // the system's message has no button
        // Never DetailedMessage: it can hold paths.
        return native(n.Title, n.Message, n.Type == ToastType.Error, inWindow) && !inWindow;
    }

    //  Hover-pause
    /// <summary>Stops the countdown while the pointer is over the toast.</summary>
    public void PauseAutoDismiss(LiveNotification n)
    {
        if (_timers.TryGetValue(n.Id, out var cts)) cts.Cancel();
    }

    /// <summary>Restarts the countdown after the pointer leaves. A running activity has none.</summary>
    public void ResumeAutoDismiss(LiveNotification n, int? ms = null)
    {
        if (!n.IsLiveActivity || n.IsCompleted) ScheduleDismiss(n, ms ?? n.DurationMs);
    }

    /// <summary>2 s to notice it and 50 ms for each letter, or longer when the caller wants that.</summary>
    private static int ReadingMs(string title, string message, int asked) => Math.Max(asked, 2000 + 50 * (title.Length + message.Length));

    internal bool IsCountingDown(LiveNotification n) => _timers.ContainsKey(n.Id);

    //  Internals
    private LiveNotification? Find(Func<LiveNotification, bool> match) { lock (_toastsLock) return ActiveToasts.FirstOrDefault(match); }

    /// <summary>A message without a scope or button that says the same, on screen or waiting.</summary>
    private LiveNotification? FindSame(string message, ToastType type, string title)
    {
        bool Same(LiveNotification t) => t is { Scope: "Main", IsLiveActivity: false, IsDismissing: false, ShowActionButton: false }
            && t.Type == type && t.Message == message && (title.Length == 0 || t.Title == title);
        if (Find(Same) is { } shown) return shown;
        lock (_overflowLock) return _overflow.FirstOrDefault(Same);
    }

    private void AddToast(LiveNotification n)
    {
        void Add()
        {
            if (ActiveToasts.Count >= MaxVisibleToasts)
            {
                bool mustShow = n.Priority == ToastPriority.High || n.IsLiveActivity;
                if (mustShow)
                {
                    // High priority makes room by evicting the oldest Normal toast.
                    var victim = Find(t =>
                        !t.IsLiveActivity && !t.IsDismissing && t.Priority == ToastPriority.Normal);
                    if (victim != null)
                    {
                        if (_timers.TryRemove(victim.Id, out var cts)) cts.Cancel();
                        lock (_toastsLock) ActiveToasts.Remove(victim);
                    }
                    else
                    {
                        Enqueue(n); // screen full of High/live toasts: wait your turn
                        return;
                    }
                }
                else
                {
                    Enqueue(n); // never dropped, just queued
                    return;
                }
            }
            DisplayToast(n);
        }
        RunOnUiThread(Add);
    }

    private void Enqueue(LiveNotification n)
    {
        lock (_overflowLock)
        {
            _overflow.Enqueue(n);
            // Queue itself is bounded: oldest waiting toast is discarded first.
            while (_overflow.Count > MaxQueuedToasts) _overflow.Dequeue();
        }
    }

    private void DisplayToast(LiveNotification n)
    {
        lock (_toastsLock) ActiveToasts.Add(n);
        // FIX: Do not auto-dismiss live activities while they are still in progress
        if (!(n.IsLiveActivity && !n.IsCompleted))
        {
            ScheduleDismiss(n, n.DurationMs);
        }
    }

    /// <summary>Fills freed slots from the overflow queue. Must run on the UI thread.</summary>
    private void PumpOverflow()
    {
        while (ActiveToasts.Count < MaxVisibleToasts)
        {
            LiveNotification? next;
            lock (_overflowLock) next = _overflow.Count > 0 ? _overflow.Dequeue() : null;
            if (next == null) break;
            if (next.IsDismissing) continue; // dismissed while queued: skip silently
            DisplayToast(next);
        }
    }

    private void ScheduleDismiss(LiveNotification n, int ms)
    {
        if (_timers.TryRemove(n.Id, out var old)) old.Cancel();
        if (n.Type == ToastType.Error)
        {
            List<LiveNotification> errors;
            lock (_toastsLock) errors = ActiveToasts.Where(t => t.Type == ToastType.Error && !t.IsDismissing).ToList();
            foreach (var older in errors.SkipLast(MaxStayingErrors).Where(t => !IsCountingDown(t))) StartCountdown(older, older.DurationMs);
            if (errors.TakeLast(MaxStayingErrors).Contains(n)) return;
        }
        else StartCountdown(n, ms);
    }

    private void StartCountdown(LiveNotification n, int ms)
    {
        var cts = new CancellationTokenSource();
        _timers[n.Id] = cts;
        _ = Task.Run(async () =>
        {
            try { await Task.Delay(ms, cts.Token); Dismiss(n); }
            catch (TaskCanceledException) { }
        });
    }

    /// <summary>Plays the exit animation and then removes the toast; the next queued toast takes its place.</summary>
    public void Dismiss(LiveNotification notification)
    {
        if (notification == null || notification.IsDismissing) return;
        if (_timers.TryRemove(notification.Id, out var cts)) cts.Cancel();

        void BeginExit() => notification.IsDismissing = true;
        RunOnUiThread(BeginExit);

        _ = Task.Run(async () =>
        {
            await Task.Delay(220);
            void Remove()
            {
                lock (_toastsLock) ActiveToasts.Remove(notification);
                PumpOverflow();
            }
            RunOnUiThread(Remove);
        });
    }

    // FIX: marshal to the UI thread in the live app; run inline only in headless tests
    private static void RunOnUiThread(Action action)
    {
        if (Application.Current == null)
        {
            action(); // unit tests: synchronous, observable
            return;
        }
        if (Dispatcher.UIThread.CheckAccess()) action();
        else Dispatcher.UIThread.Post(action);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}