using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia.Data.Converters;

namespace NullWave.Helpers.Converters;

/// <summary>[id, list of ids] → true when the id is in the list.</summary>
public class IdListedConverter : IMultiValueConverter
{
    public static readonly IdListedConverter Instance = new();

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture) =>
        values is [Guid id, IReadOnlyList<Guid> ids] && ids.Contains(id);
}
