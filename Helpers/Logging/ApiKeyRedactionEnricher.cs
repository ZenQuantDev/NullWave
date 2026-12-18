using System;
using System.Text.RegularExpressions;
using Serilog.Core;
using Serilog.Events;

namespace NullWave.Helpers.Logging;

public class ApiKeyRedactionEnricher : ILogEventEnricher
{
    // Bare keys: YouTube/Google (AIza...) and the 32-hex keys/secrets of Last.fm and OpenWeather. A 32-hex URL path
    // segment is a picture's checksum (Deezer, Last.fm), not a key: no provider here takes a key in the path.
    private static readonly Regex KeyPattern = new(
        @"\b(AIzaSy[A-Za-z0-9_-]{33}|(?<!/)[a-f0-9]{32})(?=\s|$|[^a-f0-9])",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Credentials carried in a URL query (e.g. the Last.fm auth link opened in the browser).
    private static readonly Regex QueryCredential = new(
        @"([?&](?:key|api_?key|appid|api_sig|sk|token|access_token|secret|password)=)[^&#\s""']+",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // user:password@ in any URL (proxy URLs above all): the whole userinfo is hidden.
    private static readonly Regex UrlUserInfo = new(
        @"(\b[a-z][a-z0-9+.\-]*://)[^\s/@:""']*:[^\s/""']*@",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Share links and pairing invites identify the user or carry a one-time token.
    private static readonly Regex ShareUri = new(
        @"\bnullwave://[^\s""']+",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>Masks keys and credentials in every text or address property of a log event before it is written.</summary>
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
        if (text.Length < 16 && !text.Contains('@')) return text;
        var result = text.Contains('=') ? QueryCredential.Replace(text, "$1[REDACTED]") : text;
        if (result.Contains('@') && result.Contains("://", StringComparison.Ordinal))
            result = UrlUserInfo.Replace(result, "$1[REDACTED]@");
        if (result.Contains("nullwave://", StringComparison.OrdinalIgnoreCase))
            result = ShareUri.Replace(result, "nullwave://[REDACTED]");
        if (result.Length >= 32 && KeyPattern.IsMatch(result))
            result = KeyPattern.Replace(result, "[REDACTED_API_KEY]");
        return result == text ? text : result;
    }
}
