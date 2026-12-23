using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia.Data.Converters;
using NullWave.Models;
using NullWave.Services;

namespace NullWave.Helpers.Converters;

/// <summary>
/// Shows a stored value of a song in the app's language: its source, the placeholder artist, or a date (local time).
/// In a MultiBinding the second value is LocalizationService.Version, only there so the text follows a language change.
/// </summary>
public class LibraryTextConverter : IValueConverter, IMultiValueConverter
{
    public static readonly LibraryTextConverter Instance = new();

    public static string? Text(object? value) => value switch
    {
        TrackSource.Unknown or "Unknown" or "Unknown Artist" => LocalizationService.Instance["Common_Unknown"],
        TrackSource.Local => LocalizationService.Instance["Common_SourceLocal"],
        TrackSource source => SupportedSites.FindBySource(source)?.DisplayName ?? source.ToString(),
        string text => text,
        DateTime date => date.ToLocalTime().ToString("dd MMM yyyy", CultureInfo.CurrentCulture),
        _ => null
    };

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => Text(value);

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture) =>
        values.Count > 0 ? Text(values[0]) : null;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
