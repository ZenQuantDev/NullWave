using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting.Display;

namespace NullWave.Helpers.Logging;

/// <summary>A single buffered log line with its level, for the in-app log viewer.</summary>
public sealed record InAppLogEntry(LogEventLevel Level, string Line);

public class InAppLogSink : ILogEventSink
{
    private static readonly ConcurrentQueue<InAppLogEntry> _logLines = new();
    private readonly MessageTemplateTextFormatter _formatter;

    // Throttle UI updates to max 1 time per second
    private static long _lastFlushTicks = DateTime.UtcNow.Ticks;
    private static readonly long FlushIntervalTicks = TimeSpan.FromSeconds(1).Ticks;

    public const int MaxBufferedLines = 500;
    private const int MaxProblems = 200;
    private static readonly Dictionary<string, (LogEventLevel Level, int Count)> _problems = new();

    /// <summary>Distinct warnings and errors since the last reset, most serious first.</summary>
    public static (string Level, int Count, string Message)[] Problems(bool reset)
    {
        lock (_problems)
        {
            var list = _problems.OrderByDescending(p => p.Value.Level).ThenByDescending(p => p.Value.Count)
                .Select(p => (p.Value.Level.ToString(), p.Value.Count, p.Key)).ToArray();
            if (reset) _problems.Clear();
            return list;
        }
    }

    private static void Remember(LogEvent e)
    {
        var message = e.RenderMessage();
        if (e.Exception is { } ex) message += $" ({ex.GetType().Name}: {ex.Message})";
        if (message.Length > 300) message = message[..300];
        lock (_problems)
        {
            if (_problems.TryGetValue(message, out var seen)) _problems[message] = (seen.Level, seen.Count + 1);
            else if (_problems.Count < MaxProblems) _problems[message] = (e.Level, 1);
        }
    }

    public static event Action? LogUpdated;

    public InAppLogSink(string outputTemplate)
    {
        _formatter = new MessageTemplateTextFormatter(outputTemplate, null);
    }

    /// <summary>All buffered log lines as one text.</summary>
    public static string GetSnapshot() => string.Join(Environment.NewLine, _logLines.Select(e => e.Line));

    /// <summary>Snapshot for the log viewer: level + rendered line.</summary>
    public static InAppLogEntry[] GetEntries() => _logLines.ToArray();

    /// <summary>Formats a log event, remembers warnings and errors, and keeps the in-memory buffer at its size limit.</summary>
    public void Emit(LogEvent logEvent)
    {
        using var writer = new StringWriter();
        _formatter.Format(logEvent, writer);

        if (logEvent.Level >= LogEventLevel.Warning) Remember(logEvent);
        _logLines.Enqueue(new InAppLogEntry(logEvent.Level, writer.ToString().TrimEnd()));

        while (_logLines.Count > MaxBufferedLines)
        {
            _logLines.TryDequeue(out _);
        }

        // Only notify UI if enough time has passed
        var now = DateTime.UtcNow.Ticks;
        if (now - Interlocked.Read(ref _lastFlushTicks) >= FlushIntervalTicks)
        {
            Interlocked.Exchange(ref _lastFlushTicks, now);
            LogUpdated?.Invoke();
        }
    }
}