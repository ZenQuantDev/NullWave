using System;
using Avalonia.Data.Converters;

namespace NullWave.Helpers.Converters;

/// <summary>Dates are stored in UTC; near midnight the user's day is another one.</summary>
public static class LocalTimeConverter
{
    public static readonly IValueConverter Instance = new FuncValueConverter<DateTime?, DateTime?>(d => d?.ToLocalTime());
}
