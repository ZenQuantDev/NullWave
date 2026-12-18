using NullWave.Models;

namespace NullWave.Services;

/// <summary>Where one notification goes: the in-app toast, the operating system's own, or both.</summary>
public readonly record struct NotificationRoute(bool InApp, bool Native);

/// <summary>
/// Foundation for ROADMAP Phase 25 (not wired in yet; <see cref="ToastService"/> still decides alone).
/// Rules: errors always show in the app; a switched-off type shows nowhere; a native toast is only for a window the person
/// is not looking at, and only if the native sink is on; with the app in focus the in-app toast is enough.
/// </summary>
public static class NotificationRouter
{
    /// <summary>Chooses where a toast goes (in the app, as a system notification, both or neither) from the rules above.</summary>
    public static NotificationRoute Decide(ToastType type, bool typeEnabled, bool nativeEnabled, bool appFocused)
    {
        if (type == ToastType.Error) return new(InApp: true, Native: nativeEnabled && !appFocused);
        if (!typeEnabled) return default;
        if (appFocused) return new(InApp: true, Native: false);
        return nativeEnabled ? new(InApp: false, Native: true) : new(InApp: true, Native: false);
    }
}
