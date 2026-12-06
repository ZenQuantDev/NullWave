using System;
using System.Text.RegularExpressions;
using Serilog.Core;
using Serilog.Events;

namespace NullWave.Helpers.Logging;

public class ApiKeyRedactionEnricher : ILogEventEnricher
{
    // Bare keys: YouTube/Google (AIza...) and the 32-hex keys/secrets of Last.fm and OpenWeather.
    private static readonly Regex KeyPattern = new(
        @"\b(AIzaSy[A-Za-z0-9_-]{33}|[a-f0-9]{32})(?=\s|$|[^a-f0-9])",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Credentials carried in a URL query (e.g. the Last.fm auth link opened in the browser).
    private static readonly Regex QueryCredential = new(
        @"([?&](?:key|api_?key|appid|api_sig|sk|token|access_token|secret|password)=)[^&#\s""']+",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        foreach (var property in logEvent.Properties)
        {
            var text = property.Value is ScalarValue { Value: string s } ? s
                : property.Value is ScalarValue { Value: Uri u } ? u.ToString()
                : null;
            if (text is null) continue;

            var redacted = Redact(text);
            if (!ReferenceEquals(redacted, text) || property.Value is ScalarValue { Value: Uri })
                logEvent.AddOrUpdateProperty(new LogEventProperty(property.Key, new ScalarValue(redacted)));
        }
    }

    /// <summary>Masks API keys and credential query parameters; returns the same instance when nothing matched.</summary>
    public static string Redact(string text)
    {
        // FAST PATH: nothing key-sized can hide in a short string.
        if (text.Length < 16) return text;
        var result = text.Contains('=') ? QueryCredential.Replace(text, "$1[REDACTED]") : text;
        if (result.Length >= 32 && KeyPattern.IsMatch(result))
            result = KeyPattern.Replace(result, "[REDACTED_API_KEY]");
        return result == text ? text : result;
    }
}
