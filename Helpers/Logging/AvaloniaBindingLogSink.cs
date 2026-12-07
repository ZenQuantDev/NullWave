using System;
using Avalonia.Logging;

namespace NullWave.Helpers.Logging;

/// <summary>
/// Forwards Avalonia binding/property warnings to Serilog as "[Binding]" warnings, so log scans
/// catch broken bindings. Installed only in dev mode (Program) and by the headless view tests.
/// </summary>
public sealed class AvaloniaBindingLogSink(Serilog.ILogger logger) : ILogSink
{
    public bool IsEnabled(LogEventLevel level, string area) =>
        level >= LogEventLevel.Warning && area is LogArea.Binding or LogArea.Property;

    public void Log(LogEventLevel level, string area, object? source, string messageTemplate) =>
        Log(level, area, source, messageTemplate, Array.Empty<object?>());

    // Avalonia's templates are Serilog-style ({Name} placeholders), so Serilog renders them as is.
    public void Log(LogEventLevel level, string area, object? source, string messageTemplate, params object?[] propertyValues)
    {
        if (!IsEnabled(level, area)) return;
        logger.Warning("[Binding] " + messageTemplate + " (source: {BindingSource})", [.. propertyValues, source?.GetType().Name]);
    }
}
