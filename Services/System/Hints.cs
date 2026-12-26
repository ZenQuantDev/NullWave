using System;
using NullWave.Models;

namespace NullWave.Services;

/// <summary>A short tip shown once, at the moment it helps. Each one sends the reader to Help.</summary>
internal static class Hints
{
    /// <summary>Set by the app; without it (tests, start-up) nothing is shown.</summary>
    internal static Action? OpenHelp;

    internal static bool Show(string id, string text, PreferencesService? prefs = null)
    {
        prefs ??= PreferencesService.Shared;
        if (OpenHelp is not { } help || prefs.Current.ShownHints.Contains(id)) return false;
        if (!ToastService.Instance.IsTypeEnabled(ToastType.Info)) return false; // "Info" messages are off: not seen, so kept
        prefs.Update(p => p.ShownHints.Add(id));
        ToastService.Instance.Show(text, ToastType.Info, durationMs: 15000,
            actionText: LocalizationService.Instance["Hint_OpenHelp"], actionCallback: help, scope: "hint");
        return true;
    }
}
