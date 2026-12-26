using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia.Data.Converters;

namespace NullWave.Helpers.Converters;

/// <summary>[song link, song file, links that are gone] → true when the song is gone online and the file is still here.</summary>
public class GoneOnlineConverter : IMultiValueConverter
{
    public static readonly GoneOnlineConverter Instance = new();

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture) =>
        values is [string url, string { Length: > 0 }, IReadOnlyList<string> gone] && gone.Contains(url, StringComparer.Ordinal);
}
