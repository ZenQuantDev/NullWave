using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia.Data.Converters;
using NullWave.Services;

namespace NullWave.Helpers.Converters;

/// <summary>The text for a key that comes from the data. The second value is LocalizationService.Version, only there so the text follows a language change.</summary>
public class TextKeyConverter : IMultiValueConverter
{
    public static readonly TextKeyConverter Instance = new();

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture) =>
        values.Count > 0 && values[0] is string key ? LocalizationService.Instance[key] : null;
}
