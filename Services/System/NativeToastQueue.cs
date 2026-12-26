using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;

namespace NullWave.Services;

/// <summary>Shows a message of the operating system, outside the window.</summary>
public interface INativeToastSink
{
    /// <summary>False when the system did not take it; the caller then shows it in the window.</summary>
    bool Show(string title, string text);
}

/// <summary>The first message goes out at once; what comes in the next 10 seconds is collected into one.</summary>
/// <param name="summary">Text for collected messages: how many finished, how many failed.</param>
/// <param name="refused">The system did not take a collected message that the window has not shown.</param>
public sealed class NativeToastQueue(INativeToastSink sink, TimeProvider clock, Func<int, int, string> summary, Action<string, string> refused) : IDisposable
{
    private const int MaxLength = 200;
    private static readonly TimeSpan Quiet = TimeSpan.FromSeconds(10);

    private readonly object _lock = new();
    private readonly List<(string Title, string Text, bool Failed, bool InWindow)> _waiting = [];
    private ITimer? _quiet; // runs while the next message has to wait
    private bool _closed;

    /// <summary>False when the system refused it; true when it is shown or waits for the next message.</summary>
    /// <param name="inWindow">The window shows it as well, so a refusal loses nothing.</param>
    public bool Offer(string title, string text, bool failed = false, bool inWindow = false)
    {
        (title, text) = (Fit(title), Fit(text));
        lock (_lock)
        {
            if (_closed) return false;
            if (_quiet != null) { _waiting.Add((title, text, failed, inWindow)); return true; }
            if (!sink.Show(title, text)) return false;
            StartQuiet();
            return true;
        }
    }

    private void StartQuiet() => _quiet = clock.CreateTimer(_ => SendWaiting(), null, Quiet, Timeout.InfiniteTimeSpan);

    private void SendWaiting()
    {
        (string Title, string Text) message;
        lock (_lock)
        {
            _quiet?.Dispose();
            _quiet = null;
            if (_waiting.Count == 0) return;
            var failed = _waiting.Count(w => w.Failed);
            message = _waiting.Count == 1 ? (_waiting[0].Title, _waiting[0].Text) : ("NullWave", summary(_waiting.Count - failed, failed));
            var lost = !sink.Show(message.Title, message.Text) && _waiting.Exists(w => !w.InWindow);
            _waiting.Clear();
            if (!lost)
            {
                if (!_closed) StartQuiet();
                return;
            }
        }
        refused(message.Title, message.Text);
    }

    /// <summary>Sends what is still waiting and takes nothing more.</summary>
    public void Dispose()
    {
        lock (_lock) _closed = true;
        SendWaiting();
    }

    // Titles come from the web: no control characters, no broken emoji, not longer than a message can show.
    private static string Fit(string text)
    {
        text = string.Concat(text.EnumerateRunes().Where(r => r.Value == '\n' || !(Rune.IsControl(r) || r.Value is 0xFFFE or 0xFFFF)));
        if (text.Length <= MaxLength) return text;
        return text[..(char.IsHighSurrogate(text[MaxLength - 1]) ? MaxLength - 1 : MaxLength)] + "…";
    }
}
