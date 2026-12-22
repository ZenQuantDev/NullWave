using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia.Data.Converters;
using NullWave.Services;

namespace NullWave.Helpers.Converters;

/// <summary>The translated name of a sort field. As a multi-value converter the second value is LocalizationService.Version, only there so the text is made again after a language change.</summary>
public class SortFieldDisplayConverter : IValueConverter, IMultiValueConverter
{
    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture) =>
        Convert(values.Count > 0 ? values[0] : null, targetType, parameter, culture);

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not SortField field) return value;
        var L = LocalizationService.Instance;
        return field switch
        {
            SortField.DateAdded  => L["Sort_DateAdded"],
            SortField.PlayCount  => L["Sort_PlayCount"],
            SortField.LastPlayed => L["Sort_LastPlayed"],
            SortField.Length     => L["Sort_Length"],
            SortField.Title      => L["Sort_Title"],
            SortField.Artist     => L["Sort_Artist"],
            SortField.Source     => L["Sort_Source"],
            SortField.Name       => L["Sort_Name"],
            SortField.TrackCount => L["Sort_TrackCount"],
            SortField.Custom     => L["Sort_Custom"],
            _ => field.ToString()
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public class BoolToSortIconConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        // Returns the string name of the Material Icon, which Avalonia automatically parses into the MaterialIconKind enum
        if (value is bool ascending)
        {
            return ascending ? "SortAscending" : "SortDescending";
        }
        return "SortAscending";
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}