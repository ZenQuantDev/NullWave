using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia.Data.Converters;
using NullWave.Services;

namespace NullWave.Helpers.Converters;

/// <summary>The translated name of an accent; settings keep the English one. The second value is LocalizationService.Version, only there so the text follows a language change.</summary>
public class AccentNameConverter : IMultiValueConverter
{
    public static readonly AccentNameConverter Instance = new();

    /// <summary>The text key for an accent, for example "Rose &amp; Gold" gives "Accent_RoseGold".</summary>
    internal static string KeyOf(string accent) => "Accent_" + accent.Replace(" & ", "").Replace(" ", "");

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture) =>
        values.Count > 0 && values[0] is string name ? LocalizationService.Instance[KeyOf(name)] : null;
}
