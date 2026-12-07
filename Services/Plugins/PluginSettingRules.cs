using System;
using System.Globalization;
using System.Linq;
using NullWave.Plugins.Contracts;

namespace NullWave.Services.Plugins;

/// <summary>Checks a setting value against its plugin.json declaration and writes it the way it is stored.</summary>
public static class PluginSettingRules
{
    /// <summary>False when the value does not fit. Null or empty means "back to the default" and always fits.</summary>
    public static bool TryNormalize(PluginSettingField field, string? value, out string? stored)
    {
        stored = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (stored == null) return true;

        switch (field.Kind)
        {
            case PluginSettingKind.Bool:
                if (!bool.TryParse(stored, out var flag)) return false;
                stored = flag ? "true" : "false";
                return true;

            case PluginSettingKind.Number:
                if (!double.TryParse(stored, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ||
                    double.IsNaN(number) || double.IsInfinity(number))
                    return false;
                if (field.Min is { } min && number < min) number = min;
                if (field.Max is { } max && number > max) number = max;
                stored = number.ToString(CultureInfo.InvariantCulture);
                return true;

            case PluginSettingKind.Url:
                return Uri.TryCreate(stored, UriKind.Absolute, out var uri) &&
                       (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

            case PluginSettingKind.Select:
                var wanted = stored;
                var match = field.Options.FirstOrDefault(o => string.Equals(o, wanted, StringComparison.OrdinalIgnoreCase));
                stored = match;
                return match != null;

            default: // Text, Secret
                return true;
        }
    }
}
